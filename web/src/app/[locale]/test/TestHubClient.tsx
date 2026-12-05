"use client";

import { useEffect, useMemo, useRef } from "react";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { TEST_CATALOG } from "@/lib/data/testCatalog";
import { Icon } from "@/components/shared/icons";
import { HomeBreadcrumb } from "@/components/shared/HomeBreadcrumb";
import { useTestStore } from "@/lib/store/testStore";
import { DeviceInventoryPanel } from "@/components/shared/DeviceInventoryPanel";
import { resolveReportStatus } from "@/lib/diagnostics/autoScoring";
import { Badge, ProgressBar } from "@/components/shared/ui-primitives";

interface TestHubClientProps {
  lang: "vi" | "en";
}

export default function TestHubClient({ lang }: TestHubClientProps) {
  const t = useTranslations("tests");
  const { sessionType, setSessionType, statuses, objectives } = useTestStore();
  const hubSessionInitialized = useRef(false);

  useEffect(() => {
    if (hubSessionInitialized.current) return;
    hubSessionInitialized.current = true;
    if (sessionType !== "detailed") {
      setSessionType("detailed");
    }
  }, [sessionType, setSessionType]);

  const { completedTests, progressPercent } = useMemo(() => {
    const total = TEST_CATALOG.length;
    const completed = TEST_CATALOG.filter((item) => {
      const storeStatus = statuses[item.key];
      if (storeStatus === "untested" || storeStatus === "testing") return false;
      return true;
    }).length;
    return {
      completedTests: completed,
      progressPercent: Math.round((completed / total) * 100),
    };
  }, [statuses]);

  const hasAttention = useMemo(
    () =>
      TEST_CATALOG.some((item) => {
        const storeStatus = statuses[item.key];
        if (storeStatus === "untested" || storeStatus === "testing") return false;
        const report = resolveReportStatus(storeStatus, objectives[item.key]);
        return report === "fail" || report === "warn";
      }),
    [statuses, objectives],
  );

  return (
    <div className="mx-auto w-full max-w-6xl px-5 pb-12 pt-6 sm:px-8">
      <HomeBreadcrumb current={lang === "vi" ? "Kiểm tra" : "Checks"} />
      <div className="mb-6">
        <h1 className="text-2xl font-bold leading-tight tracking-tight text-foreground sm:text-page">
          {t("hubHeading")}
        </h1>
        <p className="mt-2 max-w-xl text-body leading-relaxed text-muted-foreground">
          {t("hubSubheading")}
        </p>
      </div>

      <Link
        href="/test/quick"
        className="group mb-6 flex min-h-[132px] flex-col gap-4 rounded-lg border border-brand-600/35 bg-brand-600/[0.06] p-5 transition-colors hover:border-brand-600/60 hover:bg-brand-600/[0.09] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 focus-visible:ring-offset-2 sm:flex-row sm:items-center"
      >
        <div className="flex h-12 w-12 shrink-0 items-center justify-center rounded-md bg-brand-600 text-white">
          <Icon.Bolt className="h-5 w-5" />
        </div>
        <div className="min-w-0 flex-1">
          <div className="flex flex-wrap items-center gap-2">
            <h2 className="text-body font-bold text-foreground">{t("hubQuickMode")}</h2>
            <Badge tone="brand" size="sm" className="text-caption font-bold uppercase tracking-wider">
              {t("hubQuickBadge")}
            </Badge>
          </div>
          <p className="mt-1 text-meta leading-relaxed text-muted-foreground">{t("hubQuickModeDesc")}</p>
        </div>
        <div className="inline-flex min-h-11 shrink-0 items-center justify-center gap-2 rounded-full bg-brand-600 px-5 text-meta font-semibold text-white transition-colors group-hover:bg-brand-700">
          {t("hubQuickCta")}
          <Icon.ArrowRight className="h-4 w-4 transition-transform group-hover:translate-x-1" />
        </div>
      </Link>

      {completedTests > 0 && (
        <div className="mb-6 rounded-lg border border-border bg-card p-4 sm:p-5">
          <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
            <div className="min-w-0 flex-1">
              <p className="text-caption font-semibold uppercase tracking-wider text-muted-foreground">
                {t("hubProgress", { done: completedTests, total: TEST_CATALOG.length })}
              </p>
              <div className="mt-2 max-w-md">
                <ProgressBar value={progressPercent} />
              </div>
              {hasAttention && (
                <p className="mt-2 text-meta text-amber-700 dark:text-amber-400">
                  {lang === "vi"
                    ? "Có hạng mục cần xem kỹ — xem báo cáo trước khi quyết định."
                    : "Some items need attention — review the report before deciding."}
                </p>
              )}
            </div>
            <div className="flex flex-wrap gap-2">
              <Link
                href="/report"
                className="inline-flex min-h-10 items-center justify-center gap-2 rounded-full bg-foreground px-4 text-meta font-semibold text-background hover:opacity-90 transition-opacity focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 focus-visible:ring-offset-2"
              >
                <Icon.FileText className="h-3.5 w-3.5" />
                {t("hubViewReport")}
              </Link>
            </div>
          </div>
        </div>
      )}

      <div className="mb-4">
        <h2 className="text-title font-bold tracking-tight text-foreground">{t("hubDetailedMode")}</h2>
        <p className="mt-1 text-meta text-muted-foreground">{t("hubDetailedModeDesc")}</p>
      </div>

      <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
        {TEST_CATALOG.map(({ key, href, icon: TestIcon }) => (
          <Link
            key={key}
            href={href}
            className="group flex min-h-[88px] items-center gap-4 rounded-lg border border-border bg-card p-4 transition-colors hover:border-brand-600/30 hover:bg-muted/20 cursor-pointer focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 focus-visible:ring-offset-2"
          >
            <div className="app-icon-tile shrink-0">
              <TestIcon className="h-5 w-5" />
            </div>
            <div className="flex-1 min-w-0">
              <div className="font-semibold text-body text-foreground">{t(`${key}.name`)}</div>
              <div className="text-meta text-muted-foreground leading-snug break-words">{t(`${key}.description`)}</div>
            </div>
            <div className="hidden sm:inline-flex items-center rounded-full bg-muted px-2.5 py-1 text-caption font-semibold text-muted-foreground">
              {t(`${key}.duration`)}
            </div>
            <Icon.ArrowRight className="h-4 w-4 shrink-0 text-muted-foreground group-hover:text-foreground" />
          </Link>
        ))}
      </div>

      {/* Device inventory stays available, but no longer blocks the primary choice. */}
      <details className="mt-6 group rounded-lg border border-border bg-card">
        <summary className="flex cursor-pointer list-none items-center gap-2 px-4 py-3 text-meta font-semibold text-muted-foreground transition-colors hover:text-foreground">
          <Icon.ArrowRight className="h-3.5 w-3.5 transition-transform group-open:rotate-90" />
          {lang === "vi" ? "Cấu hình thiết bị" : "This device"}
        </summary>
        <div className="px-4 pb-4">
          <DeviceInventoryPanel lang={lang} />
        </div>
      </details>
    </div>
  );
}
