"use client";

import { usePathname } from "next/navigation";
import React, { useEffect, useState } from "react";
import { useTranslations, useLocale } from "next-intl";
import { Link } from "@/i18n/navigation";
import {
  CheckCircle2,
  XCircle,
  RotateCcw,
  Menu,
  X,
  PanelLeftClose,
  PanelLeftOpen,
  FileText,
} from "lucide-react";
import { useTestStore, HardwareTest, TestStatus } from "@/lib/store/testStore";
import { resolveReportStatus, type ObjectiveEvaluation } from "@/lib/diagnostics/autoScoring";
import { ProgressBar, cn } from "@/components/shared/ui-primitives";
import { TEST_CATALOG } from "@/lib/data/testCatalog";
type SidebarStatus = "untested" | "testing" | "passed" | "failed" | "warn";

function resolveSidebarStatus(
  storeStatus: TestStatus,
  objective: ObjectiveEvaluation | undefined
): SidebarStatus {
  if (storeStatus === "untested") return "untested";
  if (storeStatus === "testing") return "testing";
  const report = resolveReportStatus(storeStatus, objective);
  if (report === "pass") return "passed";
  if (report === "fail") return "failed";
  return "warn";
}

export default function TestLayout({ children }: { children: React.ReactNode }) {
  const pathname = usePathname() || "";
  const { statuses, objectives, resetAll, sessionType, setSessionType } = useTestStore();
  const detailedSessionInitialized = React.useRef(false);

  useEffect(() => {
    if (detailedSessionInitialized.current) return;
    detailedSessionInitialized.current = true;
    if (sessionType !== "detailed") {
      setSessionType("detailed");
    }
  }, [sessionType, setSessionType]);
  const [drawerOpen, setDrawerOpen] = useState(false);
  const [sidebarCollapsed, setSidebarCollapsed] = useState(false);
  const [announcement, setAnnouncement] = useState("");
  const tLayout = useTranslations("testLayout");
  const tTests = useTranslations("tests");
  const locale = useLocale();

  // Close drawer on path change
  useEffect(() => {
    setTimeout(() => {
      setDrawerOpen(false);
    }, 0);
  }, [pathname]);

  // Lock the actual scroll host (#main-content) — body is already overflow-hidden.
  useEffect(() => {
    const host = document.getElementById("main-content");
    if (drawerOpen) {
      document.body.style.overflow = "hidden";
      if (host) host.style.overflow = "hidden";
    } else {
      document.body.style.overflow = "";
      if (host) host.style.overflow = "";
    }
    return () => {
      document.body.style.overflow = "";
      if (host) host.style.overflow = "";
    };
  }, [drawerOpen]);

  // Announce test status changes for screen readers
  const prevStatusesRef = React.useRef(statuses);
  useEffect(() => {
    const prev = prevStatusesRef.current;
    for (const item of TEST_CATALOG) {
      const was = prev[item.key];
      const now = statuses[item.key];
      if (was !== now && (now === "passed" || now === "failed")) {
        const name = tTests(`${item.key}.name`);
        const result = now === "passed" ? tLayout("statusPassed") : tLayout("statusFailed");
        setAnnouncement(`${name}: ${result}`);
      }
    }
    prevStatusesRef.current = statuses;
  }, [statuses, tTests, tLayout]);

  const normalizedPath = pathname.replace(/\/$/, "");
  const isTestHub = /\/test$/.test(normalizedPath);

  if (pathname.includes("/test/quick") || isTestHub) {
    return <div className="test-experience flex min-h-full flex-1 flex-col">{children}</div>;
  }

  const totalTests = TEST_CATALOG.length;
  const sidebarStatuses = TEST_CATALOG.map((item) =>
    resolveSidebarStatus(statuses[item.key], objectives[item.key])
  );
  const completedTests = sidebarStatuses.filter((status) =>
    status === "passed" || status === "failed" || status === "warn"
  ).length;
  const passedTests = sidebarStatuses.filter((status) => status === "passed").length;
  const failedTests = sidebarStatuses.filter((status) => status === "failed").length;
  const warnTests = sidebarStatuses.filter((status) => status === "warn").length;
  const progressPercent = Math.round((completedTests / totalTests) * 100);

  const currentItem = TEST_CATALOG.find((item) => pathname.endsWith(item.href));
  const currentKey = currentItem?.key;
  const stepIndex = currentKey ? TEST_CATALOG.findIndex(it => it.key === currentKey) : -1;
  const isStep = stepIndex >= 0;

  return (
    <div className="test-experience min-h-full bg-background text-foreground transition-colors duration-200">
      <div aria-live="polite" aria-atomic="true" className="sr-only">
        {announcement}
      </div>
      <div className="mx-auto flex max-w-7xl flex-col gap-6 px-4 py-6 lg:flex-row lg:gap-8 lg:px-8">
        {/* Desktop sidebar - transformed to a floating card */}
        <div className={cn("hidden lg:block lg:shrink-0 transition-all duration-200", sidebarCollapsed ? "lg:w-14" : "lg:w-64")}>
          <aside className="lg:sticky lg:top-8 max-h-[calc(100dvh-8rem)] overflow-y-auto no-scrollbar bg-card rounded-lg border border-border">
            <div className={cn("flex items-center border-b border-border", sidebarCollapsed ? "justify-center p-2" : "justify-end p-2")}>
              <button
                type="button"
                onClick={() => setSidebarCollapsed(v => !v)}
                title={sidebarCollapsed ? tLayout("expandSidebar") : tLayout("collapseSidebar")}
                aria-label={sidebarCollapsed ? tLayout("expandSidebar") : tLayout("collapseSidebar")}
                className="h-8 w-8 rounded-md flex items-center justify-center text-muted-foreground hover:bg-muted transition-colors cursor-pointer focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500"
              >
                {sidebarCollapsed ? <PanelLeftOpen className="w-3.5 h-3.5" /> : <PanelLeftClose className="w-3.5 h-3.5" />}
              </button>
            </div>
            {sidebarCollapsed ? (
              <CollapsedSidebar statuses={statuses} objectives={objectives} pathname={pathname} tTests={tTests} />
            ) : (
              <div className="p-4">
                <SidebarContent
                  statuses={statuses}
                  objectives={objectives}
                  completedTests={completedTests}
                  totalTests={totalTests}
                  passedTests={passedTests}
                  failedTests={failedTests}
                  warnTests={warnTests}
                  progressPercent={progressPercent}
                  pathname={pathname}
                  resetAll={resetAll}
                  tLayout={tLayout}
                  tTests={tTests}
                  locale={locale}
                />
              </div>
            )}
          </aside>
        </div>

        {/* Main content area */}
        <main className="flex-1 min-w-0 relative">
          {/* Mobile top bar - slimmed down */}
          {isStep && (
            <div className="sticky top-0 z-20 flex items-center gap-3 border-b border-border bg-card/95 px-3 py-1.5 backdrop-blur-sm lg:hidden">
              <button
                type="button"
                onClick={() => setDrawerOpen(true)}
                aria-label={tLayout("openTestList")}
                className="inline-flex h-11 w-11 items-center justify-center rounded-md border border-border text-foreground transition-colors hover:bg-muted"
              >
                <Menu className="h-4.5 w-4.5" />
              </button>
              <div className="min-w-0 flex-1">
                <p className="text-caption font-semibold uppercase leading-none tracking-wider text-muted-foreground">
                  {tLayout("stepOf", { current: stepIndex + 1, total: totalTests })}
                </p>
                <p className="mt-1 truncate text-meta font-bold leading-none text-foreground">
                  {currentItem ? tTests(`${currentItem.key}.name`) : ""}
                </p>
              </div>
              <div className="w-14 flex-shrink-0">
                <ProgressBar value={((stepIndex + 1) / totalTests) * 100} />
              </div>
            </div>
          )}

          <div className="w-full">
            {children}
          </div>
        </main>
      </div>

      {/* Mobile drawer */}
      {drawerOpen && (
        <div
          className="fixed inset-0 z-50 bg-foreground/20 backdrop-blur-sm dark:bg-black/40 lg:hidden"
          onClick={() => setDrawerOpen(false)}
        >
          <div
            className="absolute inset-y-0 left-0 flex w-72 max-w-[85vw] flex-col overflow-y-auto border-r border-border bg-card p-4"
            onClick={(e) => e.stopPropagation()}
          >
            <div className="mb-4 flex items-center justify-between border-b border-border pb-3">
              <h2 className="text-body font-bold text-foreground">{tLayout("openTestList")}</h2>
              <button
                type="button"
                onClick={() => setDrawerOpen(false)}
                aria-label={tLayout("closeTestList")}
                className="inline-flex h-11 w-11 items-center justify-center rounded-md text-muted-foreground transition-colors hover:bg-muted hover:text-foreground"
              >
                <X className="w-4 h-4" />
              </button>
            </div>
            <div className="flex-1 overflow-y-auto">
              <SidebarContent
                statuses={statuses}
                objectives={objectives}
                completedTests={completedTests}
                totalTests={totalTests}
                passedTests={passedTests}
                failedTests={failedTests}
                warnTests={warnTests}
                progressPercent={progressPercent}
                pathname={pathname}
                resetAll={resetAll}
                tLayout={tLayout}
                tTests={tTests}
                locale={locale}
              />
            </div>
          </div>
        </div>
      )}
    </div>
  );
}

/* -------- Shared sidebar content -------- */
function SidebarContent({
  statuses,
  objectives,
  completedTests,
  totalTests,
  passedTests,
  failedTests,
  warnTests,
  progressPercent,
  pathname,
  resetAll,
  tLayout,
  tTests,
  locale,
}: {
  statuses: Record<HardwareTest, TestStatus>;
  objectives: Partial<Record<HardwareTest, ObjectiveEvaluation>>;
  completedTests: number;
  totalTests: number;
  passedTests: number;
  failedTests: number;
  warnTests: number;
  progressPercent: number;
  pathname: string;
  resetAll: () => void;
  tLayout: (key: string, values?: Record<string, string | number>) => string;
  tTests: (key: string) => string;
  locale: string;
}) {
  function confirmReset() {
    const message =
      locale === "vi"
        ? "Đặt lại toàn bộ kết quả kiểm tra trong phiên này?"
        : "Reset all test results from this session?";
    if (window.confirm(message)) resetAll();
  }

  return (
    <div className="flex flex-col h-full gap-4">
      <div className="flex items-center justify-between">
        <div>
          <h2 className="text-body font-bold tracking-tight leading-none text-foreground">
            {tLayout("title")}
          </h2>
          <p className="text-muted-foreground text-caption mt-1 font-medium">{tLayout("subtitle")}</p>
        </div>
        <button
          onClick={confirmReset}
          title={tLayout("resetTitle")}
          aria-label={tLayout("resetTitle")}
          className="flex h-8 w-8 cursor-pointer items-center justify-center rounded-md text-muted-foreground transition-colors hover:bg-rose-50 hover:text-rose-700 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 dark:hover:bg-rose-950/20 dark:hover:text-rose-400"
        >
          <RotateCcw className="w-3.5 h-3.5" />
        </button>
      </div>

      {/* Progress card */}
      <div className="bg-muted/30 rounded-lg border border-border p-3">
        <div className="flex items-center justify-between text-caption mb-1.5">
          <span className="text-muted-foreground font-medium">{tLayout("sessionOverview")}</span>
          <span className="font-bold text-foreground tnum">
            {completedTests}/{totalTests} ({progressPercent}%)
          </span>
        </div>
        <div className="mt-2 flex flex-wrap items-center justify-between gap-y-1 text-caption font-semibold text-muted-foreground">
          <span className="flex items-center gap-1">
            <span className="w-1.5 h-1.5 rounded-full bg-[#16A34A] dark:bg-emerald-500" />
            {tLayout("statusPassed")}:
            {passedTests}
          </span>
          <span className="flex items-center gap-1">
            <span className="w-1.5 h-1.5 rounded-full bg-amber-500" />
            {tLayout("statusWarn")}:
            {warnTests}
          </span>
          <span className="flex items-center gap-1">
            <span className="w-1.5 h-1.5 rounded-full bg-[#EF4444] dark:bg-rose-500" />
            {tLayout("statusFailed")}:
            {failedTests}
          </span>
          <span className="flex items-center gap-1">
            <span className="w-1.5 h-1.5 rounded-full bg-[#CBD5E1] dark:bg-zinc-700" />
            {tLayout("statusUntested")}:
            {totalTests - completedTests}
          </span>
        </div>
      </div>

      {completedTests > 0 && (
        <div className="space-y-2 rounded-lg border border-border bg-muted/20 p-3">
          <p className="text-caption font-bold uppercase tracking-wider text-muted-foreground">
            {tLayout("nextSteps")}
          </p>
          <p className="text-caption leading-snug text-muted-foreground">{tLayout("reportHint")}</p>
          <div className="flex flex-col gap-1.5 pt-1">
            <Link
              href="/report"
              className="inline-flex min-h-9 items-center justify-center gap-2 rounded-lg bg-foreground px-3 text-caption font-bold text-background hover:opacity-90 transition-opacity focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500"
            >
              <FileText className="w-3.5 h-3.5" />
              {tLayout("viewReport")}
            </Link>
          </div>
        </div>
      )}

      <p className="px-0.5 text-caption leading-snug text-muted-foreground">{tLayout("keyboardHint")}</p>

      {/* Test list */}
      <nav className="space-y-1 flex-1">
        {TEST_CATALOG.map((item) => {
          const IconComponent = item.icon;
          const isActive = pathname.endsWith(item.href);
          const status = resolveSidebarStatus(statuses[item.key], objectives[item.key]);
          return (
            <Link key={item.key} href={item.href} className="block">
              <div
                className={cn(
                  "flex items-center gap-2.5 px-2.5 py-2 rounded-lg border transition-all cursor-pointer",
                  isActive
                    ? "bg-brand-50 dark:bg-brand-600/15 border-brand-200 dark:border-brand-500/40 text-brand-800 dark:text-brand-300"
                    : status === "passed"
                    ? "border-zinc-200 dark:border-zinc-800/60 hover:bg-zinc-50 dark:hover:bg-zinc-800/30 text-brand-700 dark:text-brand-500"
                    : status === "warn"
                    ? "border-zinc-200 dark:border-zinc-800/60 hover:bg-zinc-50 dark:hover:bg-zinc-800/30 text-amber-700 dark:text-amber-400"
                    : status === "failed"
                    ? "border-zinc-200 dark:border-zinc-800/60 hover:bg-zinc-50 dark:hover:bg-zinc-800/30 text-rose-700 dark:text-rose-400"
                    : status === "testing"
                    ? "border-brand-100 dark:border-brand-600/25 bg-brand-50/60 dark:bg-brand-600/10 text-brand-700 dark:text-brand-600"
                    : "border-transparent hover:bg-zinc-50 dark:hover:bg-zinc-800/30 text-zinc-800 dark:text-zinc-300"
                )}
              >
                <div
                  className={cn(
                    "w-7 h-7 rounded-md flex items-center justify-center flex-shrink-0 shadow-sm border",
                    isActive
                      ? "bg-white dark:bg-zinc-900 text-brand-700 dark:text-brand-300 border-brand-200 dark:border-brand-500/40"
                      : status === "passed"
                      ? "bg-brand-50 dark:bg-brand-600/12 text-brand-700 dark:text-brand-500 border-brand-100 dark:border-brand-600/30"
                      : status === "warn"
                      ? "bg-amber-50 dark:bg-amber-950/20 text-amber-600 dark:text-amber-400 border-amber-200 dark:border-amber-900/30"
                      : status === "failed"
                      ? "bg-[#FEF2F2] dark:bg-rose-950/20 text-[#EF4444] dark:text-rose-400 border-[#FEE2E2] dark:border-rose-900/30"
                      : "bg-white dark:bg-zinc-900 text-[#64748B] dark:text-zinc-450 border-zinc-200 dark:border-zinc-800"
                  )}
                >
                  <IconComponent className="w-3.5 h-3.5" />
                </div>
                <div className="min-w-0 flex-1">
                  <p className="text-meta font-semibold leading-tight">{tTests(`${item.key}.name`)}</p>
                  <p className="text-caption text-[#475569] dark:text-zinc-300 leading-snug mt-0.5">
                    {isActive
                      ? tLayout("statusCurrent")
                      : status === "passed"
                      ? tLayout("statusPassed")
                      : status === "warn"
                      ? tLayout("statusWarn")
                      : status === "failed"
                      ? tLayout("statusFailed")
                      : tLayout("statusUntested")}
                  </p>
                </div>
                {status === "passed" && (
                  <CheckCircle2 className="w-3.5 h-3.5 text-brand-600 dark:text-brand-500 flex-shrink-0" />
                )}
                {status === "warn" && (
                  <span className="text-caption font-bold text-amber-600 dark:text-amber-400 flex-shrink-0">!</span>
                )}
                {status === "failed" && (
                  <XCircle className="w-3.5 h-3.5 text-[#EF4444] dark:text-rose-400 flex-shrink-0" />
                )}
                {status === "testing" && (
                  <span className="relative flex h-2 w-2 flex-shrink-0">
                    <span className="animate-ping absolute inline-flex h-full w-full rounded-full bg-brand-600 dark:bg-brand-500 opacity-75" />
                    <span className="relative inline-flex rounded-full h-2 w-2 bg-brand-600 dark:bg-brand-500" />
                  </span>
                )}
              </div>
            </Link>
          );
        })}
      </nav>
    </div>
  );
}

/* -------- Collapsed sidebar (icon-only) -------- */
function CollapsedSidebar({
  statuses,
  objectives,
  pathname,
  tTests,
}: {
  statuses: Record<HardwareTest, TestStatus>;
  objectives: Partial<Record<HardwareTest, ObjectiveEvaluation>>;
  pathname: string;
  tTests: (key: string) => string;
}) {
  return (
    <nav className="flex flex-col items-center gap-1 py-2 px-1">
      {TEST_CATALOG.map((item) => {
        const IconComponent = item.icon;
        const isActive = pathname.endsWith(item.href);
        const status = resolveSidebarStatus(statuses[item.key], objectives[item.key]);
        return (
          <Link key={item.key} href={item.href} className="block">
            <div
              title={tTests(`${item.key}.name`)}
              className={cn(
                "w-9 h-9 rounded-lg flex items-center justify-center border transition-all cursor-pointer relative",
                isActive
                  ? "bg-brand-50 dark:bg-brand-600/15 border-brand-200 dark:border-brand-500/40 text-brand-800 dark:text-brand-300"
                  : status === "passed"
                  ? "border-transparent text-brand-600 dark:text-brand-500 hover:bg-zinc-50 dark:hover:bg-zinc-800/30"
                  : status === "warn"
                  ? "border-transparent text-amber-600 dark:text-amber-400 hover:bg-zinc-50 dark:hover:bg-zinc-800/30"
                  : status === "failed"
                  ? "border-transparent text-rose-600 dark:text-rose-400 hover:bg-zinc-50 dark:hover:bg-zinc-800/30"
                  : "border-transparent text-zinc-500 dark:text-zinc-400 hover:bg-zinc-50 dark:hover:bg-zinc-800/30"
              )}
            >
              <IconComponent className="w-4 h-4" />
              {status === "passed" && (
                <span className="absolute -top-0.5 -right-0.5 w-2.5 h-2.5 rounded-full bg-brand-600 dark:bg-brand-500 border-2 border-white dark:border-zinc-900" />
              )}
              {status === "warn" && (
                <span className="absolute -top-0.5 -right-0.5 w-2.5 h-2.5 rounded-full bg-amber-500 border-2 border-white dark:border-zinc-900" />
              )}
              {status === "failed" && (
                <span className="absolute -top-0.5 -right-0.5 w-2.5 h-2.5 rounded-full bg-rose-500 border-2 border-white dark:border-zinc-900" />
              )}
              {status === "testing" && (
                <span className="absolute -top-0.5 -right-0.5 w-2.5 h-2.5 rounded-full bg-brand-600 border-2 border-white dark:border-zinc-900 animate-pulse" />
              )}
            </div>
          </Link>
        );
      })}
    </nav>
  );
}
