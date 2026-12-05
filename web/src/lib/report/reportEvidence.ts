import type { HardwareTest } from "@/lib/store/testStore";
import type { TestMetricsMap } from "@/lib/types/testMetrics";
import type { EvidenceLevel } from "@/lib/diagnostics/evidenceLevels";

export type ReportResultStatus = "pass" | "warn" | "fail" | "untested";
export type ReportEvidenceLevel = Exclude<EvidenceLevel, "E4">;

export const EVIDENCE_LEVEL_LABELS: Record<ReportEvidenceLevel, Record<"vi" | "en", string>> = {
  E0: { vi: "Chưa khả dụng", en: "Unavailable" },
  E1: { vi: "Người dùng xác nhận", en: "User confirmed" },
  E2: { vi: "Trình duyệt quan sát", en: "Browser observed" },
  E3: { vi: "Ước lượng", en: "Estimated" },
};

export function getEvidenceLevelLabel(level: ReportEvidenceLevel, lang: "vi" | "en"): string {
  return EVIDENCE_LEVEL_LABELS[level][lang];
}

export interface ReportEvidence {
  levels: ReportEvidenceLevel[];
  label: string;
  description: string;
}

function resolveEvidenceLevels(
  testId: HardwareTest,
  status: ReportResultStatus,
  metrics: TestMetricsMap,
  computed: ReportEvidenceLevel[],
): ReportEvidenceLevel[] {
  if (status === "untested") return ["E0"];

  const persisted = metrics[testId]?.evidenceLevels?.filter(
    (level): level is ReportEvidenceLevel => level !== "E4",
  );

  if (testId === "battery") {
    const batteryMetrics = metrics.battery;
    if (!batteryMetrics?.apiSupported) return ["E0"];
    const active = persisted?.filter((level) => level !== "E0");
    return active?.length ? active : computed;
  }

  return persisted?.length ? persisted : computed;
}

export function getReportEvidence(
  testId: HardwareTest,
  status: ReportResultStatus,
  metrics: TestMetricsMap,
  lang: "vi" | "en",
): ReportEvidence {
  const vi = lang === "vi";
  if (status === "untested") {
    return {
      levels: ["E0"],
      label: vi ? "Chưa có bằng chứng" : "No evidence yet",
      description: vi ? "Chạy bài này để có dữ liệu thay vì suy đoán." : "Run this test to collect data instead of guessing.",
    };
  }

  let computed: ReportEvidenceLevel[];
  let label: string;
  let description: string;

  switch (testId) {
    case "display": {
      computed = ["E1"];
      label = vi ? "Người dùng quan sát" : "User observed";
      description = vi
        ? "Mẫu hiển thị cần mắt người xác nhận, không phải quét pixel vật lý."
        : "Display patterns rely on human inspection, not a physical pixel scan.";
      break;
    }
    case "keyboard":
      computed = ["E2", "E3"];
      label = vi ? "Sự kiện phím + heuristic" : "Key events + heuristic";
      description = vi
        ? "Trình duyệt ghi nhận phím; chatter/ghosting chỉ là gợi ý sàng lọc."
        : "Browser key events are recorded; chatter/ghosting flags are screening hints.";
      break;
    case "camera":
      computed = ["E2", "E1"];
      label = vi ? "Luồng camera + xác nhận hình ảnh" : "Camera stream + visual check";
      description = vi
        ? "Thông số stream từ API, chất lượng hình ảnh do người dùng xác nhận."
        : "Stream settings come from APIs; image quality is user-confirmed.";
      break;
    case "microphone":
      computed = ["E2", "E3"];
      label = vi ? "Âm thanh số + ước lượng" : "Digital audio + estimate";
      description = vi
        ? "dBFS/SNR không phải đo SPL hay độ nhạy micro đã hiệu chuẩn."
        : "dBFS/SNR are not calibrated SPL or microphone sensitivity measurements.";
      break;
    case "speaker":
      computed = ["E1"];
      label = vi ? "Người dùng nghe và xác nhận" : "User heard and confirmed";
      description = vi
        ? "Trình duyệt phát tone nhưng không đo được SPL, méo tiếng hay đáp tuyến."
        : "The browser plays tones but cannot measure SPL, distortion, or response.";
      break;
    case "touchpad":
      computed = ["E2", "E1"];
      label = vi ? "Pointer events + xác nhận touchpad" : "Pointer events + touchpad confirmation";
      description = vi
        ? "Pointer events không tự chứng minh đó là touchpad tích hợp."
        : "Pointer events do not prove the built-in touchpad was used.";
      break;
    case "battery": {
      const batteryMetrics = metrics.battery;
      if (!batteryMetrics?.apiSupported) {
        return {
          levels: ["E0"],
          label: vi ? "Không khả dụng trong trình duyệt" : "Unavailable in browser",
          description: vi
            ? "Không có dữ liệu sức khỏe pin, cycle count hay dung lượng thiết kế."
            : "No battery health, cycle count, or design-capacity data is exposed.",
        };
      }
      computed = ["E2"];
      label = vi ? "Battery API" : "Battery API";
      description = vi
        ? "Chỉ là mức pin/trạng thái sạc hiện tại, không phải sức khỏe pin."
        : "Current level and charge state only, not battery health.";
      break;
    }
    case "network":
      computed = ["E3"];
      label = vi ? "Ước lượng HTTP" : "HTTP estimate";
      description = vi
        ? "Không phải ICMP ping, RFC 3393 jitter hay RFC 6349 throughput."
        : "Not ICMP ping, RFC 3393 jitter, or RFC 6349 throughput.";
      break;
    default:
      computed = ["E0"];
      label = vi ? "Không rõ" : "Unknown";
      description = vi
        ? "Không có bằng chứng phù hợp để báo cáo."
        : "No suitable evidence is available for this row.";
      break;
  }

  return {
    levels: resolveEvidenceLevels(testId, status, metrics, computed),
    label,
    description,
  };
}
