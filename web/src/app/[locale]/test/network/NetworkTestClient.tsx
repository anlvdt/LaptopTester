"use client";

import React, { useState, useCallback } from "react";
import { useRouter } from "@/i18n/navigation";
import { Icon } from "@/components/shared/icons";
import { Button, Card, Badge, PageHeader, cn } from "@/components/shared/ui-primitives";
import { HomeBreadcrumb } from "@/components/shared/HomeBreadcrumb";
import { useTestStore } from "@/lib/store/testStore";
import { useLocale } from "next-intl";
import { measureNetwork, scoreNetworkQuality } from "@/lib/browser-tests/network/networkMeasure";
import type { NetworkTestMetrics } from "@/lib/types/testMetrics";

function networkQualityLabel(lang: "vi" | "en", quality?: string) {
  if (quality === "good") return lang === "vi" ? "Tốt" : "Good";
  if (quality === "fair") return lang === "vi" ? "Trung bình" : "Fair";
  if (quality === "poor") return lang === "vi" ? "Yếu" : "Poor";
  return lang === "vi" ? "Chưa xác định" : "Unknown";
}

export default function NetworkTestClient() {
  const router = useRouter();
  const { setTestStatus, completeHardwareTest } = useTestStore();
  const locale = useLocale();
  const lang = locale === "en" || locale === "vi" ? locale : "vi";
  const [stage, setStage] = useState<"intro" | "live" | "result">("intro");
  const [metrics, setMetrics] = useState<NetworkTestMetrics | null>(null);
  const [measuring, setMeasuring] = useState(false);
  const [validationMessage, setValidationMessage] = useState("");

  const measure = useCallback(async () => {
    setMeasuring(true);
    setValidationMessage("");
    const { metrics: m } = await measureNetwork();
    setMetrics(m);
    setMeasuring(false);
  }, []);

  function start() {
    setTestStatus("network", "testing");
    setStage("live");
    void measure();
  }

  function finish(r: "passed" | "failed" | "untested") {
    if (
      r === "passed" &&
      (measuring ||
        !metrics ||
        !metrics.online ||
        (metrics.httpLatencyMs == null && metrics.downloadMbps == null) ||
        metrics.quality === "unknown")
    ) {
      setValidationMessage(
        lang === "vi"
          ? "Hãy chờ phép đo mạng hoàn tất trước khi đánh dấu đạt. Bạn vẫn có thể bỏ qua."
          : "Wait for the network measurement to finish before marking this as passed. You can still skip."
      );
      return;
    }
    completeHardwareTest("network",
      r,
      metrics ?? undefined
    );
    router.push("/report");
  }

  const qualityScore = measuring ? 0 : scoreNetworkQuality(metrics);

  return (
    <div className="w-full">
      <HomeBreadcrumb
        items={[{ label: lang === "vi" ? "Bài kiểm tra" : "Tests", href: "/test" }]}
        current={lang === "vi" ? "Mạng" : "Network"}
      />

      <PageHeader
        kicker={lang === "vi" ? "BÀI KIỂM TRA · ~15 giây" : "TEST · ~15s"}
        title={lang === "vi" ? "Mạng" : "Network"}
        subtitle={
          lang === "vi"
            ? "Kiểm tra kết nối, độ trễ và tốc độ tải."
            : "Check connectivity, latency, and download speed."
        }
        right={
          <Badge tone={stage === "live" ? "brand" : "neutral"} leftIcon={<span className={cn("relative inline-block w-2 h-2 rounded-full", stage === "live" ? "bg-brand-600 pulse-dot" : "bg-slate-400")} />}>
            {stage === "live" ? (lang === "vi" ? "Đang chạy" : "Active") : (lang === "vi" ? "Sẵn sàng" : "Ready")}
          </Badge>
        }
      />

      <Card className="overflow-hidden shadow-sm">
        {stage === "intro" && (
          <div className="flex flex-col">
            <div className="flex items-start gap-4 p-5 sm:p-6">
              <div className="flex h-11 w-11 shrink-0 items-center justify-center rounded-md border border-border bg-muted text-foreground">
                <Icon.Network size={20} />
              </div>
              <div className="min-w-0">
                <div className="text-body leading-relaxed text-foreground">
                  {lang === "vi"
                    ? "Đo kết nối, độ trễ và tốc độ tải thực tế."
                    : "Measure connectivity, latency, and real download speed."}
                </div>
                <div className="mt-3 flex flex-wrap gap-2">
                  <Badge tone="neutral" leftIcon={<Icon.Clock size={13} />}>
                    {lang === "vi" ? "~15 giây" : "~15s"}
                  </Badge>
                  <Badge tone="neutral" leftIcon={<Icon.ShieldCheck size={13} />}>
                    {lang === "vi" ? "Không gửi dữ liệu cá nhân" : "No personal data sent"}
                  </Badge>
                </div>
              </div>
            </div>
            <div className="flex justify-end border-t border-border px-5 py-4 sm:px-6">
              <Button size="md" variant="primary" onClick={start} rightIcon={<Icon.ArrowRight size={16} />}>
                {lang === "vi" ? "Bắt đầu" : "Start"}
              </Button>
            </div>
          </div>
        )}

        {stage === "live" && (
          <div className="p-6 sm:p-8">
            <NetworkVisual
              lang={lang}
              measuring={measuring}
              online={metrics?.online ?? (typeof navigator !== "undefined" ? navigator.onLine : true)}
              score={qualityScore}
              httpLatencyMs={metrics?.httpLatencyMs}
              downloadMbps={metrics?.downloadMbps}
              quality={metrics?.quality}
            />
            {measuring && (
              <p className="mt-4 text-body text-[#475569] dark:text-zinc-300">
                {lang === "vi" ? "Đang đo độ trễ HTTP và băng thông..." : "Measuring HTTP latency and throughput..."}
              </p>
            )}
            {metrics && (
              <div className="mt-4 grid grid-cols-2 sm:grid-cols-3 gap-3">
                <Metric label={lang === "vi" ? "Trực tuyến" : "Online"} value={metrics.online ? "✓" : "✗"} />
                <Metric label={lang === "vi" ? "Độ trễ HTTP" : "HTTP latency"} value={metrics.httpLatencyMs != null ? `${metrics.httpLatencyMs} ms` : "—"} />
                <Metric
                  label={lang === "vi" ? "Tải xuống" : "Download"}
                  value={metrics.downloadMbps != null ? `${metrics.downloadMbps} Mbps` : "—"}
                />
                <Metric label={lang === "vi" ? "Chất lượng" : "Quality"} value={networkQualityLabel(lang, metrics.quality)} />
              </div>
            )}
            <div className="mt-6 flex flex-wrap gap-3">
              <Button variant="outline" leftIcon={<Icon.X size={16} />} onClick={() => finish("failed")}>
                {lang === "vi" ? "Có vấn đề" : "Issues found"}
              </Button>
              <Button variant="secondary" leftIcon={<Icon.Refresh size={16} />} onClick={() => void measure()} disabled={measuring}>
                {lang === "vi" ? "Đo lại" : "Re-measure"}
              </Button>
              <Button variant="outline" leftIcon={<Icon.ChevronRight size={16} />} onClick={() => finish("untested")}>
                {lang === "vi" ? "Bỏ qua bài này" : "Skip this test"}
              </Button>
              <Button variant="success" leftIcon={<Icon.Check size={16} />} onClick={() => finish("passed")}>
                {lang === "vi" ? "Kết nối ổn" : "Connection works"}
              </Button>
            </div>
            {validationMessage && (
              <p role="alert" className="mt-3 text-meta font-medium text-amber-700 dark:text-amber-300">
                {validationMessage}
              </p>
            )}
          </div>
        )}
      </Card>
    </div>
  );
}

function NetworkVisual({
  lang,
  measuring,
  online,
  score,
  httpLatencyMs,
  downloadMbps,
  quality,
}: {
  lang: "vi" | "en";
  measuring: boolean;
  online: boolean;
  score: number;
  httpLatencyMs?: number | null;
  downloadMbps?: number | null;
  quality?: string;
}) {
  const scoreTone = !online ? "bad" : score >= 75 ? "ok" : score >= 50 ? "warn" : "bad";

  return (
    <div className="rounded-[16px] border border-[#E2E8F0] dark:border-zinc-800 bg-white dark:bg-zinc-900 p-5 sm:p-6 shadow-sm overflow-hidden">
      <div className="flex flex-col lg:flex-row gap-6 lg:items-center">
        <div className="relative w-full lg:w-52 aspect-square max-w-[13rem] mx-auto lg:mx-0 rounded-full bg-zinc-50 dark:bg-zinc-950 border border-zinc-200 dark:border-zinc-800 flex items-center justify-center overflow-hidden">
          <div
            className={cn(
              "absolute inset-4 rounded-full border transition-colors",
              measuring ? "border-brand-600/50 animate-pulse" : online ? "border-[#22C55E]/35" : "border-[#EF4444]/35"
            )}
          />
          <div
            className={cn(
              "absolute inset-9 rounded-full border transition-colors",
              online ? "border-[#22C55E]/20" : "border-[#EF4444]/20"
            )}
          />
          <div
            className={cn(
              "relative w-20 h-20 rounded-full flex items-center justify-center shadow-sm z-10",
              online ? "bg-[#F0FDF4] dark:bg-emerald-950/35 text-[#16A34A] dark:text-[#22C55E]" : "bg-[#FEF2F2] dark:bg-rose-950/30 text-[#EF4444]"
            )}
          >
            {measuring ? <Icon.Refresh size={34} className="animate-spin" /> : <Icon.Wifi size={38} />}
            <span
              className={cn(
                "absolute -right-0.5 bottom-2 h-3.5 w-3.5 rounded-full border-2 border-white dark:border-zinc-950",
                online ? "bg-[#22C55E]" : "bg-[#EF4444]"
              )}
              aria-hidden="true"
            />
          </div>
        </div>

        <div className="min-w-0 flex-1">
          <div className="flex flex-wrap items-center gap-2">
            <Badge tone={online ? "ok" : "bad"} leftIcon={online ? <Icon.Check size={14} /> : <Icon.X size={14} />}>
              {online ? (lang === "vi" ? "Online" : "Online") : (lang === "vi" ? "Offline" : "Offline")}
            </Badge>
            <Badge tone={scoreTone} leftIcon={<Icon.Network size={14} />}>
              {quality
                ? `${lang === "vi" ? "Chất lượng" : "Quality"}: ${networkQualityLabel(lang, quality)}`
                : measuring
                  ? (lang === "vi" ? "Đang đo" : "Measuring")
                  : (lang === "vi" ? "Chờ đo" : "Pending")}
            </Badge>
          </div>
          <h3 className="mt-4 text-title sm:text-page font-semibold text-[#0F172A] dark:text-zinc-100 tracking-tight">
            {measuring
              ? lang === "vi"
                ? "Đang vẽ bản đồ kết nối..."
                : "Mapping your connection..."
              : online
              ? lang === "vi"
                ? "Kết nối sẵn sàng"
                : "Connection ready"
              : lang === "vi"
              ? "Không có mạng"
              : "No network"}
          </h3>
          <div className="mt-5 grid grid-cols-1 sm:grid-cols-3 gap-3">
            <Metric label={lang === "vi" ? "Độ trễ HTTP" : "HTTP latency"} value={httpLatencyMs != null ? `${httpLatencyMs} ms` : "—"} />
            <Metric label={lang === "vi" ? "Tải xuống" : "Download"} value={downloadMbps != null ? `${downloadMbps} Mbps` : "—"} />
            <Metric label={lang === "vi" ? "Điểm" : "Score"} value={measuring ? "..." : `${score}/100`} />
          </div>
        </div>
      </div>
    </div>
  );
}

function Metric({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-lg bg-zinc-50 dark:bg-zinc-900 border border-zinc-200 dark:border-zinc-800 p-3">
      <div className="text-caption uppercase tracking-widest text-[#94A3B8] dark:text-zinc-500 font-semibold">{label}</div>
      <div className="mt-0.5 text-body font-semibold text-[#0F172A] dark:text-zinc-200 tnum">{value}</div>
    </div>
  );
}
