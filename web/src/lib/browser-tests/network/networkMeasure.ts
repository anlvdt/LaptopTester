import type { NetworkTestMetrics } from "@/lib/types/testMetrics";
import { NETWORK_THRESHOLDS } from "@/lib/diagnostics/autoScoring";

export interface NetworkMeasureResult {
  metrics: NetworkTestMetrics;
}

const LATENCY_SAMPLES_PER_ENDPOINT = 3;
const DOWNLOAD_ENDPOINT = "https://speed.cloudflare.com/__down";
const DOWNLOAD_PAYLOAD_BYTES = [1_000_000, 3_000_000];

/** Median of numeric array; empty → null */
function median(values: number[]): number | null {
  if (values.length === 0) return null;
  const sorted = [...values].sort((a, b) => a - b);
  const mid = Math.floor(sorted.length / 2);
  return sorted.length % 2 === 0
    ? Math.round((sorted[mid - 1] + sorted[mid]) / 2)
    : Math.round(sorted[mid]);
}

/** Trim outliers beyond 2× median for small samples */
function trimOutliers(samples: number[]): number[] {
  if (samples.length < 3) return samples;
  const med = median(samples);
  if (med === null || med <= 0) return samples;
  return samples.filter((v) => v >= med * 0.25 && v <= med * 4);
}

/**
 * Single HTTP latency probe: cache-busted GET, wall-clock timing.
 * Assumes the connection is already warm (see pingHost) so DNS/TLS
 * handshake is not counted toward round-trip time.
 */
async function pingOnce(url: string): Promise<number | null> {
  const start = performance.now();
  try {
    const resp = await fetch(url, { cache: "no-store", mode: "no-cors" });
    const elapsed = performance.now() - start;
    void resp;
    if (elapsed > 1 && elapsed < 8000) return Math.round(elapsed);
  } catch {
    /* skip */
  }
  return null;
}

/**
 * Probe one host: one unmeasured warm-up request to establish the
 * TCP/TLS connection, then `samples` measured probes that reuse it.
 * Without the warm-up, the first probe's handshake inflated ping by
 * 2–3× and caused healthy connections to be classified "poor".
 */
async function pingHost(base: string, samples: number): Promise<number[]> {
  try {
    await fetch(`${base}?_t=${Date.now()}_warm`, { cache: "no-store", mode: "no-cors" });
  } catch {
    /* host unreachable — skip */
  }
  const measured: number[] = [];
  for (let i = 0; i < samples; i++) {
    const t = await pingOnce(`${base}?_t=${Date.now()}_${i}_${Math.random()}`);
    if (t != null) measured.push(t);
  }
  return measured;
}

function computeEndpointDelayVariation(samples: number[]): number | null {
  if (samples.length < 2) return null;
  const deltas: number[] = [];
  for (let i = 1; i < samples.length; i++) {
    deltas.push(Math.abs(samples[i] - samples[i - 1]));
  }
  return median(deltas);
}

/**
 * HTTP delay variation is only meaningful between repeated probes to the same
 * endpoint. Mixing hosts would turn ordinary server-to-server response-time
 * differences into a false connection-quality penalty.
 */
export function estimateHttpDelayVariation(samplesByEndpoint: number[][]): number | null {
  const endpointVariations = samplesByEndpoint
    .map(computeEndpointDelayVariation)
    .filter((value): value is number => value !== null);
  return median(endpointVariations);
}

/** Warm-up + probe each host in parallel; median after outlier trim */
async function measureHttpLatency(samplesPerUrl = 3): Promise<{
  httpLatencyMs: number | null;
  pingSamples: number[];
  pingSamplesUsed: number;
  pingProbeUrls: string[];
  pingSamplesPerEndpoint: number;
  httpDelayVariationMs: number | null;
}> {
  const urls = [
    typeof window !== "undefined" ? `${window.location.origin}/favicon.ico` : null,
    "https://www.gstatic.com/generate_204",
    `${DOWNLOAD_ENDPOINT}?bytes=0`,
  ].filter(Boolean) as string[];

  const perHost = await Promise.all(urls.map((base) => pingHost(base, samplesPerUrl)));
  const samples = perHost.flat();
  const trimmed = trimOutliers(samples);
  const pool = trimmed.length > 0 ? trimmed : samples;
  return {
    httpLatencyMs: median(pool),
    pingSamples: samples,
    pingSamplesUsed: pool.length,
    pingProbeUrls: urls,
    pingSamplesPerEndpoint: samplesPerUrl,
    httpDelayVariationMs: estimateHttpDelayVariation(perHost),
  };
}

/**
 * Download throughput estimate (Mbps).
 *
 * Uses Cloudflare's public speed-test backend, which returns the exact
 * requested byte count with permissive CORS (so the blob is readable).
 * The previous Google/Wikimedia assets were unusable: cross-origin CORS
 * blocked the blob read, the cache-buster broke Wikimedia's URL, and at
 * 5–8 KB the transfer finished within one RTT — measuring latency, not
 * bandwidth. Larger payloads let TCP leave slow-start before timing ends.
 */
async function measureDownloadMbps(): Promise<{
  downloadMbps: number | null;
  downloadSamplesMbps: number[];
  downloadPayloadBytes: number[];
  downloadEndpoint: string;
}> {
  try {
    await fetch(`${DOWNLOAD_ENDPOINT}?bytes=0&_t=${Date.now()}_warm`, { cache: "no-store" });
  } catch {
    /* warm-up is optional */
  }

  const speeds: Array<number | null> = [];
  for (const bytes of DOWNLOAD_PAYLOAD_BYTES) {
    try {
      const start = performance.now();
      const resp = await fetch(
        `${DOWNLOAD_ENDPOINT}?bytes=${bytes}&_t=${Date.now()}`,
        { cache: "no-store" }
      );
      if (!resp.ok) {
        speeds.push(null);
        continue;
      }
      const blob = await resp.blob();
      const sec = (performance.now() - start) / 1000;
      if (sec < 0.02 || blob.size < bytes * 0.5) {
        speeds.push(null);
        continue;
      }
      const mbps = (blob.size * 8) / sec / 1_000_000;
      speeds.push(mbps > 0.1 && mbps < 10000 ? Math.round(mbps * 10) / 10 : null);
    } catch {
      speeds.push(null);
    }
  }

  const downloadSamplesMbps = speeds.filter((v): v is number => v != null);
  return {
    downloadMbps: median(downloadSamplesMbps),
    downloadSamplesMbps,
    downloadPayloadBytes: DOWNLOAD_PAYLOAD_BYTES,
    downloadEndpoint: DOWNLOAD_ENDPOINT,
  };
}

export function classifyNetworkQuality(
  online: boolean,
  httpLatencyMs: number | null,
  downloadMbps: number | null
): NetworkTestMetrics["quality"] {
  if (!online) return "offline";
  if (httpLatencyMs === null && downloadMbps === null) return "unknown";
  if (httpLatencyMs !== null && httpLatencyMs > NETWORK_THRESHOLDS.failLatencyMs) return "poor";
  if (downloadMbps !== null && downloadMbps < NETWORK_THRESHOLDS.poorDownloadMbps) return "poor";
  if (httpLatencyMs !== null && httpLatencyMs > NETWORK_THRESHOLDS.warnLatencyMs) return "fair";
  if (downloadMbps !== null && downloadMbps < NETWORK_THRESHOLDS.fairDownloadMbps) return "fair";
  return "good";
}

/** A transparent convenience score for the UI, derived from measured values. */
export function scoreNetworkQuality(metrics: NetworkTestMetrics | null): number {
  if (!metrics) return 0;
  if (!metrics.online) return 0;

  let score = 100;
  if (metrics.httpLatencyMs != null) score -= Math.min(45, Math.max(0, (metrics.httpLatencyMs - 40) * 0.2));
  if (metrics.pingJitterMs != null) score -= Math.min(20, Math.max(0, (metrics.pingJitterMs - 15) * 0.25));
  if (metrics.downloadMbps != null) {
    if (metrics.downloadMbps < NETWORK_THRESHOLDS.poorDownloadMbps) score -= 35;
    else if (metrics.downloadMbps < NETWORK_THRESHOLDS.fairDownloadMbps) score -= 18;
    else if (metrics.downloadMbps < 25) score -= 8;
  }
  if (metrics.httpLatencyMs == null && metrics.downloadMbps == null) score = Math.min(score, 40);
  return Math.round(Math.max(0, Math.min(100, score)));
}

export async function measureNetwork(): Promise<NetworkMeasureResult> {
  const online = typeof navigator !== "undefined" ? navigator.onLine : true;

  type NavConnection = {
    downlink?: number;
    rtt?: number;
    effectiveType?: string;
    type?: string;
    saveData?: boolean;
  };
  const conn =
    typeof navigator !== "undefined"
      ? (navigator as Navigator & { connection?: NavConnection }).connection
      : undefined;

  const downlinkMbps =
    conn && typeof conn.downlink === "number" ? conn.downlink : null;
  const rttMs = conn && typeof conn.rtt === "number" ? conn.rtt : null;

  const [latency, download] = await Promise.all([
    measureHttpLatency(LATENCY_SAMPLES_PER_ENDPOINT),
    measureDownloadMbps(),
  ]);
  const httpLatencyMs = latency.httpLatencyMs;
  const delayVariationMs = latency.httpDelayVariationMs;
  const downloadMbps = download.downloadMbps;

  const metrics: NetworkTestMetrics = {
    online,
    httpLatencyMs,
    // Kept under the persisted legacy field name for backward compatibility;
    // all UI and report copy labels it as an HTTP delay-variation estimate.
    pingJitterMs: delayVariationMs,
    pingSamples: latency.pingSamples.length > 0 ? latency.pingSamples : undefined,
    pingSampleCount: latency.pingSamples.length,
    pingSamplesUsed: latency.pingSamplesUsed,
    pingSamplesPerEndpoint: latency.pingSamplesPerEndpoint,
    pingProbeUrls: latency.pingProbeUrls,
    downloadMbps,
    downloadSamplesMbps: download.downloadSamplesMbps.length > 0 ? download.downloadSamplesMbps : undefined,
    downloadPayloadBytes: download.downloadPayloadBytes,
    downloadEndpoint: download.downloadEndpoint,
    downlinkMbps,
    rttMs,
    effectiveType: conn?.effectiveType ?? null,
    connectionType: conn?.type ?? null,
    quality: classifyNetworkQuality(online, httpLatencyMs, downloadMbps),
  };

  return { metrics };
}
