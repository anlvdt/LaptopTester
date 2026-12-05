"use client";

import React, { useState, useEffect, useMemo } from "react";
import { useSearchParams } from "next/navigation";
import { useRouter } from "@/i18n/navigation";
import { Icon } from "@/components/shared/icons";
import { Button, Card, Gauge, cn } from "@/components/shared/ui-primitives";
import { useTestStore, HardwareTest } from "@/lib/store/testStore";
import { formatTestSummary } from "@/lib/report/formatTestSummary";
import { evaluateObjective, resolveReportStatus } from "@/lib/diagnostics/autoScoring";
import type { ReportExportPayload } from "@/lib/report/exportReport";
import { getReportEvidence } from "@/lib/report/reportEvidence";
import { countCompletedTests, hasSufficientReportCoverage } from "@/lib/report/reportCoverage";
import { REPORT_PENALTIES } from "@/lib/diagnostics/thresholds";
import type { ReportResultStatus } from "@/lib/report/reportEvidence";
import { HomeBreadcrumb } from "@/components/shared/HomeBreadcrumb";

const DEMO_MACHINE = {
  brand: "Dell",
  model: "XPS 13 9320",
  year: 2023,
  cpu: "Intel Core i7-1360P",
  ram: 16,
  storage: 512,
  screen: '13.4" FHD+',
};

const DEMO_RESULTS = {
  camera: { status: "pass", vi: "Luồng camera hiển thị, API báo độ phân giải; chất lượng hình do người dùng quan sát.", en: "Camera stream displayed, API reported resolution; image quality was user-observed." },
  microphone: { status: "pass", vi: "Micro có tín hiệu sau pha lấy nền; dBFS/SNR là số đo số trong trình duyệt.", en: "Microphone signal observed after baseline; dBFS/SNR are browser digital-audio readings." },
  speaker: { status: "pass", vi: "Người dùng nghe và xác nhận loa trái/phải, đúng bên, âm sạch.", en: "User heard and confirmed left/right channels, placement, and clean sound." },
  keyboard: { status: "warn", vi: "Phím Shift phải có dấu hiệu giữ lâu; các phím còn lại chỉ được ghi nhận trong phạm vi sự kiện trình duyệt.", en: "Right Shift showed a long-hold hint; remaining keys were observed only through browser key events." },
  touchpad: { status: "pass", vi: "Pointer/click/cuộn được ghi nhận; người dùng xác nhận đang dùng touchpad tích hợp.", en: "Pointer/click/scroll were observed; user confirmed the built-in touchpad was used." },
  display: { status: "pass", vi: "Người dùng đã soi các mẫu màu/gradient; đây là quan sát thị giác, không phải quét pixel vật lý.", en: "User inspected color/gradient patterns; this is visual observation, not a physical pixel scan." },
  battery: { status: "warn", vi: "Pin 78%, đang xả theo API. Sức khỏe pin cần đối chiếu báo cáo hệ điều hành.", en: "Battery 78%, discharging by API. Battery health needs an OS-level report." },
  network: { status: "pass", vi: "Trực tuyến, tốc độ ước lượng qua HTTP fetch timing.", en: "Online, speed estimated via HTTP fetch timing." },
};

const TEST_CATALOG = [
  { id: "camera" as const, nameVi: "Camera", nameEn: "Camera", icon: "Camera" as const },
  { id: "microphone" as const, nameVi: "Micro", nameEn: "Microphone", icon: "Mic" as const },
  { id: "speaker" as const, nameVi: "Loa", nameEn: "Speaker", icon: "Speaker" as const },
  { id: "keyboard" as const, nameVi: "Bàn phím", nameEn: "Keyboard", icon: "Keyboard" as const },
  { id: "touchpad" as const, nameVi: "Touchpad", nameEn: "Touchpad", icon: "Touchpad" as const },
  { id: "display" as const, nameVi: "Màn hình", nameEn: "Display", icon: "Display" as const },
  { id: "battery" as const, nameVi: "Pin & sạc", nameEn: "Battery & charging", icon: "Battery" as const },
  { id: "network" as const, nameVi: "Mạng", nameEn: "Network", icon: "Network" as const },
];

/** Relative impact of each component on overall laptop usability. */
const TEST_WEIGHTS: Record<HardwareTest, number> = {
  display: 1.3,
  keyboard: 1.2,
  battery: 1.2,
  touchpad: 1.0,
  camera: 0.9,
  microphone: 0.9,
  speaker: 0.9,
  network: 0.7,
};

function getPlainResultSummary(status: ReportResultStatus, lang: "vi" | "en"): string {
  const vi = lang === "vi";
  if (status === "pass") return vi ? "Chưa ghi nhận cảnh báo trong mục này." : "No warning was recorded for this item.";
  if (status === "warn") return vi ? "Có dấu hiệu cần xem kỹ hoặc kiểm tra lại." : "Something needs a closer look or another check.";
  if (status === "fail") return vi ? "Bạn hoặc trình duyệt đã ghi nhận có vấn đề." : "You or the browser recorded an issue.";
  return vi ? "Chưa chạy bài kiểm tra này." : "This check has not been run yet.";
}

import { useLocale, useTranslations } from "next-intl";
import { detectSpecs, detectBattery, detectSystemInventory, type DetectedSpecs, type BatteryInfo, type SystemInventory } from "@/lib/utils/hardwareDetector";

export default function ReportPage() {
  const router = useRouter();
  const searchParams = useSearchParams();
  const { statuses, metrics, objectives } = useTestStore();
  const locale = useLocale();
  const tReport = useTranslations("report");
  const lang = (locale === "en" || locale === "vi") ? locale : "vi";
  const [specs, setSpecs] = useState<DetectedSpecs | null>(null);
  const [inventory, setInventory] = useState<SystemInventory | null>(null);
  const [battery, setBattery] = useState<BatteryInfo | null>(null);
  const [mounted, setMounted] = useState(false);
  const [sessionId, setSessionId] = useState("");
  const [generatedDate, setGeneratedDate] = useState("");
 
  useEffect(() => {
    let cancelled = false;
    detectSpecs().then((value) => {
      if (!cancelled) setSpecs(value);
    });
    detectBattery().then((value) => {
      if (!cancelled) setBattery(value);
    });
    detectSystemInventory().then((value) => {
      if (!cancelled) setInventory(value);
    });
    const generatedSessionId = Math.floor(100000 + Math.random() * 900000).toString();
    const generatedDateLabel = new Date().toLocaleDateString(lang === "vi" ? "vi-VN" : "en-US");
    window.setTimeout(() => {
      if (cancelled) return;
      setMounted(true);
      setSessionId(generatedSessionId);
      setGeneratedDate(generatedDateLabel);
    }, 0);
    return () => {
      cancelled = true;
    };
  }, [lang]);

  // A sample is always explicit. An empty or fully skipped session must never
  // be replaced with a convincing-looking demo report.
  const isSample = searchParams.get("sample") === "true";
  const completedTestCount = countCompletedTests(statuses);
  const hasSufficientCoverage = isSample || hasSufficientReportCoverage(statuses);
  const effectiveObjectives = useMemo(
    () =>
      Object.fromEntries(
        TEST_CATALOG.map(({ id }) => [
          id,
          metrics[id] ? evaluateObjective(id, metrics[id]) : objectives[id],
        ]),
      ) as typeof objectives,
    [metrics, objectives],
  );

  // Calculate dynamic score and metrics based on store
  const { score, passedCount, warnCount, failCount, untestedCount, listResults } = useMemo(() => {
    if (isSample) {
      return {
        score: 87,
        passedCount: 6,
        warnCount: 2,
        failCount: 0,
        untestedCount: 0,
        listResults: TEST_CATALOG.map((item) => {
          const demo = DEMO_RESULTS[item.id];
          return {
            id: item.id,
            name: lang === "vi" ? item.nameVi : item.nameEn,
            icon: item.icon,
            status: demo.status,
            desc: lang === "vi" ? demo.vi : demo.en,
          };
        }),
      };
    }

    // Real live report calculations
    let calculatedScore = 100;
    let p = 0;
    let w = 0;
    let f = 0;
    let u = 0;

    const list = TEST_CATALOG.map((item) => {
      const storeStatus = statuses[item.id];
      const objective = effectiveObjectives[item.id];
      let status: "pass" | "warn" | "fail" | "untested" = "pass";
      let desc = formatTestSummary(item.id, storeStatus, metrics, lang);

      if (storeStatus === "untested" || storeStatus === "testing") {
        // Untested/incomplete is "unknown", not a defect — penalise lightly
        // for incompleteness and surface it separately from real warnings.
        u++;
        calculatedScore -= REPORT_PENALTIES.untested;
        status = "untested";
        desc =
          storeStatus === "testing"
            ? lang === "vi"
              ? "Bài đang chạy dở — phiên bị gián đoạn. Chạy lại để có kết quả."
              : "Check was left mid-run — session interrupted. Re-run it for a result."
            : lang === "vi"
              ? "Chưa kiểm tra — chạy bài này để có kết quả."
              : "Not tested yet — run this check to get a result.";
      } else {
        status = resolveReportStatus(storeStatus, objective);
        // Weight penalties by how much the component matters to a laptop's
        // Usability heuristic: a failed display matters more than elevated HTTP latency.
        const weight = TEST_WEIGHTS[item.id] ?? 1;
        if (status === "pass") p++;
        else if (status === "fail") {
          f++;
          calculatedScore -= Math.round(REPORT_PENALTIES.failBase * weight);
        } else {
          w++;
          calculatedScore -= Math.round(REPORT_PENALTIES.warnBase * weight);
        }
        if (objective && objective.verdict !== "pass") {
          const extra = lang === "vi" ? objective.reasonsVi.join("; ") : objective.reasonsEn.join("; ");
          if (extra) desc = `${desc} · ${extra}`;
        }
      }

      return {
        id: item.id,
        name: lang === "vi" ? item.nameVi : item.nameEn,
        icon: item.icon,
        status,
        desc,
      };
    });

    return {
      score: Math.max(0, calculatedScore),
      passedCount: p,
      warnCount: w,
      failCount: f,
      untestedCount: u,
      listResults: list,
    };
  }, [isSample, statuses, metrics, effectiveObjectives, lang]);

  const statusRank = (status: string) => {
    if (status === "fail") return 0;
    if (status === "warn") return 1;
    if (status === "untested") return 2;
    return 3;
  };

  const sortedResults = useMemo(
    () => [...listResults].sort((a, b) => statusRank(a.status) - statusRank(b.status)),
    [listResults],
  );

  const attentionResults = useMemo(
    () => sortedResults.filter((item) => item.status === "fail" || item.status === "warn"),
    [sortedResults],
  );

  const exportPayload = useMemo((): ReportExportPayload | null => {
    if (isSample || !mounted || !hasSufficientCoverage) return null;
    return {
      generatedAt: generatedDate,
      sessionId,
      locale: lang,
      score,
      passedCount,
      warnCount,
      failCount,
      specs,
      inventory,
      battery,
      statuses,
      metrics,
      objective: effectiveObjectives,
      tests: listResults.map((t) => {
        const testId = t.id as HardwareTest;
        const status = t.status as ReportResultStatus;
        const evidence = getReportEvidence(testId, status, metrics, lang);
        return {
          id: testId,
          name: t.name,
          status: status as "pass" | "warn" | "fail" | "untested",
          description: t.desc,
          evidence,
          evidenceLevels: metrics[testId]?.evidenceLevels,
        };
      }),
    };
  }, [
    isSample,
    mounted,
    hasSufficientCoverage,
    generatedDate,
    sessionId,
    lang,
    score,
    passedCount,
    warnCount,
    failCount,
    specs,
    inventory,
    battery,
    statuses,
    metrics,
    effectiveObjectives,
    listResults,
  ]);

  const verdict = useMemo(() => {
    if (!hasSufficientCoverage) {
      return lang === "vi" ? "Chưa đủ dữ liệu để kết luận" : "Not enough data for an overall conclusion";
    }
    if (failCount > 0) {
      return lang === "vi"
        ? `${failCount} hạng mục có vấn đề cần kiểm tra lại`
        : `${failCount} item(s) have issues and need another check`;
    }
    if (warnCount > 0) {
      return lang === "vi"
        ? `${warnCount} hạng mục cần xem kỹ trước khi quyết định`
        : `${warnCount} item(s) need a closer look before deciding`;
    }
    if (untestedCount > 0) {
      return lang === "vi"
        ? "Các mục đã chạy chưa ghi nhận cảnh báo"
        : "No warnings were recorded in the checks you ran";
    }
    return lang === "vi"
      ? "Chưa ghi nhận vấn đề trong các mục đã kiểm tra"
      : "No issues were recorded in the completed checks";
  }, [failCount, warnCount, untestedCount, hasSufficientCoverage, lang]);

  function scrollToAttention() {
    const host = document.getElementById("main-content");
    const el = document.getElementById("attention-results");
    if (!el) return;
    if (host) {
      const top = el.getBoundingClientRect().top - host.getBoundingClientRect().top + host.scrollTop - 80;
      host.scrollTo({ top: Math.max(0, top), behavior: "smooth" });
      return;
    }
    el.scrollIntoView({ behavior: "smooth", block: "start" });
  }

  if (!isSample && completedTestCount === 0) {
    return (
      <main className="mx-auto flex w-full max-w-3xl flex-1 flex-col justify-center px-5 py-10 sm:px-8">
        <HomeBreadcrumb current={lang === "vi" ? "Báo cáo" : "Report"} />
        <Card className="mt-6 p-6 text-center sm:p-10">
          <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-brand-50 text-brand-700 dark:bg-brand-600/12 dark:text-brand-500">
            <Icon.Laptop size={22} />
          </div>
          <h1 className="mt-5 text-title font-bold tracking-tight text-foreground">
            {lang === "vi" ? "Chưa có kết quả để lập báo cáo" : "No completed checks to report yet"}
          </h1>
          <p className="mx-auto mt-3 max-w-xl text-body leading-relaxed text-muted-foreground">
            {lang === "vi"
              ? "Chạy Quick Test để hoàn tất đủ 8 mục và nhận kết quả tổng."
              : "Run Quick Test to complete all 8 checks and get an overall result."}
          </p>
          <div className="mt-6 flex flex-col justify-center gap-3 sm:flex-row">
            <Button onClick={() => router.push("/test/quick")} leftIcon={<Icon.Bolt size={16} />}>
              {lang === "vi" ? "Bắt đầu kiểm tra" : "Start checking"}
            </Button>
            <Button variant="secondary" onClick={() => router.push("/report?sample=true")} leftIcon={<Icon.Eye size={16} />}>
              {lang === "vi" ? "Xem báo cáo mẫu" : "View sample report"}
            </Button>
          </div>
        </Card>
      </main>
    );
  }

  return (
    <main className="mx-auto max-w-7xl px-5 sm:px-8 pt-6 pb-10">
      {/* Sample banner */}
      {isSample && (
        <div className="mb-6 flex flex-col items-start justify-between gap-3 rounded-lg border border-brand-100 bg-brand-50 p-4 text-brand-700 dark:border-brand-600/35 dark:bg-brand-600/12 dark:text-brand-500 sm:flex-row sm:items-center print:hidden">
          <div className="flex items-center gap-2 text-body font-semibold">
            <Icon.Info size={18} />
            <span>
              {lang === "vi"
                ? "Bạn đang xem báo cáo kiểm tra mẫu của Dell XPS 13."
                : "You are viewing a Dell XPS 13 sample screening report."}
            </span>
          </div>
          <Button
            size="sm"
            variant="primary"
            onClick={() => router.push("/test/quick")}
            leftIcon={<Icon.Bolt size={14} />}
          >
            {lang === "vi" ? "Bắt đầu kiểm tra máy thật" : "Run actual screening"}
          </Button>
        </div>
      )}

      <HomeBreadcrumb current={lang === "vi" ? "Báo cáo kiểm tra laptop" : "Laptop screening report"} className="print:hidden" />

      {/* Hero band — compact dashboard: gauge + verdict + actions fit one viewport */}
      <Card className="overflow-hidden shadow-sm">
        <div className="flex flex-col lg:flex-row gap-6 items-center p-5 sm:p-7 justify-between">
          <div className="flex justify-center shrink-0">
            <Gauge
              value={hasSufficientCoverage ? score : Math.round((completedTestCount / TEST_CATALOG.length) * 100)}
              label={hasSufficientCoverage ? (lang === "vi" ? "Điểm sàng lọc" : "Screening score") : (lang === "vi" ? "Độ phủ" : "Coverage")}
              tone={!hasSufficientCoverage ? "brand" : failCount > 0 ? "bad" : warnCount > 0 ? "warn" : "ok"}
              size={160}
            />
          </div>
          <div className="min-w-0 text-center lg:text-left flex-1">
            <div className="text-caption uppercase tracking-widest text-muted-foreground font-semibold">
              {lang === "vi" ? "BÁO CÁO DÀNH CHO" : "REPORT FOR"}
            </div>
            <h1 className="mt-1 text-title font-bold tracking-tight text-foreground">
              {isSample
                ? `${DEMO_MACHINE.brand} ${DEMO_MACHINE.model}`
                : specs
                ? `${specs.brand || "Unknown"} ${specs.model || "Laptop"}`
                : "My Device / Thiết bị của tôi"}
            </h1>
            <div className="mt-1 text-body leading-relaxed text-muted-foreground">
              {isSample
                ? `${DEMO_MACHINE.cpu} · ${DEMO_MACHINE.ram} GB RAM · ${DEMO_MACHINE.storage} GB SSD · ${DEMO_MACHINE.screen}`
                : specs
                ? [
                    specs.cpu ?? (specs.cores ? `${specs.cores} ${lang === "vi" ? "luồng CPU" : "CPU threads"}` : null),
                    specs.ram ? `${specs.ram} GB RAM` : null,
                    specs.storage ? `${specs.storage} GB SSD` : null,
                    specs.screen,
                  ].filter(Boolean).join(" · ")
                : tReport("sessionFallback")}
            </div>
            <div className={cn(
              "mt-5 inline-flex items-center gap-2 px-3 h-9 rounded-full text-body font-semibold border",
              !hasSufficientCoverage
                ? "bg-brand-50 text-brand-700 border-brand-100 dark:bg-brand-600/12 dark:text-brand-500 dark:border-brand-600/35"
                : failCount > 0
                ? "bg-rose-50 text-rose-700 border-rose-200 dark:bg-rose-950/25 dark:text-rose-400 dark:border-rose-900/40"
                : warnCount > 0
                ? "bg-amber-50 text-amber-700 border-amber-200 dark:bg-amber-950/25 dark:text-amber-400 dark:border-amber-900/40"
                : "bg-[#F0FDF4] text-[#15803D] border-[#DCFCE7] dark:bg-emerald-950/25 dark:text-emerald-400 dark:border-emerald-900/40"
            )}>
              {!hasSufficientCoverage ? <Icon.Info size={16} /> : failCount > 0 ? <Icon.Alert size={16} /> : warnCount > 0 ? <Icon.Alert size={16} /> : <Icon.Check size={16} />} {verdict}
            </div>
            <p className="mt-4 text-body text-muted-foreground max-w-lg leading-relaxed">
              {!hasSufficientCoverage
                ? lang === "vi"
                  ? `${completedTestCount}/8 bài đã hoàn tất. Hoàn tất đủ 8 bài để nhận điểm tổng.`
                  : `${completedTestCount}/8 checks are complete. Finish all 8 to get an overall score.`
                : lang === "vi"
                ? `${passedCount} trên 8 bài đạt trong phiên sàng lọc. ${warnCount + failCount} cần xem xét kỹ${untestedCount > 0 ? `, ${untestedCount} chưa kiểm tra` : ""}.`
                : `${passedCount} of 8 tests passed in this screening session. ${warnCount + failCount} need inspection${untestedCount > 0 ? `, ${untestedCount} not yet tested` : ""}.`}
            </p>
          </div>
          <div className="flex flex-col gap-3 shrink-0 w-full lg:w-auto lg:min-w-[210px] print:hidden">
            {attentionResults.length > 0 ? (
              <Button
                variant="primary"
                onClick={scrollToAttention}
                rightIcon={<Icon.ArrowRight size={16} />}
                className="w-full justify-center"
              >
                {lang === "vi"
                  ? `Xem ${attentionResults.length} mục cần kiểm tra lại`
                  : `Review ${attentionResults.length} item(s)`}
              </Button>
            ) : (
              <Button
                variant="primary"
                onClick={() => router.push("/test/quick")}
                rightIcon={<Icon.ArrowRight size={16} />}
                className="w-full justify-center"
              >
                {lang === "vi" ? "Bắt đầu kiểm tra" : "Start checking"}
              </Button>
            )}
            <div className="grid grid-cols-3 gap-2" aria-label={lang === "vi" ? "Xuất báo cáo" : "Export report"}>
            <Button
              variant="secondary"
              leftIcon={<Icon.Download size={16} />}
              disabled={!exportPayload}
              onClick={async () => { if (!exportPayload) return; const { downloadReportJson } = await import("@/lib/report/exportReport"); downloadReportJson(exportPayload); }}
              className="justify-center"
            >
              JSON
            </Button>
            <Button
              variant="secondary"
              leftIcon={<Icon.Download size={16} />}
              disabled={!exportPayload}
              onClick={async () => { if (!exportPayload) return; const { downloadReportPdf } = await import("@/lib/report/exportReport"); await downloadReportPdf(exportPayload); }}
              className="justify-center"
            >
              PDF
            </Button>
            <Button
              variant="secondary"
              leftIcon={<Icon.Printer size={16} />}
              onClick={() => window.print()}
              className="justify-center"
            >
              {lang === "vi" ? "In" : "Print"}
            </Button>
            </div>
          </div>
        </div>

        {/* Quick stats row */}
        <div className="grid grid-cols-2 sm:grid-cols-4 border-t border-border bg-muted/30">
          <StatCell label={lang === "vi" ? "Đạt" : "Pass"} value={passedCount.toString()} tone="ok" />
          <StatCell label={lang === "vi" ? "Lưu ý" : "Warn"} value={warnCount.toString()} tone="warn" />
          <StatCell label={lang === "vi" ? "Lỗi" : "Fail"} value={failCount.toString()} tone="bad" />
          {isSample ? (
            <StatCell
              label={tReport("sessionDuration")}
              value="58s"
              tone="neutral"
            />
          ) : !hasSufficientCoverage ? (
            <StatCell
              label={lang === "vi" ? "Độ phủ" : "Coverage"}
              value={`${completedTestCount}/${TEST_CATALOG.length}`}
              tone="neutral"
            />
          ) : (
            <StatCell
              label={lang === "vi" ? "Chưa kiểm tra" : "Untested"}
              value={untestedCount.toString()}
              tone="neutral"
            />
          )}
        </div>
      </Card>
      {/* Per-test results */}
      <h2 className="mt-6 mb-3 text-caption uppercase tracking-widest text-muted-foreground font-semibold">
        {lang === "vi" ? "Chi tiết từng bài" : "Test results"}
      </h2>

      {attentionResults.length > 0 && (
        <div id="attention-results" className="mb-4 scroll-mt-24 rounded-lg border border-amber-200 bg-amber-50/70 px-4 py-3 dark:border-amber-900/40 dark:bg-amber-950/20">
          <p className="text-meta font-bold uppercase tracking-wider text-amber-800 dark:text-amber-300">
            {tReport("attentionFirst")} ({attentionResults.length})
          </p>
          <ul className="mt-2 space-y-1 text-meta text-amber-900 dark:text-amber-200">
            {attentionResults.map((item) => (
              <li key={item.id} className="flex items-start gap-2">
                <span className="mt-1.5 h-1.5 w-1.5 shrink-0 rounded-full bg-amber-600" />
                <span>
                  <strong>{item.name}:</strong> {getPlainResultSummary(item.status as ReportResultStatus, lang)}
                </span>
              </li>
            ))}
          </ul>
        </div>
      )}

      {!attentionResults.length && !isSample && failCount === 0 && warnCount === 0 && untestedCount === 0 && (
        <div className="mb-4 rounded-lg border border-emerald-200 bg-emerald-50/70 px-4 py-3 text-meta text-emerald-800 dark:border-emerald-900/35 dark:bg-emerald-950/20 dark:text-emerald-300">
          {tReport("allClear")}
        </div>
      )}
 
      {/* Per-test results — compact 2-col grid so the report fits one screen */}
      <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
        {sortedResults.map((tc) => {
          return (
            <div
              key={tc.id}
              className="bg-card border border-border rounded-lg p-4 flex flex-col gap-3 hover:bg-muted/20 transition-colors"
            >
              <div className="flex items-center gap-3">
                <div
                  className={cn(
                    "w-9 h-9 rounded-lg flex items-center justify-center shrink-0 border shadow-sm",
                    tc.status === "pass"
                      ? "bg-emerald-50 dark:bg-emerald-950/25 text-emerald-600 dark:text-emerald-400 border-emerald-100 dark:border-emerald-900/30"
                      : tc.status === "warn"
                      ? "bg-amber-50 dark:bg-amber-950/25 text-amber-600 dark:text-amber-400 border-amber-100 dark:border-amber-900/30"
                      : tc.status === "untested"
                      ? "bg-muted text-muted-foreground border-border"
                      : "bg-rose-50 dark:bg-rose-950/25 text-rose-600 dark:text-rose-400 border-rose-100 dark:border-rose-900/30"
                  )}
                >
                  {tc.status === "pass" ? (
                    <Icon.Check size={18} />
                  ) : tc.status === "warn" ? (
                    <Icon.Alert size={17} />
                  ) : tc.status === "untested" ? (
                    <Icon.Clock size={17} />
                  ) : (
                    <Icon.X size={18} />
                  )}
                </div>
                <div className="min-w-0 flex-1">
                  <div className="font-semibold text-body text-foreground truncate">{tc.name}</div>
                  <div className="text-meta text-muted-foreground leading-snug truncate">
                    {getPlainResultSummary(tc.status as ReportResultStatus, lang)}
                  </div>
                </div>
                <button
                  type="button"
                  onClick={() => router.push(`/test/${tc.id}`)}
                  className="inline-flex min-h-11 min-w-11 items-center justify-center gap-1 rounded-lg px-2 text-meta text-brand-600 hover:text-brand-700 font-semibold transition-colors print:hidden focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500"
                  aria-label={`${tReport("seeDetail")}: ${tc.name}`}
                >
                  <span className="hidden xl:inline">{tReport("seeDetail")}</span>
                  <Icon.ArrowRight size={14} />
                </button>
              </div>
            </div>
          );
        })}
      </div>

      {mounted ? (
        <div className="mt-12 text-center text-meta text-muted-foreground">
          {lang === "vi"
            ? `Báo cáo này được tạo lúc ${generatedDate}. Phiên kiểm tra #L-${sessionId}.`
            : `Report generated ${generatedDate}. Session #L-${sessionId}.`}
        </div>
      ) : (
        <div className="mt-12 text-center text-meta text-muted-foreground min-h-[20px]" />
      )}
    </main>
  );
}

function StatCell({ label, value, tone }: { label: string; value: string; tone: "ok" | "warn" | "bad" | "neutral" }) {
  const tones = {
    ok: "text-[#15803D] dark:text-emerald-400",
    warn: "text-[#B45309] dark:text-amber-400",
    bad: "text-[#B91C1C] dark:text-[#EF4444]",
    neutral: "text-[#0F172A] dark:text-zinc-150",
  };
  return (
    <div className="border-r border-border p-5 text-center last:border-r-0 sm:p-6 sm:text-left">
      <div className="text-meta font-semibold uppercase tracking-widest text-muted-foreground">{label}</div>
      <div className={cn("mt-1 text-page font-bold tnum leading-tight", tones[tone])}>{value}</div>
    </div>
  );
}
