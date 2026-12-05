import type { TestMetricsMap } from "@/lib/types/testMetrics";
import type { TestStatus, HardwareTest } from "@/lib/store/testStore";
import type { ObjectiveEvaluation } from "@/lib/diagnostics/autoScoring";
import type { DetectedSpecs, BatteryInfo, SystemInventory } from "@/lib/utils/hardwareDetector";
import type { ReportEvidence } from "@/lib/report/reportEvidence";

export interface ReportExportPayload {
  generatedAt: string;
  sessionId: string;
  locale: "vi" | "en";
  score: number;
  passedCount: number;
  warnCount: number;
  failCount: number;
  specs: DetectedSpecs | null;
  inventory?: SystemInventory | null;
  battery: BatteryInfo | null;
  statuses: Record<HardwareTest, TestStatus>;
  metrics: TestMetricsMap;
  objective: Partial<Record<HardwareTest, ObjectiveEvaluation>>;
  tests: Array<{
    id: HardwareTest;
    name: string;
    status: "pass" | "warn" | "fail" | "untested";
    description: string;
    evidence?: ReportEvidence;
    evidenceLevels?: string[];
  }>;
}

export function downloadReportJson(payload: ReportExportPayload, filename?: string): void {
  const blob = new Blob([JSON.stringify(payload, null, 2)], { type: "application/json" });
  const url = URL.createObjectURL(blob);
  const a = document.createElement("a");
  a.href = url;
  a.download = filename ?? `laptopia-report-${payload.sessionId}.json`;
  a.click();
  URL.revokeObjectURL(url);
}

/* eslint-disable @typescript-eslint/no-explicit-any */
const REPORT_FONT = "BeVietnamPro";

async function ensureReportFonts(doc: any): Promise<void> {
  if (doc.__ltFontsLoaded) return;
  const [regular, bold] = await Promise.all([
    fetch("/fonts/BeVietnamPro-Regular.ttf").then((r) => r.arrayBuffer()),
    fetch("/fonts/BeVietnamPro-Bold.ttf").then((r) => r.arrayBuffer()),
  ]);
  const toBase64 = (buf: ArrayBuffer) => {
    const bytes = new Uint8Array(buf);
    let binary = "";
    const chunk = 8192;
    for (let i = 0; i < bytes.length; i += chunk) {
      binary += String.fromCharCode(...bytes.subarray(i, i + chunk));
    }
    return btoa(binary);
  };
  doc.addFileToVFS(`${REPORT_FONT}-Regular.ttf`, toBase64(regular));
  doc.addFileToVFS(`${REPORT_FONT}-Bold.ttf`, toBase64(bold));
  doc.addFont(`${REPORT_FONT}-Regular.ttf`, REPORT_FONT, "normal");
  doc.addFont(`${REPORT_FONT}-Bold.ttf`, REPORT_FONT, "bold");
  doc.__ltFontsLoaded = true;
}

export async function downloadReportPdf(payload: ReportExportPayload, filename?: string): Promise<void> {
  const { jsPDF } = await import("jspdf");
  const vi = payload.locale === "vi";
  const doc = new jsPDF({ unit: "pt", format: "a4" });

  let fontName: string = REPORT_FONT;
  try {
    await ensureReportFonts(doc);
  } catch {
    // Fall back to helvetica when the Vietnamese font cannot be loaded,
    // so the export still produces a PDF (diacritics may degrade).
    fontName = "helvetica";
  }

  const margin = 48;
  let y = margin;

  const line = (text: string, size = 11, bold = false) => {
    doc.setFont(fontName, bold ? "bold" : "normal");
    doc.setFontSize(size);
    const lines = doc.splitTextToSize(text, 515);
    for (const ln of lines) {
      if (y > 780) {
        doc.addPage();
        y = margin;
      }
      doc.text(ln, margin, y);
      y += size * 1.35;
    }
  };

  line("LaptopTester Web — " + (vi ? "Báo cáo kiểm tra laptop" : "Laptop Screening Report"), 18, true);
  line(`${vi ? "Phiên" : "Session"}: ${payload.sessionId} · ${payload.generatedAt}`, 10);
  line(`${vi ? "Điểm" : "Score"}: ${payload.score}/100 · ${payload.passedCount} ${vi ? "đạt" : "pass"} · ${payload.warnCount} ${vi ? "lưu ý" : "warn"} · ${payload.failCount} ${vi ? "lỗi" : "fail"}`, 11);
  y += 8;

  if (payload.specs) {
    line(vi ? "Thiết bị" : "Device", 12, true);
    line(JSON.stringify(payload.specs, null, 0).slice(0, 400), 9);
    y += 4;
  }

  if (payload.inventory) {
    line(vi ? "Thông số trình duyệt đọc được" : "Browser-observable inventory", 12, true);
    line(JSON.stringify({
      display: payload.inventory.display,
      deviceCounts: payload.inventory.deviceCounts,
      canSelectAudioOutput: payload.inventory.canSelectAudioOutput,
      storageEstimateSupported: payload.inventory.storageEstimateSupported,
    }, null, 0).slice(0, 600), 9);
    y += 4;
  }

  line(vi ? "Chi tiết từng bài" : "Test details", 12, true);
  for (const t of payload.tests) {
    const tag =
      t.status === "pass" ? "PASS" : t.status === "fail" ? "FAIL" : t.status === "untested" ? "SKIP" : "WARN";
    line(`[${tag}] ${t.name}`, 11, true);
    line(t.description, 10);
    if (t.evidence) line(`evidence: ${t.evidence.levels.join("+")} - ${t.evidence.label}. ${t.evidence.description}`, 8);
    if (t.evidenceLevels?.length) {
      line(`evidenceLevels: ${t.evidenceLevels.join("+")}`, 8);
    }
    const m = payload.metrics[t.id];
    if (m) line(`metrics: ${JSON.stringify(m)}`, 8);
    const o = payload.objective[t.id];
    const objectiveReasons = o ? (vi ? o.reasonsVi : o.reasonsEn) : [];
    if (objectiveReasons.length > 0) {
      line(
        (vi ? "Hệ thống: " : "System: ") + objectiveReasons.join("; "),
        9
      );
    }
    y += 4;
  }

  doc.save(filename ?? `laptopia-report-${payload.sessionId}.pdf`);
}
