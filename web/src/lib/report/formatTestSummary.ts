import type { HardwareTest } from "@/lib/store/testStore";
import type { TestMetricsMap } from "@/lib/types/testMetrics";
import type { TestStatus } from "@/lib/store/testStore";

type Lang = "vi" | "en";

export function formatTestSummary(
  testId: HardwareTest,
  status: TestStatus,
  metrics: TestMetricsMap | undefined,
  lang: Lang
): string {
  const m = metrics?.[testId];
  const vi = lang === "vi";

  if (status === "untested" || status === "testing") {
    return vi ? "Chưa hoàn thành hoặc đang kiểm tra." : "Not completed or still in progress.";
  }

  switch (testId) {
    case "display": {
      const d = m as TestMetricsMap["display"];
      if (!d) return generic(status, vi);
      if (status === "failed") {
        const names = d.failedPatternIds.join(", ");
        return vi
          ? `${d.failed} mẫu lỗi / ${d.totalPatterns} mẫu${names ? ` (${names})` : ""}.`
          : `${d.failed} failed / ${d.totalPatterns} patterns${names ? ` (${names})` : ""}.`;
      }
      const inspected =
        d.inspectedPatternIds && d.inspectedPatternIds.length > 0
          ? vi
            ? ` Đã mở soi ${d.inspectedPatternIds.length}/${d.totalPatterns} mẫu.`
            : ` Inspected ${d.inspectedPatternIds.length}/${d.totalPatterns} patterns.`
          : "";
      return vi
        ? `${d.passed}/${d.totalPatterns} mẫu đạt, ${d.skipped} bỏ qua.${inspected}`
        : `${d.passed}/${d.totalPatterns} patterns pass, ${d.skipped} skipped.${inspected}`;
    }
    case "keyboard": {
      const k = m as TestMetricsMap["keyboard"];
      if (!k) return generic(status, vi);
      const held =
        k.heldKeyCodes.length > 0
          ? vi
            ? ` Phím giữ lâu: ${k.heldKeyCodes.join(", ")}.`
            : ` Long-hold keys: ${k.heldKeyCodes.join(", ")}.`
          : "";
      const chatter =
        k.chatterKeyCodes && k.chatterKeyCodes.length > 0
          ? vi
            ? ` Chatter: ${k.chatterKeyCodes.join(", ")}.`
            : ` Chatter: ${k.chatterKeyCodes.join(", ")}.`
          : "";
      const ghost = k.ghostingRisk
        ? vi
          ? ` Tối đa ${k.maxConcurrentKeys ?? "?"} phím cùng lúc.`
          : ` Up to ${k.maxConcurrentKeys ?? "?"} keys at once.`
        : "";
      const reserved =
        k.reservedUntestedKeyCodes && k.reservedUntestedKeyCodes.length > 0
          ? vi
            ? ` ${k.reservedUntestedKeyCodes.length} phím hệ thống tách riêng: ${k.reservedUntestedKeyCodes.join(", ")}.`
            : ` ${k.reservedUntestedKeyCodes.length} system-reserved key(s) separated: ${k.reservedUntestedKeyCodes.join(", ")}.`
          : "";
      return (
        (vi
          ? `Độ phủ phím cốt lõi ${k.coveragePercent}% (${k.keysTested}/${k.keysTotal}).`
          : `Core-key coverage ${k.coveragePercent}% (${k.keysTested}/${k.keysTotal}).`) +
        held +
        chatter +
        ghost +
        reserved
      );
    }
    case "camera": {
      const c = m as TestMetricsMap["camera"];
      if (!c) return generic(status, vi);
      const fps =
        c.measuredFps != null
          ? vi
            ? ` · FPS đo ${c.measuredFps}${c.frameRate ? ` (cài ${c.frameRate})` : ""}${c.framesSampled != null ? `, ${c.framesSampled} khung/${formatDurationMs(c.frameSampleDurationMs)}` : ""}`
            : ` · measured ${c.measuredFps} fps${c.frameRate ? ` (settings ${c.frameRate})` : ""}${c.framesSampled != null ? `, ${c.framesSampled} frames/${formatDurationMs(c.frameSampleDurationMs)}` : ""}`
          : c.frameRate
            ? ` @ ${c.frameRate} fps`
            : "";
      return vi
        ? `Luồng ${c.width}×${c.height}${fps}${c.deviceLabel ? ` · ${c.deviceLabel}` : ""}.`
        : `Stream ${c.width}×${c.height}${fps}${c.deviceLabel ? ` · ${c.deviceLabel}` : ""}.`;
    }
    case "microphone": {
      const mic = m as TestMetricsMap["microphone"];
      if (!mic) return generic(status, vi);
      const sig = mic.signalDetected
        ? vi
          ? "Có tín hiệu giọng."
          : "Voice signal detected."
        : vi
          ? "Chưa phát hiện tín hiệu rõ."
          : "No clear voice signal.";
      const extra =
        mic.snrDb != null
          ? vi
            ? ` SNR ~${mic.snrDb} dB.`
            : ` SNR ~${mic.snrDb} dB.`
          : "";
      const phases =
        mic.baselineDurationSec != null || mic.speakingDurationSec != null
          ? vi
            ? ` Nền ${mic.baselineDurationSec ?? 0}s, nói ${mic.speakingDurationSec ?? 0}s.`
            : ` Baseline ${mic.baselineDurationSec ?? 0}s, speech ${mic.speakingDurationSec ?? 0}s.`
          : "";
      return `${sig} Peak ${mic.peakDbfs} dBFS, noise floor ${mic.noiseFloorDbfs} dBFS.${extra}${phases}`;
    }
    case "speaker": {
      const s = m as TestMetricsMap["speaker"];
      if (!s) return generic(status, vi);
      const cov = s.freqCoveragePercent ?? Math.round((s.frequenciesHeard.length / Math.max(1, s.frequenciesTotal)) * 100);
      const mapping = s.channelMappingConfirmed
        ? vi
          ? " · kênh đúng vị trí"
          : " · channel placement OK"
        : "";
      const quality = s.distortionReported
        ? vi
          ? " · người dùng báo rè/méo"
          : " · user reported distortion"
        : s.cleanSoundConfirmed
          ? vi
            ? " · âm sạch"
            : " · clean sound"
          : "";
      const volume = s.volumePercent != null
        ? vi
          ? ` · âm lượng ${s.volumePercent}%`
          : ` · volume ${s.volumePercent}%`
        : "";
      return vi
        ? `Đã nghe ${s.frequenciesHeard.length}/${s.frequenciesTotal} tần số (${cov}%) · kênh ${s.channelsHeard.join(", ") || "—"}${s.stereoVerified ? " · stereo OK" : ""}${mapping}${quality}${volume}.`
        : `Heard ${s.frequenciesHeard.length}/${s.frequenciesTotal} frequencies (${cov}%) · channels ${s.channelsHeard.join(", ") || "—"}${s.stereoVerified ? " · stereo OK" : ""}${mapping}${quality}${volume}.`;
    }
    case "touchpad": {
      const t = m as TestMetricsMap["touchpad"];
      if (!t) return generic(status, vi);
      const hasInput = t.likelyTouchpad || t.trailDistancePx > 50 || t.leftClicks > 0 || t.rightClicks > 0 || t.scrollPixels > 0;
      const input = hasInput
        ? vi
          ? "Đã ghi nhận thao tác rê, click hoặc cuộn."
          : "Pointer movement, clicks, or scrolling were recorded."
        : vi
          ? "Chưa đủ pointer input để sàng lọc touchpad."
          : "Insufficient pointer input for touchpad screening.";
      const coverage = t.coverageScore != null
        ? vi
          ? ` Điểm phủ ${t.coverageScore}/100.`
          : ` Coverage score ${t.coverageScore}/100.`
        : "";
      return vi
        ? `${input} ${t.leftClicks}L/${t.rightClicks}R click, ${t.cornersHit}/4 góc, cuộn ${Math.round(t.scrollPixels)}px.${coverage}`
        : `${input} ${t.leftClicks}L/${t.rightClicks}R click, ${t.cornersHit}/4 corners, scrolled ${Math.round(t.scrollPixels)}px.${coverage}`;
    }
    case "battery": {
      const b = m as TestMetricsMap["battery"];
      if (!b) return generic(status, vi);
      const pct = Math.round(b.levelFraction * 100);
      const unavailable = !b.apiSupported
        ? vi
          ? "Battery API không khả dụng trên trình duyệt này."
          : "Battery API unavailable in this browser."
        : "";
      const manual =
        b.manualOsCheckConfirmed && !b.apiSupported
          ? vi
            ? " Người dùng xác nhận đã kiểm tra trạng thái pin/sạc trong hệ điều hành."
            : " User confirmed battery/charging status in the OS."
          : "";
      if (!b.apiSupported) return `${unavailable}${manual}`;
      const observedConfirmed =
        b.statusObservedConfirmed && b.apiSupported
          ? vi
            ? " Người dùng đã đối chiếu trạng thái hiển thị."
            : " User confirmed the displayed state."
          : "";
      return vi
        ? `Pin ${pct}% · ${b.charging ? "đang sạc" : "đang dùng pin"}.${manual}${observedConfirmed}`
        : `Battery ${pct}% · ${b.charging ? "charging" : "on battery"}.${manual}${observedConfirmed}`;
    }
    case "network": {
      const n = m as TestMetricsMap["network"];
      if (!n) return generic(status, vi);
      if (!n.online) return vi ? "Không có kết nối mạng." : "Offline.";
      const parts: string[] = [];
      if (n.httpLatencyMs != null) parts.push(vi ? `độ trễ HTTP ~${n.httpLatencyMs} ms` : `HTTP latency ~${n.httpLatencyMs} ms`);
      if (n.pingJitterMs != null)
        parts.push(vi ? `biến thiên HTTP ~${n.pingJitterMs} ms` : `HTTP delay variation estimate ~${n.pingJitterMs} ms`);
      if (n.downloadMbps != null)
        parts.push(vi ? `tải ~${n.downloadMbps} Mbps` : `download ~${n.downloadMbps} Mbps`);
      if (n.pingSampleCount != null)
        parts.push(
          vi
            ? `${n.pingSamplesUsed ?? n.pingSampleCount}/${n.pingSampleCount} mẫu HTTP dùng cho median`
            : `${n.pingSamplesUsed ?? n.pingSampleCount}/${n.pingSampleCount} HTTP samples used for median`
        );
      if (n.downloadPayloadBytes?.length)
        parts.push(
          vi
            ? `payload tải ${n.downloadPayloadBytes.map(formatBytes).join(" + ")}`
            : `download payload ${n.downloadPayloadBytes.map(formatBytes).join(" + ")}`
        );
      if (n.effectiveType) parts.push(n.effectiveType);
      return parts.length > 0 ? parts.join(" · ") : generic(status, vi);
    }
    default:
      return generic(status, vi);
  }
}

function formatBytes(bytes: number): string {
  if (bytes >= 1_000_000) return `${Math.round(bytes / 100_000) / 10} MB`;
  if (bytes >= 1_000) return `${Math.round(bytes / 100) / 10} KB`;
  return `${bytes} B`;
}

function formatDurationMs(ms: number | undefined): string {
  if (!ms || ms <= 0) return "?s";
  return `${Math.round(ms / 100) / 10}s`;
}

function generic(status: TestStatus, vi: boolean): string {
  if (status === "passed") {
    return vi ? "Người dùng xác nhận hoạt động bình thường." : "User confirmed normal operation.";
  }
  return vi ? "Người dùng báo có vấn đề." : "User reported an issue.";
}
