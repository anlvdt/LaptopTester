"use client";

import React, { useState, useEffect, useRef, useCallback, useMemo } from "react";
import { useRouter } from "@/i18n/navigation";
import { Icon } from "@/components/shared/icons";
import { ProgressBar, cn } from "@/components/shared/ui-primitives";
import { QuickVisual } from "@/components/quick-test";
import { useTestStore, HardwareTest } from "@/lib/store/testStore";
import { useLocale, useTranslations } from "next-intl";
import { detectBattery, type BatteryInfo } from "@/lib/utils/hardwareDetector";
import { Link } from "@/i18n/navigation";
import { Button } from "@/components/shared/ui-primitives";
import { KEYBOARD_THRESHOLDS, touchpadQuickConfirmReady } from "@/lib/diagnostics/thresholds";
import { micConfirmReady } from "@/lib/browser-tests/microphone/micSession";
import type {
  TestMetricsMap,
  BatteryTestMetrics,
  DisplayTestMetrics,
} from "@/lib/types/testMetrics";

type Answer = "passed" | "failed" | "untested";

const QUICK_STEP_ORDER: HardwareTest[] = [
  "display",
  "keyboard",
  "touchpad",
  "camera",
  "microphone",
  "speaker",
  "battery",
  "network",
];

const QUICK_STEP_ICONS: Record<HardwareTest, keyof typeof Icon> = {
  display: "Display",
  keyboard: "Keyboard",
  touchpad: "Touchpad",
  camera: "Camera",
  microphone: "Mic",
  speaker: "Speaker",
  battery: "Battery",
  network: "Network",
};

interface QuickStepCopy {
  id: HardwareTest;
  icon: keyof typeof Icon;
  title: string;
  q: string;
  hint: string;
}

export default function QuickTestClient({ skipWelcome = false }: { skipWelcome?: boolean }) {
  const router = useRouter();
  const tFlow = useTranslations("quickTest.flow");
  const { completeHardwareTest, sessionType, setSessionType } = useTestStore();
  const quickSessionInitialized = useRef(false);

  useEffect(() => {
    if (quickSessionInitialized.current) return;
    quickSessionInitialized.current = true;
    if (sessionType !== "quick") {
      setSessionType("quick");
    }
  }, [sessionType, setSessionType]);
  const locale = useLocale();
  const lang = (locale === "en" || locale === "vi") ? locale : "vi";
  const quickSteps = useMemo<QuickStepCopy[]>(
    () =>
      QUICK_STEP_ORDER.map((id) => ({
        id,
        icon: QUICK_STEP_ICONS[id],
        title: tFlow(`steps.${id}.title`),
        q: tFlow(`steps.${id}.question`),
        hint: tFlow(`steps.${id}.hint`),
      })),
    [tFlow]
  );
  // First-visit welcome. SSR and the first client paint must match:
  // ?welcome=0 is read on the server; sessionStorage is applied after mount.
  const [welcome, setWelcome] = useState(!skipWelcome);

  useEffect(() => {
    if (skipWelcome) return;
    const timer = window.setTimeout(() => {
      if (sessionStorage.getItem("quick-welcomed") === "1") setWelcome(false);
    }, 0);
    return () => window.clearTimeout(timer);
  }, [skipWelcome]);

  const startQuick = useCallback(() => {
    sessionStorage.setItem("quick-welcomed", "1");
    setWelcome(false);
  }, []);

  const [step, setStep] = useState(0);
  const stepRef = useRef(0);
  const [answers, setAnswers] = useState<Record<string, Answer>>({});
  const [battery, setBattery] = useState<BatteryInfo | null>(null);
  const [validationMessage, setValidationMessage] = useState("");
  const [interactedSteps, setInteractedSteps] = useState<Record<string, boolean>>({});
  const [liveMetrics, setLiveMetrics] = useState<Partial<Record<HardwareTest, TestMetricsMap[HardwareTest]>>>({});

  // Live objective metrics captured by each step's visual, keyed by test id.
  const metricsRef = useRef<Partial<Record<HardwareTest, unknown>>>({});
  const handleMetrics = useCallback((id: HardwareTest, m: unknown) => {
    metricsRef.current[id] = m;
    setLiveMetrics((prev) => ({ ...prev, [id]: m as TestMetricsMap[HardwareTest] }));
    setInteractedSteps((prev) => ({ ...prev, [id]: true }));
    setValidationMessage("");
  }, []);

  useEffect(() => {
    detectBattery().then(setBattery);
  }, []);

  useEffect(() => {
    stepRef.current = step;
  }, [step]);

  const total = quickSteps.length;
  const s = quickSteps[step];
  const I = Icon[s.icon];
  const copy = s;

  function buildBatteryMetrics(answer: Answer, existing?: BatteryTestMetrics): BatteryTestMetrics | undefined {
    if (!battery) return undefined;
    return {
      levelFraction: battery.level,
      charging: battery.charging,
      chargingTimeSec: battery.chargingTime,
      dischargingTimeSec: battery.dischargingTime,
      apiSupported: battery.apiSupported,
      apiSource: battery.apiSupported ? "battery-status-api" : "not-available",
      observedDurationSec: existing?.observedDurationSec ?? 0,
      sampleCount: existing?.sampleCount ?? (battery.apiSupported ? 1 : 0),
      drainRatePercentPerHour: existing?.drainRatePercentPerHour ?? null,
      levelDeltaPercent: existing?.levelDeltaPercent ?? 0,
      manualOsCheckConfirmed: !battery.apiSupported && answer === "passed",
      statusObservedConfirmed: answer === "passed" || existing?.statusObservedConfirmed === true,
    };
  }

  function buildDisplayMetrics(answer: Answer, existing?: DisplayTestMetrics): DisplayTestMetrics {
    const totalPatterns = 7; // 6 solid colours + gradient
    const inspectedPatternIds = existing?.inspectedPatternIds ?? [];
    const inspectedCount = inspectedPatternIds.length;
    return {
      totalPatterns,
      passed: answer === "passed" ? inspectedCount : 0,
      failed: answer === "failed" ? 1 : 0,
      skipped: answer === "untested" ? totalPatterns : Math.max(0, totalPatterns - inspectedCount),
      failedPatternIds: answer === "failed" ? ["quick-display"] : [],
      inspectedPatternIds,
      inspectionMethod: inspectedCount > 0 ? "quick-fullscreen-patterns" : undefined,
    };
  }

  function record(answer: Answer) {
    const currentStep = stepRef.current;
    const current = quickSteps[currentStep];
    const id = current.id;
    const metrics = getMetricsForAnswer(id, answer, metricsRef.current[id] as TestMetricsMap[HardwareTest] | undefined);
    const needsInteraction = ["display", "keyboard", "touchpad", "camera", "microphone", "speaker", "battery", "network"].includes(id);
    if (answer === "passed" && needsInteraction && !metrics) {
      setValidationMessage(tFlow("passBlockers.interactFirst"));
      return;
    }
    if (answer === "passed") {
      const blocker = getQuickPassBlocker(id, metrics);
      if (blocker) {
        setValidationMessage(blocker);
        return;
      }
    }

    // Persist metrics, run objective auto-scoring, and resolve the stored status.
    const { status } = completeHardwareTest(id, answer, metrics);
    const recorded: Answer = status === "failed" ? "failed" : answer;
    setAnswers((prev) => ({ ...prev, [id]: recorded }));

    if (currentStep < total - 1) {
      setValidationMessage("");
      const nextStep = currentStep + 1;
      stepRef.current = nextStep;
      setStep(nextStep);
    } else {
      router.push("/report");
    }
  }

  const pct = ((step + 1) / total) * 100;
  const requiresInteraction = ["display", "keyboard", "touchpad", "camera", "microphone", "speaker", "battery", "network"].includes(s.id);
  const currentPassBlocker = interactedSteps[s.id] ? getQuickPassBlocker(s.id, getMetricsForAnswer(s.id, "passed", liveMetrics[s.id])) : null;
  const canMarkPassed = !requiresInteraction || (Boolean(interactedSteps[s.id]) && !currentPassBlocker);
  const passRequirement = currentPassBlocker ?? tFlow("passBlockers.interactHint");

  function getMetricsForAnswer(
    id: HardwareTest,
    answer: Answer,
    current: TestMetricsMap[HardwareTest] | undefined
  ): TestMetricsMap[HardwareTest] | undefined {
    if (id === "battery") return buildBatteryMetrics(answer, current as BatteryTestMetrics | undefined);
    if (id === "display") return buildDisplayMetrics(answer, current as DisplayTestMetrics | undefined);
    if (id === "speaker" && current) {
      const speaker = current as NonNullable<TestMetricsMap["speaker"]>;
      return {
        ...speaker,
        channelsHeard: answer === "passed" ? speaker.channelsHeard : [],
        frequenciesHeard: answer === "passed" ? speaker.frequenciesHeard : [],
        channelMappingConfirmed: answer === "passed",
        cleanSoundConfirmed: answer === "passed",
        distortionReported: answer === "failed",
        stereoVerified: answer === "passed" ? speaker.stereoVerified : false,
      };
    }
    return current;
  }

  // Dynamic question/hint for battery based on real data
  function getBatteryQuestion(): string {
    if (!battery?.apiSupported) {
      return lang === "vi"
        ? "Trạng thái pin và sạc trong hệ điều hành có khớp không?"
        : "Does the battery and charging state match the operating system?";
    }
    const level = Math.round(battery.level * 100);
    return lang === "vi"
      ? `Pin ${level}%${battery.charging ? " · đang sạc" : " · đang dùng pin"}. Trạng thái này có khớp không?`
      : `Battery ${level}%${battery.charging ? " · charging" : " · on battery"}. Does this state match?`;
  }

  function getBatteryHint(): string {
    if (!battery?.apiSupported) {
      return lang === "vi"
        ? "Hãy đối chiếu biểu tượng pin và trạng thái sạc trong hệ điều hành, hoặc mở bài kiểm tra pin chi tiết."
        : "Check the battery icon and charging state in the operating system, or open the detailed battery check.";
    }
    const level = Math.round(battery.level * 100);
    const parts: string[] = [];
    parts.push(`${level}%`);
    if (battery.charging) parts.push(lang === "vi" ? "đang sạc" : "charging");
    if (battery.dischargingTime) parts.push(lang === "vi" ? `còn ~${Math.round(battery.dischargingTime / 60)}ph` : `~${Math.round(battery.dischargingTime / 60)}min left`);
    return parts.join(" · ");
  }

  function getQuestion(): string {
    if (s.id === "battery") return getBatteryQuestion();
    return copy.q;
  }

  function getHint(): string {
    if (s.id === "battery") return getBatteryHint();
    return copy.hint;
  }

  function getQuickPassBlocker(
    id: HardwareTest,
    metrics: TestMetricsMap[HardwareTest] | undefined
  ): string | null {
    if (id === "keyboard") {
      const k = metrics as TestMetricsMap["keyboard"];
      if (!k || k.coveragePercent < KEYBOARD_THRESHOLDS.quickMinCoveragePercent) return tFlow("passBlockers.keyboard");
    }
    if (id === "display") {
      const d = metrics as TestMetricsMap["display"];
      const inspected = d?.inspectedPatternIds ?? [];
      const hasContrastPattern =
        inspected.includes("quick-white") ||
        inspected.includes("quick-black") ||
        inspected.includes("quick-gradient");
      if (!d || inspected.length < 3 || !hasContrastPattern) return tFlow("passBlockers.display");
    }
    if (id === "touchpad") {
      const t = metrics as TestMetricsMap["touchpad"];
      if (!touchpadQuickConfirmReady(t)) return tFlow("passBlockers.touchpadSweep");
    }
    if (id === "camera") {
      const c = metrics as TestMetricsMap["camera"];
      if (
        !c ||
        c.width <= 0 ||
        c.height <= 0 ||
        c.measuredFps == null ||
        (c.frameSampleDurationMs ?? 0) < 1500 ||
        (c.framesSampled ?? 0) < 3 ||
        c.frameFrozen
      ) return tFlow("passBlockers.camera");
    }
    if (id === "battery") {
      const b = metrics as TestMetricsMap["battery"];
      if (!b) {
        return tFlow("passBlockers.battery");
      }
    }
    if (id === "microphone") {
      const m = metrics as TestMetricsMap["microphone"];
      if (!micConfirmReady(m)) return tFlow("passBlockers.microphone");
    }
    if (id === "speaker") {
      const sp = metrics as TestMetricsMap["speaker"];
      if (
        !sp ||
        !sp.channelsHeard.includes("left") ||
        !sp.channelsHeard.includes("right") ||
        sp.frequenciesHeard.length < 1 ||
        !sp.channelMappingConfirmed ||
        !sp.cleanSoundConfirmed ||
        sp.distortionReported
      ) {
        return tFlow("passBlockers.speaker");
      }
    }
    if (id === "network") {
      const n = metrics as TestMetricsMap["network"];
      // The measurement runs automatically on mount; passing requires it to
      // have COMPLETED (httpLatencyMs is only set once the probe pool is
      // aggregated), not merely to have started.
      if (
        !n ||
        !n.online ||
        (n.httpLatencyMs == null && n.downloadMbps == null) ||
        n.quality === "unknown"
      ) return tFlow("passBlockers.network");
    }
    return null;
  }

  // First-visit welcome screen: orients the new visitor before step 1.
  if (welcome) {
    return (
      <div className="flex min-h-0 flex-1 flex-col bg-background transition-colors duration-200">
        <header className="sticky top-0 z-40 border-b border-border bg-card/95 backdrop-blur-md">
          <div className="mx-auto flex h-16 max-w-6xl items-center px-4 sm:px-8">
            <button
              type="button"
              onClick={() => router.push("/")}
              className="-ml-2 inline-flex h-12 items-center gap-2 rounded-md px-3 text-body font-semibold text-muted-foreground hover:bg-muted hover:text-foreground sm:px-4"
              aria-label={tFlow("ui.exit")}
            >
              <Icon.ArrowLeft size={16} />
              {/* eslint-disable-next-line @next/next/no-img-element */}
              <img src="/laptopia-mark.svg" alt="" width={22} height={22} className="h-[22px] w-[22px] rounded-md" draggable={false} />
              <span className="hidden sm:inline">{tFlow("ui.exit")}</span>
            </button>
          </div>
        </header>
        <main className="mx-auto flex w-full max-w-2xl flex-1 flex-col justify-center px-4 py-8 sm:px-8">
          <div className="rounded-lg border border-border bg-card p-6 sm:p-8">
            <div className="flex items-start gap-4">
              <div className="flex h-12 w-12 shrink-0 items-center justify-center rounded-md border border-brand-100 bg-brand-50 text-brand-700 dark:border-brand-600/35 dark:bg-brand-600/12 dark:text-brand-500">
                <Icon.Sparkles size={22} />
              </div>
              <div className="min-w-0">
                <h1 className="text-title font-bold tracking-tight text-foreground">
                  {tFlow("welcome.title")}
                </h1>
                <p className="mt-2 text-body leading-relaxed text-muted-foreground">
                  {tFlow("welcome.subtitle")}
                </p>
              </div>
            </div>
            <p className="mt-5 text-meta font-medium leading-relaxed text-muted-foreground">
              {tFlow("welcome.meta")}
            </p>
            <div className="mt-6 flex flex-wrap items-center gap-3">
              <Button size="lg" variant="primary" onClick={startQuick} rightIcon={<Icon.ArrowRight size={16} />}>
                {tFlow("welcome.start")}
              </Button>
              <Link
                href="/test"
                className="inline-flex h-11 items-center gap-2 rounded-md border border-border px-4 text-sm font-medium text-muted-foreground hover:bg-muted hover:text-foreground"
              >
                {tFlow("welcome.individual")}
              </Link>
            </div>
          </div>
        </main>
      </div>
    );
  }

  return (
    <div className="flex min-h-0 flex-1 flex-col bg-background transition-colors duration-200">
      {/* Slim top bar — replaces site Navbar for focused screening */}
      <header className="sticky top-0 z-40 border-b border-border bg-card/95 backdrop-blur-md">
        <div className="mx-auto flex h-16 max-w-6xl items-center gap-3 px-4 sm:gap-4 sm:px-8">
          <button
            type="button"
            onClick={() => router.push("/")}
            className="-ml-2 inline-flex h-12 items-center gap-2 rounded-md px-3 text-body font-semibold text-muted-foreground transition-colors hover:bg-muted hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 focus-visible:ring-offset-2 sm:px-4"
            aria-label={tFlow("ui.exit")}
          >
            <Icon.ArrowLeft size={16} />
            {/* eslint-disable-next-line @next/next/no-img-element */}
            <img src="/laptopia-mark.svg" alt="" width={22} height={22} className="h-[22px] w-[22px] rounded-md" draggable={false} />
            <span className="hidden sm:inline">{tFlow("ui.exit")}</span>
          </button>
          <div className="flex min-w-0 flex-1 items-center gap-3">
            <div className="whitespace-nowrap text-body font-medium text-foreground">
              {tFlow("ui.stepOf", { current: step + 1, total })}
            </div>
            <div className="min-w-0 flex-1">
              <ProgressBar value={pct} />
            </div>
          </div>
          <button
            type="button"
            onClick={() => record("untested")}
            className="inline-flex h-12 items-center rounded-md px-4 text-body font-medium text-muted-foreground transition-colors hover:bg-muted hover:text-foreground"
          >
            {tFlow("ui.skip")}
          </button>
        </div>
      </header>

      <main className="flex flex-1 items-start justify-center px-4 py-8 sm:px-8 sm:py-12">
        <div className="w-full max-w-5xl">
          {/* Kicker */}
          <div className="mb-3 flex items-center gap-2 text-meta font-semibold uppercase tracking-[0.14em] text-muted-foreground">
            <I size={16} />
            <span>{copy.title}</span>
          </div>
          <h1 className="text-balance text-title font-bold leading-tight tracking-tight text-foreground sm:text-page">
            {getQuestion()}
          </h1>

          {/* Visual per step */}
          <div className="mt-9">
            <QuickVisual id={s.id} batInfo={battery} onMetrics={handleMetrics} />
            {getHint() && (
              <p className="mt-4 inline-flex items-start gap-2 text-body leading-relaxed text-muted-foreground">
                <Icon.Info size={15} className="shrink-0 text-muted-foreground" />
                <span>{getHint()}</span>
              </p>
            )}
          </div>

          {/* Big answer buttons */}
          <div className="mt-9 grid grid-cols-1 sm:grid-cols-2 gap-3">
            <button
              onClick={() => record("failed")}
              className="group relative min-h-28 cursor-pointer rounded-lg border border-border bg-card p-6 text-left transition-colors hover:border-rose-500 hover:bg-rose-50/40 dark:hover:bg-rose-950/15"
            >
              <div className="flex items-center gap-3">
                <div className="flex h-14 w-14 items-center justify-center rounded-full bg-rose-50 text-rose-600 dark:bg-rose-950/30 dark:text-rose-400">
                  <Icon.X size={26} />
                </div>
                <div>
                  <div className="text-body font-semibold text-foreground">
                    {tFlow("ui.failTitle")}
                  </div>
                  <div className="mt-0.5 text-meta text-muted-foreground">
                    {tFlow("ui.failSubtitle")}
                  </div>
                </div>
              </div>
            </button>
            <button
              onClick={() => record("passed")}
              disabled={!canMarkPassed}
              aria-disabled={!canMarkPassed}
              className={cn(
                "group relative min-h-28 rounded-lg border p-6 text-left transition-colors",
                canMarkPassed
                  ? "cursor-pointer border-border bg-card hover:border-brand-600 hover:bg-brand-50/40 dark:hover:bg-brand-600/10"
                  : "cursor-not-allowed border-border bg-muted/40 opacity-70"
              )}
            >
              <div className="flex items-center gap-3">
                <div className="flex h-14 w-14 items-center justify-center rounded-full bg-brand-50 text-brand-700 dark:bg-brand-600/15 dark:text-brand-400">
                  <Icon.Check size={26} />
                </div>
                <div>
                  <div className="text-body font-semibold text-foreground">
                    {tFlow("ui.passTitle")}
                  </div>
                  <div className="mt-0.5 text-meta text-muted-foreground">
                    {canMarkPassed ? tFlow("ui.passSubtitle") : passRequirement}
                  </div>
                </div>
              </div>
            </button>
          </div>
          {validationMessage && (
            <p role="alert" className="mt-3 text-meta font-medium text-amber-700 dark:text-amber-300">
              {validationMessage}
            </p>
          )}

          {/* Step tracker */}
          <div className="mt-10 flex items-center justify-between text-sm">
            <button
              onClick={() => step > 0 && setStep(step - 1)}
              disabled={step === 0}
              className="inline-flex min-h-12 items-center gap-2 rounded-lg px-4 text-[#475569] hover:text-[#0F172A] dark:text-zinc-300 dark:hover:text-zinc-100 disabled:opacity-40 disabled:cursor-not-allowed transition-colors cursor-pointer font-medium"
            >
              <Icon.ArrowLeft size={15} /> {tFlow("ui.back")}
            </button>
            <div className="flex items-center gap-1.5">
              {quickSteps.map((qs, i) => {
                const ans = answers[qs.id];
                const tone =
                  i === step
                    ? "bg-brand-600"
                    : ans === "passed"
                    ? "bg-[#22C55E]"
                    : ans === "failed"
                    ? "bg-[#EF4444]"
                    : ans === "untested"
                    ? "bg-[#94A3B8] dark:bg-zinc-600"
                    : "bg-[#E2E8F0] dark:bg-zinc-800 border border-[#CBD5E1] dark:border-zinc-700";
                return <span key={qs.id} className={cn("w-2 h-2 rounded-full", tone)} />;
              })}
            </div>
            <div className="text-[#475569] dark:text-zinc-400 w-12 text-right tnum">{Math.round(pct)}%</div>
          </div>

        </div>
      </main>
    </div>
  );
}
