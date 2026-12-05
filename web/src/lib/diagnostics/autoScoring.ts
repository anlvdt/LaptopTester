import type { HardwareTest } from "@/lib/store/testStore";
import type { TestMetricsMap } from "@/lib/types/testMetrics";
// Canonical objective thresholds live here (not a separate module) so the
// Node-based diagnostics regression script can execute this file directly
// with type stripping — runtime imports of other TS modules don't resolve
// outside the bundler. Consumers can import from ./thresholds, which
// re-exports this surface under a semantic name.

export const NETWORK_THRESHOLDS = {
  /** HTTP latency above this fails the objective check. */
  failLatencyMs: 250,
  /** HTTP latency above this warns. */
  warnLatencyMs: 120,
  /** Download below this warns (poor). */
  poorDownloadMbps: 2,
  /** Download below this downgrades quality to "fair". */
  fairDownloadMbps: 10,
  /** Delay-variation estimate above this warns. */
  warnJitterMs: 80,
  /** UI readout "good" cut-offs (shown in the network step/detailed view). */
  ui: { okLatencyMs: 120, okJitterMs: 40, okDownloadMbps: 10 },
} as const;

export const KEYBOARD_THRESHOLDS = {
  /** Coverage below this fails the objective check. */
  failCoveragePercent: 40,
  /** Quick sessions need meaningful coverage before the pass action unlocks. */
  quickMinCoveragePercent: 60,
  /** Detailed sessions expect at least this much selected-layout coverage. */
  detailedMinCoveragePercent: 85,
  /**
   * Concurrent keys at which we *suggest* a ghosting check. Most modern
   * keyboards advertise ≥6-key rollover, so 6 simultaneous keys is normal;
   * warn only beyond that. Never escalates to a fail on its own.
   */
  ghostingConcurrentKeys: 8,
  /** Default layout: compact / TKL. Full-size numpad is opt-in. */
  defaultIncludeNumpad: false,
} as const;

export const TOUCHPAD_THRESHOLDS = {
  /** Interaction score below this fails the objective check. */
  failScore: 45,
  /** Interaction score below this warns. */
  warnScore: 70,
  /** Minimum scroll travel for scroll credit (both modes). */
  scrollMinPx: 50,
  /** Trail beyond this without built-in confirmation warns (detailed). */
  trailUnconfirmedPx: 80,
  /** Trail beyond this with <2 corners warns. */
  trailCornerWarnPx: 120,
  /** Quick-mode score weights (corners ×40, left/right click ×20, scroll ×20). */
  quickWeights: { corners: 40, click: 20, scroll: 20 },
  /** Detailed-mode weights (same scroll floor as quick; trail is extra). */
  detailedWeights: { corners: 40, click: 15, scroll: 15, trail: 15 },
  /** Minimum quick-mode score required to pass the Quick Test step. */
  quickPassScore: 70,
} as const;

export function scoreTouchpadQuick(t: {
  cornersHit: number;
  leftClicks: number;
  rightClicks: number;
  scrollPixels: number;
}): number {
  const w = TOUCHPAD_THRESHOLDS.quickWeights;
  return Math.round(
    (t.cornersHit / 4) * w.corners +
      (t.leftClicks > 0 ? w.click : 0) +
      (t.rightClicks > 0 ? w.click : 0) +
      (t.scrollPixels > TOUCHPAD_THRESHOLDS.scrollMinPx ? w.scroll : 0)
  );
}

/** Enough interaction to let the user confirm — right-click is often missing on Mac. */
export function touchpadQuickConfirmReady(t: {
  cornersHit: number;
  leftClicks: number;
  rightClicks: number;
  scrollPixels: number;
} | undefined): boolean {
  if (!t) return false;
  if (t.leftClicks < 1 || t.cornersHit < 3) return false;
  return scoreTouchpadQuick(t) >= TOUCHPAD_THRESHOLDS.quickPassScore;
}

export function scoreTouchpadDetailed(t: {
  cornersHit: number;
  leftClicks: number;
  rightClicks: number;
  scrollPixels: number;
  trailNormalized: number;
}): number {
  const w = TOUCHPAD_THRESHOLDS.detailedWeights;
  return Math.round(
    (t.cornersHit / 4) * w.corners +
      (t.leftClicks > 0 ? w.click : 0) +
      (t.rightClicks > 0 ? w.click : 0) +
      (t.scrollPixels > TOUCHPAD_THRESHOLDS.scrollMinPx ? w.scroll : 0) +
      Math.min(1, t.trailNormalized) * w.trail
  );
}

export const SPEAKER_THRESHOLDS = {
  /** Fewer heard frequencies than this warns. */
  minFrequenciesHeard: 2,
  /** Frequency coverage below this percent warns. */
  minCoveragePercent: 50,
} as const;

export const CAMERA_THRESHOLDS = {
  /** Frames still flowing below this FPS is a warn (often low light);
   *  a fully frozen stream is the only fail-worthy instability. */
  minStreamFps: 5,
} as const;

export const MICROPHONE_THRESHOLDS = {
  /** Clipping frames above this adds a reason. */
  maxClippingEvents: 3,
  /** SNR below this (with signal) adds a reason. */
  minSnrDb: 10,
} as const;

/** Report score penalties — mirrors the desktop 100-point deduction model. */
export const REPORT_PENALTIES = {
  failBase: 12,
  warnBase: 6,
  untested: 4,
} as const;

export type ObjectiveVerdict = "pass" | "warn" | "fail";

export interface ObjectiveEvaluation {
  verdict: ObjectiveVerdict;
  reasonsVi: string[];
  reasonsEn: string[];
}

/**
 * Structural reason: copy can be edited freely without changing the verdict —
 * escalation is driven by `severity`, never by matching reason strings.
 */
interface ObjectiveReason {
  vi: string;
  en: string;
  severity: "warn" | "fail";
}

function buildEvaluation(reasons: ObjectiveReason[]): ObjectiveEvaluation {
  if (reasons.length === 0) {
    return { verdict: "pass", reasonsVi: [], reasonsEn: [] };
  }
  const verdict: ObjectiveVerdict = reasons.some((r) => r.severity === "fail")
    ? "fail"
    : "warn";
  return {
    verdict,
    reasonsVi: reasons.map((r) => r.vi),
    reasonsEn: reasons.map((r) => r.en),
  };
}

const warn = (vi: string, en: string): ObjectiveReason => ({ vi, en, severity: "warn" });
const fail = (vi: string, en: string): ObjectiveReason => ({ vi, en, severity: "fail" });

export function evaluateObjective(
  testId: HardwareTest,
  metrics: TestMetricsMap[HardwareTest] | undefined
): ObjectiveEvaluation {
  if (!metrics) {
    return buildEvaluation([
      warn("Không có dữ liệu đo — chưa thể đánh giá khách quan", "No measurement data — objective evaluation unavailable"),
    ]);
  }

  switch (testId) {
    case "network": {
      const n = metrics as NonNullable<TestMetricsMap["network"]>;
      const reasons: ObjectiveReason[] = [];
      if (!n.online) {
        return buildEvaluation([fail("Không có kết nối mạng", "Device is offline")]);
      }
      if (n.httpLatencyMs == null && n.downloadMbps == null) {
        reasons.push(warn("Chưa đo được độ trễ hoặc tốc độ tải", "Latency and download could not be measured"));
      }
      if (n.quality === "unknown") {
        reasons.push(warn("Chưa xác định được chất lượng mạng", "Network quality is still unknown"));
      }
      if (n.httpLatencyMs != null && n.httpLatencyMs > NETWORK_THRESHOLDS.failLatencyMs) {
        reasons.push(fail(`Độ trễ HTTP rất cao (${n.httpLatencyMs} ms)`, `Very high HTTP latency (${n.httpLatencyMs} ms)`));
      } else if (n.httpLatencyMs != null && n.httpLatencyMs > NETWORK_THRESHOLDS.warnLatencyMs) {
        reasons.push(warn(`Độ trễ HTTP cao (${n.httpLatencyMs} ms)`, `Elevated HTTP latency (${n.httpLatencyMs} ms)`));
      }
      if (n.quality === "poor") {
        reasons.push(warn("Chất lượng mạng kém", "Poor network quality"));
      }
      if (n.downloadMbps != null && n.downloadMbps < NETWORK_THRESHOLDS.poorDownloadMbps) {
        reasons.push(warn(`Băng thông tải thấp (~${n.downloadMbps} Mbps)`, `Low download (~${n.downloadMbps} Mbps)`));
      }
      if (n.pingJitterMs != null && n.pingJitterMs > NETWORK_THRESHOLDS.warnJitterMs) {
        reasons.push(warn(`Biến thiên độ trễ HTTP cao (~${n.pingJitterMs} ms)`, `High HTTP delay variation estimate (~${n.pingJitterMs} ms)`));
      }
      return buildEvaluation(reasons);
    }
    case "microphone": {
      const m = metrics as NonNullable<TestMetricsMap["microphone"]>;
      if (m.autoSuggestion === "fail") {
        return buildEvaluation([fail("Không phát hiện tín hiệu micro đủ mạnh", "No sufficient microphone signal detected")]);
      }
      if (m.autoSuggestion === "warn" && !m.signalDetected) {
        return buildEvaluation([
          warn("Chưa phát hiện giọng nói rõ", "No clear voice signal was detected"),
        ]);
      }
      // Noise, SNR, and clipping estimates are not calibrated measurements.
      // Once enough speech was captured and the user confirms the mic sounds
      // normal, keep these values as report details instead of a false warning.
      return buildEvaluation([]);
    }
    case "keyboard": {
      const k = metrics as NonNullable<TestMetricsMap["keyboard"]>;
      const reasons: ObjectiveReason[] = [];
      const isDetailed = !!k.layoutProfile;
      const minCoverage = isDetailed
        ? KEYBOARD_THRESHOLDS.detailedMinCoveragePercent
        : KEYBOARD_THRESHOLDS.quickMinCoveragePercent;
      if (k.coveragePercent < KEYBOARD_THRESHOLDS.failCoveragePercent) {
        reasons.push(fail(`Độ phủ phím quá thấp (${k.coveragePercent}%)`, `Very low key coverage (${k.coveragePercent}%)`));
      } else if (k.coveragePercent < minCoverage) {
        reasons.push(warn(`Chưa kiểm tra đủ nhóm phím cốt lõi (${k.coveragePercent}%)`, `Core-key coverage is incomplete (${k.coveragePercent}%)`));
      }
      // Long-hold, chatter, and simultaneous-key heuristics stay in the
      // detailed summary, but must not override a user's normal confirmation.
      // System shortcuts can swallow keyup and create false positives.
      return buildEvaluation(reasons);
    }
    case "display": {
      const d = metrics as NonNullable<TestMetricsMap["display"]>;
      const reasons: ObjectiveReason[] = [];
      if (d.failed > 0) {
        reasons.push(fail(`${d.failed} mẫu màn hình đánh dấu lỗi`, `${d.failed} display pattern(s) marked failed`));
      }
      if (d.skipped === d.totalPatterns) {
        return buildEvaluation([warn("Tất cả mẫu đều bỏ qua", "All patterns were skipped")]);
      }
      if (d.inspectionMethod === "quick-fullscreen-patterns") {
        const inspected = d.inspectedPatternIds ?? [];
        const hasContrastPattern =
          inspected.includes("quick-white") ||
          inspected.includes("quick-black") ||
          inspected.includes("quick-gradient");
        if (inspected.length < 3 || !hasContrastPattern) {
          return buildEvaluation([
            warn("Chưa đủ bằng chứng soi màn hình trong Quick Test", "Insufficient Quick Test display inspection evidence"),
          ]);
        }
      } else if (d.inspectionMethod === "detailed-patterns") {
        const inspected = d.inspectedPatternIds ?? [];
        if (inspected.length < d.totalPatterns) {
          reasons.push(warn(
            `Chưa soi đủ mẫu màn hình (${inspected.length}/${d.totalPatterns})`,
            `Display inspection is incomplete (${inspected.length}/${d.totalPatterns})`,
          ));
        }
      }
      return buildEvaluation(reasons);
    }
    case "touchpad": {
      const t = metrics as NonNullable<TestMetricsMap["touchpad"]>;
      const reasons: ObjectiveReason[] = [];
      const score = t.coverageScore !== undefined
        ? t.coverageScore
        : scoreTouchpadQuick(t);
      if (score < TOUCHPAD_THRESHOLDS.failScore) {
        reasons.push(fail(`Chưa thao tác đủ vùng/click/cuộn (${score}/100)`, `Insufficient area/click/scroll coverage (${score}/100)`));
      } else if (score < TOUCHPAD_THRESHOLDS.warnScore) {
        reasons.push(warn(`Độ phủ thao tác touchpad còn thấp (${score}/100)`, `Touchpad interaction coverage is still low (${score}/100)`));
      }
      if (t.cornersHit < 2 && t.trailDistancePx > TOUCHPAD_THRESHOLDS.trailCornerWarnPx) {
        reasons.push(warn("Chưa quét đủ vùng touchpad", "Touchpad area not fully exercised"));
      }
      return buildEvaluation(reasons);
    }
    case "speaker": {
      const s = metrics as NonNullable<TestMetricsMap["speaker"]>;
      const reasons: ObjectiveReason[] = [];
      const cov = s.freqCoveragePercent ?? Math.round((s.frequenciesHeard.length / Math.max(1, s.frequenciesTotal)) * 100);
      const minimumFrequencies = Math.min(SPEAKER_THRESHOLDS.minFrequenciesHeard, Math.max(1, s.frequenciesTotal));
      if (s.frequenciesHeard.length < minimumFrequencies) {
        reasons.push(warn("Chưa nghe đủ âm kiểm tra", "Not enough test tones were confirmed"));
      } else if (cov < SPEAKER_THRESHOLDS.minCoveragePercent) {
        reasons.push(warn(`Độ phủ tần số thấp (${cov}%)`, `Low frequency coverage (${cov}%)`));
      }
      if (s.channelsHeard.length === 0) {
        reasons.push(warn("Chưa xác nhận kênh trái/phải", "No speaker channel confirmed"));
      } else if (s.stereoVerified === false) {
        reasons.push(warn("Chưa xác nhận đủ cả hai kênh stereo", "Both stereo channels not confirmed"));
      }
      if (s.channelMappingConfirmed === false) {
        reasons.push(warn("Người dùng chưa xác nhận kênh trái/phải đúng vị trí", "Left/right channel placement was not confirmed"));
      }
      if (s.distortionReported) {
        reasons.push(fail("Người dùng báo loa rè/méo/lạo xạo", "User reported rattle, distortion, or crackle"));
      } else if (s.cleanSoundConfirmed === false) {
        reasons.push(warn("Chưa xác nhận âm sạch, không rè/méo", "Clean sound without rattle/distortion was not confirmed"));
      }
      return buildEvaluation(reasons);
    }
    case "camera": {
      const c = metrics as NonNullable<TestMetricsMap["camera"]>;
      const reasons: ObjectiveReason[] = [];
      if (c.width < 640 || c.height < 480) {
        reasons.push(warn(`Độ phân giải thấp (${c.width}×${c.height})`, `Low resolution (${c.width}×${c.height})`));
      }
      if (c.frameFrozen) {
        // A fully frozen stream is the only fail-worthy instability.
        reasons.push(fail("Luồng video bị đứng hình", "Video stream appears frozen"));
      } else if (c.streamStable === false) {
        // Frames still flowing below the FPS floor — often low light, not a defect.
        reasons.push(warn(
          "FPS thấp (có thể do thiếu sáng, không hẳn do lỗi camera)",
          "Low frame rate (possibly low light, not necessarily a camera fault)",
        ));
      }
      if (c.fpsMismatch) {
        reasons.push(warn(
          `FPS thực tế (${c.measuredFps ?? "?"}) lệch so với cài đặt (${c.settingsFps ?? c.frameRate})`,
          `Measured FPS (${c.measuredFps ?? "?"}) differs from settings (${c.settingsFps ?? c.frameRate})`,
        ));
      }
      return buildEvaluation(reasons);
    }
    case "battery": {
      const b = metrics as NonNullable<TestMetricsMap["battery"]>;
      if (!b.apiSupported) {
        if (b.manualOsCheckConfirmed && b.statusObservedConfirmed) {
          return buildEvaluation([
            warn(
              "Battery API không khả dụng; người dùng đã xác nhận trạng thái pin/sạc trong hệ điều hành",
              "Battery API unavailable; user confirmed battery/charging status in the OS",
            ),
          ]);
        }
        return buildEvaluation([
          warn(
            "Battery API không khả dụng và chưa có xác nhận kiểm tra trong hệ điều hành",
            "Battery API unavailable and OS-level confirmation is missing",
          ),
        ]);
      }
      if (!b.statusObservedConfirmed) {
        return buildEvaluation([
          warn("Chưa xác nhận đã đối chiếu trạng thái pin/sạc hiển thị", "Displayed battery/charging state was not confirmed"),
        ]);
      }
      return buildEvaluation([]);
    }
    default:
      // Unknown test ids must never silently pass.
      return buildEvaluation([
        warn("Bài kiểm tra chưa có quy tắc đánh giá khách quan", "This check has no objective evaluation rule yet"),
      ]);
  }
}

/** Merge user verdict with objective analysis for stored status */
export function resolveStoredStatus(
  userVerdict: "passed" | "failed" | "untested"
): "passed" | "failed" | "untested" {
  if (userVerdict === "untested") return "untested";
  if (userVerdict === "failed") return "failed";
  return "passed";
}

export function resolveReportStatus(
  storeStatus: "passed" | "failed" | "untested" | "testing",
  objective: ObjectiveEvaluation | undefined
): "pass" | "warn" | "fail" {
  if (storeStatus === "failed") return "fail";
  if (storeStatus === "untested" || storeStatus === "testing") return "warn";
  return objective?.verdict ?? "pass";
}
