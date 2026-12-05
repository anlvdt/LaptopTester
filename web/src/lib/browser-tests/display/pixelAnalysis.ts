/**
 * Regional uniformity / anomaly scan over a grid of sample points.
 *
 * This is NOT pixel-level dead-pixel detection: at a coarse grid a single
 * dead pixel almost never lands on a sample point. It flags larger regional
 * anomalies (backlight bleed, banding, large stuck-pixel clusters) and only
 * complements the user's own visual inspection of the full-screen pattern.
 *
 * Samples a small patch per grid cell rather than reading the whole canvas,
 * so a full-screen 4K canvas costs a few KB instead of a ~30 MB buffer.
 */

export interface PixelScanResult {
  samples: number;
  suspiciousClusters: number;
  maxLocalVariance: number;
  suggestion: "pass" | "warn";
}

/** Average luminance (0..1) of a small patch centred on a canvas point. */
function patchLuminance(
  ctx: CanvasRenderingContext2D,
  cx: number,
  cy: number,
  w: number,
  h: number,
  patch = 3
): number {
  const half = Math.floor(patch / 2);
  const x = Math.max(0, Math.min(w - patch, cx - half));
  const y = Math.max(0, Math.min(h - patch, cy - half));
  const { data } = ctx.getImageData(x, y, patch, patch);
  let sum = 0;
  for (let i = 0; i < data.length; i += 4) {
    sum += (data[i] + data[i + 1] + data[i + 2]) / (3 * 255);
  }
  return sum / (data.length / 4);
}

/** Build a grid×grid luminance map by sampling one patch per cell centre. */
function sampleGridLuminance(
  ctx: CanvasRenderingContext2D,
  w: number,
  h: number,
  grid: number
): number[] {
  const lum: number[] = new Array(grid * grid);
  for (let gy = 0; gy < grid; gy++) {
    for (let gx = 0; gx < grid; gx++) {
      const cx = Math.min(w - 1, Math.floor(((gx + 0.5) / grid) * w));
      const cy = Math.min(h - 1, Math.floor(((gy + 0.5) / grid) * h));
      lum[gy * grid + gx] = patchLuminance(ctx, cx, cy, w, h);
    }
  }
  return lum;
}

export function scanCanvasUniformity(
  canvas: HTMLCanvasElement,
  options?: { grid?: number; varianceThreshold?: number }
): PixelScanResult {
  const grid = options?.grid ?? 12;
  const threshold = options?.varianceThreshold ?? 0.02;
  const ctx = canvas.getContext("2d", { willReadFrequently: true });
  if (!ctx || canvas.width < 16 || canvas.height < 16) {
    return { samples: 0, suspiciousClusters: 0, maxLocalVariance: 0, suggestion: "pass" };
  }

  const w = canvas.width;
  const h = canvas.height;
  const lum = sampleGridLuminance(ctx, w, h, grid);
  const at = (gx: number, gy: number) => lum[gy * grid + gx];

  let suspicious = 0;
  let maxVar = 0;
  const samples = grid * grid;

  for (let gy = 0; gy < grid; gy++) {
    for (let gx = 0; gx < grid; gx++) {
      const center = at(gx, gy);
      const neighbors: number[] = [];
      for (let dy = -1; dy <= 1; dy++) {
        for (let dx = -1; dx <= 1; dx++) {
          if (dx === 0 && dy === 0) continue;
          const nx = gx + dx;
          const ny = gy + dy;
          if (nx < 0 || ny < 0 || nx >= grid || ny >= grid) continue;
          neighbors.push(at(nx, ny));
        }
      }
      if (neighbors.length === 0) continue;
      const mean = neighbors.reduce((a, b) => a + b, 0) / neighbors.length;
      const variance =
        neighbors.reduce((s, v) => s + (v - mean) ** 2, 0) / neighbors.length +
        (center - mean) ** 2;
      maxVar = Math.max(maxVar, variance);
      if (variance > threshold) suspicious++;
    }
  }

  return {
    samples,
    suspiciousClusters: suspicious,
    maxLocalVariance: Math.round(maxVar * 10000) / 10000,
    suggestion: suspicious >= 3 ? "warn" : "pass",
  };
}

function parseHexRgb(hex: string): [number, number, number] | null {
  const h = hex.replace("#", "").trim();
  if (h.length !== 6) return null;
  const n = parseInt(h, 16);
  if (!Number.isFinite(n)) return null;
  return [(n >> 16) & 255, (n >> 8) & 255, n & 255];
}

/**
 * Solid-color dead/stuck pixel heuristic: outliers vs expected luminance.
 * Black/white patterns get stricter thresholds than generic uniformity scan.
 */
export function scanSolidColorCanvas(
  canvas: HTMLCanvasElement,
  backgroundHex: string,
  options?: { grid?: number }
): PixelScanResult {
  const rgb = parseHexRgb(backgroundHex);
  if (!rgb) return scanCanvasUniformity(canvas, options);

  const [er, eg, eb] = rgb;
  const expectLum = (er + eg + eb) / (3 * 255);
  const isDark = expectLum < 0.15;
  const grid = options?.grid ?? 16;
  const ctx = canvas.getContext("2d", { willReadFrequently: true });
  if (!ctx || canvas.width < 16 || canvas.height < 16) {
    return { samples: 0, suspiciousClusters: 0, maxLocalVariance: 0, suggestion: "pass" };
  }

  const w = canvas.width;
  const h = canvas.height;
  const lumGrid = sampleGridLuminance(ctx, w, h, grid);

  let suspicious = 0;
  let maxDelta = 0;
  const deltaThreshold = isDark ? 0.12 : 0.1;

  for (let i = 0; i < lumGrid.length; i++) {
    const lum = lumGrid[i];
    const delta = Math.abs(lum - expectLum);
    maxDelta = Math.max(maxDelta, delta);
    if (isDark && lum > expectLum + deltaThreshold) suspicious++;
    else if (!isDark && lum < expectLum - deltaThreshold) suspicious++;
  }

  return {
    samples: grid * grid,
    suspiciousClusters: suspicious,
    maxLocalVariance: Math.round(maxDelta * 10000) / 10000,
    suggestion: suspicious >= 2 ? "warn" : "pass",
  };
}
