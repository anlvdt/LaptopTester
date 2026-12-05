"use client";

import React, { useState, useEffect } from "react";
import { useLocale } from "next-intl";
import { useRouter } from "@/i18n/navigation";
import { Icon } from "@/components/shared/icons";
import { Button, Card, Badge, PageHeader, cn } from "@/components/shared/ui-primitives";
import { HomeBreadcrumb } from "@/components/shared/HomeBreadcrumb";
import { useTestStore } from "@/lib/store/testStore";
import { detectBattery, BatteryInfo } from "@/lib/utils/hardwareDetector";

export default function BatteryTestClient() {
  const router = useRouter();
  const { setTestStatus, completeHardwareTest } = useTestStore();
  const lang = useLocale() === "en" ? "en" as const : "vi" as const;
  const [stage, setStage] = useState<"intro" | "live" | "result">("intro");
  const [batInfo, setBatInfo] = useState<BatteryInfo | null>(null);
  const [loading, setLoading] = useState(true);
  const [manualOsCheckConfirmed, setManualOsCheckConfirmed] = useState(false);
  const [statusObservedConfirmed, setStatusObservedConfirmed] = useState(false);
  const [validationMessage, setValidationMessage] = useState("");

  useEffect(() => {
    detectBattery().then((info) => {
      setBatInfo(info);
      setLoading(false);
    });
  }, []);

  function start() {
    setTestStatus("battery", "testing");
    setStage("live");
    setLoading(true);
    setManualOsCheckConfirmed(false);
    setStatusObservedConfirmed(false);
    setValidationMessage("");
    detectBattery().then((info) => {
      setBatInfo(info);
      setLoading(false);
    });
  }

  function finish(r: "passed" | "failed" | "untested") {
    if (r === "passed" && batInfo && !batInfo.apiSupported && !manualOsCheckConfirmed) {
      setValidationMessage(
        lang === "vi"
          ? "Trình duyệt không đọc được Battery API. Hãy xác nhận bạn đã kiểm tra trạng thái pin/sạc trong hệ điều hành trước khi đánh dấu đạt."
          : "The browser cannot read the Battery API. Confirm you checked battery/charging status in the OS before marking this as passed."
      );
      return;
    }
    if (r === "passed" && batInfo?.apiSupported && !statusObservedConfirmed) {
      setValidationMessage(
        lang === "vi"
          ? "Hãy xác nhận bạn đã đối chiếu mức pin và trạng thái sạc hiển thị ở trên trước khi đánh dấu đạt."
          : "Confirm you checked the battery level and charging state shown above before marking as passed."
      );
      return;
    }
    const metrics = batInfo
      ? {
          levelFraction: batInfo.level,
          charging: batInfo.charging,
          chargingTimeSec: batInfo.chargingTime,
          dischargingTimeSec: batInfo.dischargingTime,
          apiSupported: batInfo.apiSupported,
          apiSource: batInfo.apiSupported ? "battery-status-api" as const : "not-available" as const,
          observedDurationSec: 0,
          sampleCount: batInfo.apiSupported ? 1 : 0,
          drainRatePercentPerHour: null,
          levelDeltaPercent: 0,
          manualOsCheckConfirmed,
          statusObservedConfirmed: statusObservedConfirmed || manualOsCheckConfirmed,
        }
      : undefined;
    completeHardwareTest("battery",
      r,
      metrics
    );
    router.push("/test/network");
  }

  function formatTime(seconds: number): string {
    const h = Math.floor(seconds / 3600);
    const m = Math.floor((seconds % 3600) / 60);
    if (h > 0) return `${h}h ${m}m`;
    return `${m}m`;
  }

  return (
    <div className="w-full">
      <HomeBreadcrumb
        items={[{ label: lang === "vi" ? "Bài kiểm tra" : "Tests", href: "/test" }]}
        current={lang === "vi" ? "Pin & sạc" : "Battery & charging"}
      />

      <PageHeader
        kicker={lang === "vi" ? "BÀI KIỂM TRA · ~30 giây" : "TEST · ~30s"}
        title={lang === "vi" ? "Pin & sạc" : "Battery & charging"}
        subtitle={
          lang === "vi"
            ? "Đối chiếu mức pin và trạng thái sạc đang hiển thị."
            : "Check the displayed battery level and charging state."
        }
        right={
          <Badge tone={stage === "live" ? "brand" : "neutral"} leftIcon={<span className={cn("relative inline-block w-2 h-2 rounded-full", stage === "live" ? "bg-brand-600 pulse-dot" : "bg-slate-400")} />}>
            {stage === "live" ? (lang === "vi" ? "Đang chạy" : "Active") : (lang === "vi" ? "Sẵn sàng" : "Ready")}
          </Badge>
        }
      />

      <Card className="overflow-hidden shadow-sm dark:border-zinc-800 dark:bg-zinc-900/50">
        {stage === "intro" && (
          <div className="flex flex-col">
            <div className="flex items-start gap-4 p-5 sm:p-6">
              <div className="flex h-11 w-11 shrink-0 items-center justify-center rounded-md border border-border bg-muted text-foreground">
                <Icon.Battery size={20} />
              </div>
              <div className="min-w-0">
                <div className="text-body leading-relaxed text-foreground">
                  {lang === "vi"
                    ? "Đối chiếu mức pin và trạng thái sạc với hệ điều hành."
                    : "Compare the battery level and charging state with the operating system."}
                </div>
                <div className="mt-3 flex flex-wrap gap-2">
                  <Badge tone="neutral" leftIcon={<Icon.Clock size={13} />}>
                    {lang === "vi" ? "~30 giây" : "~30s"}
                  </Badge>
                  <Badge tone="neutral" leftIcon={<Icon.ShieldCheck size={13} />}>
                    {lang === "vi" ? "Riêng tư" : "Private"}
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
            <h3 className="text-body uppercase tracking-widest text-[#64748B] dark:text-zinc-400 font-semibold mb-3">
              {lang === "vi" ? "Tình trạng pin" : "Battery state"}
            </h3>
            {loading || !batInfo ? (
              <div className="rounded-[12px] border border-[#E2E8F0] dark:border-zinc-800 bg-white dark:bg-zinc-900 p-8 flex items-center justify-center h-48 shadow-sm">
                <div className="flex flex-col items-center gap-3">
                  <div className="w-8 h-8 rounded-full border-2 border-brand-600 border-t-transparent animate-spin" />
                  <span className="text-meta font-medium text-muted-foreground">
                    {lang === "vi" ? "Đang truy vấn Battery API..." : "Querying Battery API..."}
                  </span>
                </div>
              </div>
            ) : !batInfo.apiSupported ? (
              <div className="rounded-[12px] border border-amber-200 dark:border-amber-900/50 bg-amber-50 dark:bg-amber-950/20 p-6 shadow-sm">
                <div className="flex items-start gap-4">
                  <div className="w-10 h-10 rounded-full bg-amber-100 dark:bg-amber-900/40 text-amber-600 dark:text-amber-400 flex items-center justify-center shrink-0">
                    <Icon.Alert size={20} />
                  </div>
                  <div>
                    <div className="font-semibold text-amber-800 dark:text-amber-200">
                      {lang === "vi" ? "Battery API không khả dụng" : "Battery API not available"}
                    </div>
                    <label className="mt-4 flex items-start gap-3 text-body leading-relaxed text-amber-800 dark:text-amber-200">
                      <input
                        type="checkbox"
                        checked={manualOsCheckConfirmed}
                        onChange={(event) => {
                          setValidationMessage("");
                          setManualOsCheckConfirmed(event.target.checked);
                        }}
                        className="mt-1 h-4 w-4 accent-amber-600"
                      />
                      <span>
                        {lang === "vi"
                          ? "Tôi đã kiểm tra trong hệ điều hành: máy nhận pin/sạc bình thường, không báo lỗi pin."
                          : "I checked in the operating system: battery/charging is recognized normally with no battery warning."}
                      </span>
                    </label>
                  </div>
                </div>
              </div>
            ) : (
              <div className="space-y-4">
                <div className="rounded-[12px] border border-[#E2E8F0] dark:border-zinc-800 bg-white dark:bg-zinc-900 p-6 grid grid-cols-1 sm:grid-cols-3 gap-6 shadow-sm">
                  {/* Battery visual */}
                  <div className="flex items-center gap-5">
                    <div className="relative w-32 h-16 border-2 border-[#1E293B] dark:border-zinc-700 rounded-md shadow-sm">
                      <div className="absolute right-[-6px] top-1/2 -translate-y-1/2 w-1.5 h-6 rounded-r bg-[#1E293B] dark:bg-zinc-700" />
                      <div className={cn("absolute inset-1 rounded-sm transition-all duration-500", batInfo.level > 0.3 ? "bg-[#22C55E]" : batInfo.level > 0.15 ? "bg-amber-400" : "bg-[#EF4444]")} style={{ width: `${Math.max(Math.round(batInfo.level * 100) - 2, 2)}%` }} />
                      <div className="absolute inset-0 flex items-center justify-center text-meta font-bold text-white drop-shadow select-none">
                        {batInfo.charging ? (lang === "vi" ? "Đang sạc" : "Charging") : (lang === "vi" ? "Dùng pin" : "Battery")}
                      </div>
                    </div>
                  </div>
                  {/* Real metrics from API */}
                  <Metric2 label={lang === "vi" ? "Mức pin hiện tại" : "Current level"} value={`${Math.round(batInfo.level * 100)}%`} />
                  <Metric2 label={lang === "vi" ? "Nguồn đang dùng" : "Current source"} value={batInfo.charging ? (lang === "vi" ? "Đang cắm sạc (AC)" : "Plugged in (AC)") : (lang === "vi" ? "Đang dùng pin (DC)" : "On battery (DC)")} />
                  {batInfo.chargingTime !== null && (
                    <Metric2 label={lang === "vi" ? "Thời gian sạc đầy" : "Time to full"} value={formatTime(batInfo.chargingTime)} />
                  )}
                  {batInfo.dischargingTime !== null && (
                    <Metric2 label={lang === "vi" ? "Thời gian còn lại" : "Time remaining"} value={formatTime(batInfo.dischargingTime)} />
                  )}
                </div>

                {/* User confirmation checkbox */}
                <label className="flex items-start gap-3 rounded-lg border border-zinc-200 bg-zinc-50 px-3 py-2.5 text-meta leading-relaxed text-[#334155] dark:border-zinc-800 dark:bg-zinc-950 dark:text-zinc-300">
                  <input
                    type="checkbox"
                    checked={statusObservedConfirmed}
                    onChange={(event) => {
                      setValidationMessage("");
                      setStatusObservedConfirmed(event.target.checked);
                    }}
                    className="mt-1 h-4 w-4 accent-brand-600"
                  />
                  <span>
                    {lang === "vi"
                      ? "Tôi đã đối chiếu mức pin và trạng thái sạc hiển thị ở trên."
                      : "I checked the battery level and charging state shown above."}
                  </span>
                </label>

              </div>
            )}

            <div className="mt-8 pt-6 border-t border-[#E2E8F0] dark:border-zinc-800 flex flex-col sm:flex-row gap-3 sm:items-center sm:justify-end">
              <Button variant="outline" leftIcon={<Icon.X size={16} />} onClick={() => finish("failed")} className="cursor-pointer">
                {lang === "vi" ? "Pin có vấn đề" : "Battery issue"}
              </Button>
              <Button variant="outline" leftIcon={<Icon.ChevronRight size={16} />} onClick={() => finish("untested")} className="cursor-pointer">
                {lang === "vi" ? "Bỏ qua bài này" : "Skip this test"}
              </Button>
              <Button
                variant={
                  batInfo?.apiSupported ? (statusObservedConfirmed ? "success" : "secondary") : (manualOsCheckConfirmed ? "success" : "secondary")
                }
                disabled={batInfo?.apiSupported ? !statusObservedConfirmed : !manualOsCheckConfirmed}
                leftIcon={<Icon.Check size={16} />}
                onClick={() => finish("passed")}
                className="cursor-pointer"
              >
                {lang === "vi" ? "Trạng thái khớp" : "State matches"}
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

function Metric2({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <div className="text-meta uppercase tracking-widest text-[#64748B] dark:text-zinc-500 font-semibold">{label}</div>
      <div className="mt-1 text-title font-bold tnum leading-tight text-foreground">{value}</div>
    </div>
  );
}
