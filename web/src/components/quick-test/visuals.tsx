"use client";

import React, { useState, useEffect, useRef, useCallback, useMemo } from "react";
import { createPortal } from "react-dom";
import { useTranslations } from "next-intl";
import { Icon } from "@/components/shared/icons";
import { cn } from "@/components/shared/ui-primitives";
import type { HardwareTest } from "@/lib/store/testStore";
import type { BatteryInfo } from "@/lib/utils/hardwareDetector";
import type {
  BatteryTestMetrics,
  DisplayTestMetrics,
  SpeakerTestMetrics,
  TouchpadTestMetrics,
  NetworkTestMetrics,
} from "@/lib/types/testMetrics";
import { measureNetwork } from "@/lib/browser-tests/network/networkMeasure";
import { NETWORK_THRESHOLDS, KEYBOARD_THRESHOLDS } from "@/lib/diagnostics/thresholds";
import {
  clearPressedKeys,
  createKeyboardSession,
  recordKeyDown,
  recordKeyUp,
  finalizeKeyboardMetrics,
} from "@/lib/browser-tests/keyboard/keyboardAnalysis";
import {
  KEYBOARD_LAYOUT,
  NAV_CLUSTER,
  NUMPAD,
  getNumpadKeyCodes,
  getRequiredLaptopKeyCodes,
  getVisibleKeyCodes,
  metaKeyGlyph,
  type KeyDef,
} from "@/lib/browser-tests/keyboard/keyboardLayout";
import {
  createMicAccumulator,
  pushMicFrame,
  finalizeMicSession,
  resumeAudioContext,
} from "@/lib/browser-tests/microphone/micSession";
import { analyzeSpeakerSession } from "@/lib/browser-tests/speaker/speakerAnalysis";
import { playTone, type PlayingTone, type ToneChannel } from "@/lib/browser-tests/speaker/toneGenerator";
import {
  measureActualFrameRate,
  buildCameraMetrics,
} from "@/lib/browser-tests/camera/cameraAnalysis";
import { MiniStat, QuickPermissionGate } from "./shared";

export interface QuickVisualProps {
  id: HardwareTest;
  batInfo: BatteryInfo | null;
  onMetrics: (id: HardwareTest, m: unknown) => void;
}

export function QuickVisual({ id, batInfo, onMetrics }: QuickVisualProps) {
  if (id === "display") return <QuickDisplayVisual onMetrics={onMetrics} />;
  if (id === "keyboard") return <QuickKeyboardVisual onMetrics={onMetrics} />;
  if (id === "touchpad") return <QuickTouchpadVisual onMetrics={onMetrics} />;
  if (id === "camera") return <QuickCameraVisual onMetrics={onMetrics} />;
  if (id === "microphone") return <QuickMicVisual onMetrics={onMetrics} />;
  if (id === "speaker") return <QuickSpeakerVisual onMetrics={onMetrics} />;
  if (id === "network") return <QuickNetworkVisual onMetrics={onMetrics} />;
  if (id === "battery") return <QuickBatteryVisual batInfo={batInfo} onMetrics={onMetrics} />;
  return null;
}

function QuickBatteryVisual({
  batInfo,
  onMetrics,
}: {
  batInfo: BatteryInfo | null;
  onMetrics: QuickVisualProps["onMetrics"];
}) {
  const t = useTranslations("quickTest.visuals.battery");
  const observedAtRef = useRef<number | null>(null);

  const emitMetrics = useCallback(() => {
    if (!batInfo) return;
    const now = Date.now();
    observedAtRef.current ??= now;
    const metrics: BatteryTestMetrics = {
      levelFraction: batInfo.level,
      charging: batInfo.charging,
      chargingTimeSec: batInfo.chargingTime,
      dischargingTimeSec: batInfo.dischargingTime,
      apiSupported: batInfo.apiSupported,
      apiSource: batInfo.apiSupported ? "battery-status-api" : "not-available",
      observedDurationSec: Math.max(0, Math.round((now - observedAtRef.current) / 1000)),
      sampleCount: batInfo.apiSupported ? 1 : 0,
      drainRatePercentPerHour: null,
      levelDeltaPercent: 0,
      manualOsCheckConfirmed: false,
      statusObservedConfirmed: false,
    };
    onMetrics("battery", metrics);
  }, [batInfo, onMetrics]);

  useEffect(() => {
    emitMetrics();
  }, [emitMetrics]);

  if (!batInfo) {
    return (
      <div className="rounded-[12px] border border-zinc-200 bg-white p-6 text-body text-[#475569] shadow-sm dark:border-zinc-800 dark:bg-zinc-900 dark:text-zinc-400">
        {t("reading")}
      </div>
    );
  }

  const level = Math.round(batInfo.level * 100);
  return (
    <div
      className={cn(
        "rounded-[12px] border p-5 shadow-sm sm:p-6",
        batInfo.apiSupported
          ? "border-[#E2E8F0] bg-white dark:border-zinc-800 dark:bg-zinc-900"
          : "border-amber-200 bg-amber-50 dark:border-amber-900/50 dark:bg-amber-950/20"
      )}
    >
      {!batInfo.apiSupported ? (
        <div className="flex items-start gap-3">
          <Icon.Alert size={20} className="mt-0.5 shrink-0 text-amber-600 dark:text-amber-400" />
          <div>
            <div className="text-body font-semibold text-amber-800 dark:text-amber-200">
              {t("apiUnavailableTitle")}
            </div>
            <p className="mt-1 text-meta leading-relaxed text-amber-700 dark:text-amber-300/80">
              {t("apiUnavailableBody")}
            </p>
          </div>
        </div>
      ) : (
        <>
          <div className="flex flex-col gap-5 sm:flex-row sm:items-center sm:gap-6">
            <div className="relative h-16 w-full max-w-[11rem] shrink-0 rounded-md border-2 border-[#1E293B] dark:border-zinc-700">
              <div className="absolute right-[-6px] top-1/2 h-6 w-1.5 -translate-y-1/2 rounded-r bg-[#1E293B] dark:bg-zinc-700" />
              <div
                className={cn("absolute inset-1 rounded-sm", level > 30 ? "bg-[#16A34A]" : level > 15 ? "bg-amber-500" : "bg-[#DC2626]")}
                style={{ width: `${Math.max(level - 2, 2)}%` }}
              />
            </div>
            <div>
              <div className="tnum text-page font-bold text-foreground">{level}%</div>
              <div className="mt-0.5 text-meta text-[#475569] dark:text-zinc-400">
                {batInfo.charging ? t("charging") : t("onBattery")}
              </div>
            </div>
          </div>
          <div className="mt-5 grid grid-cols-3 gap-2">
            {[
              { label: t("level"), value: `${level}%` },
              { label: t("state"), value: batInfo.charging ? t("charge") : t("battery") },
              { label: "API", value: "OK" },
            ].map((item) => (
              <div key={item.label} className="rounded-lg border border-zinc-200 bg-zinc-50 px-3 py-2 dark:border-zinc-800 dark:bg-zinc-950">
                <div className="text-caption font-semibold uppercase tracking-widest text-[#475569] dark:text-zinc-400">{item.label}</div>
                <div className="tnum mt-0.5 truncate text-body font-bold text-[#0F172A] dark:text-zinc-100">{item.value}</div>
              </div>
            ))}
          </div>
        </>
      )}

    </div>
  );
}

const DISPLAY_PATTERN_DEFS = [
  { hex: "#EF4444", key: "red" },
  { hex: "#22C55E", key: "green" },
  { hex: "#2563EB", key: "blue" },
  { hex: "#FFFFFF", key: "white" },
  { hex: "#000000", key: "black" },
  { hex: "#808080", key: "gray50" },
] as const;

function QuickDisplayVisual({ onMetrics }: { onMetrics: QuickVisualProps["onMetrics"] }) {
  const t = useTranslations("quickTest.visuals.display");
  const [fullscreen, setFullscreen] = useState(false);
  const [idx, setIdx] = useState(0);
  const [inspectedPatternIds, setInspectedPatternIds] = useState<string[]>([]);
  const inspectedRef = useRef<Set<string>>(new Set());

  const patternIdFor = useCallback((index: number): string => {
    if (index === DISPLAY_PATTERN_DEFS.length) return "quick-gradient";
    const pattern = DISPLAY_PATTERN_DEFS[index];
    if (pattern.hex === "#FFFFFF") return "quick-white";
    if (pattern.hex === "#000000") return "quick-black";
    return `quick-${pattern.hex.replace("#", "").toLowerCase()}`;
  }, []);

  const emitDisplayMetrics = useCallback((nextIds: string[]) => {
    const totalPatterns = DISPLAY_PATTERN_DEFS.length + 1;
    const metrics: DisplayTestMetrics = {
      totalPatterns,
      passed: nextIds.length,
      failed: 0,
      skipped: Math.max(0, totalPatterns - nextIds.length),
      failedPatternIds: [],
      inspectedPatternIds: nextIds,
      inspectionMethod: "quick-fullscreen-patterns",
    };
    onMetrics("display", metrics);
  }, [onMetrics]);

  const markInspected = useCallback((index: number) => {
    const id = patternIdFor(index);
    if (inspectedRef.current.has(id)) return;
    const next = new Set(inspectedRef.current);
    next.add(id);
    inspectedRef.current = next;
    const nextIds = [...next];
    setInspectedPatternIds(nextIds);
    emitDisplayMetrics(nextIds);
  }, [emitDisplayMetrics, patternIdFor]);

  function openFullscreen(nextIdx = 0) {
    setIdx(nextIdx);
    setFullscreen(true);
    if (!document.fullscreenElement) {
      document.documentElement.requestFullscreen?.().catch(() => {
        // Keep the in-page overlay when the browser blocks native fullscreen.
      });
    }
  }

  function closeFullscreen() {
    setFullscreen(false);
    if (document.fullscreenElement) {
      document.exitFullscreen?.().catch(() => undefined);
    }
  }

  // Keep the overlay in sync when native fullscreen exits via Esc or browser UI.
  useEffect(() => {
    const onFullscreenChange = () => {
      if (!document.fullscreenElement) setFullscreen(false);
    };
    document.addEventListener("fullscreenchange", onFullscreenChange);
    return () => document.removeEventListener("fullscreenchange", onFullscreenChange);
  }, []);

  // Mark whichever pattern is on screen as inspected (after render, so the
  // parent never receives a setState call while this component is rendering).
  useEffect(() => {
    if (!fullscreen) return;
    markInspected(idx);
  }, [fullscreen, idx, markInspected]);

  // Keyboard navigation while inspecting the display.
  useEffect(() => {
    if (!fullscreen) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") closeFullscreen();
      if (e.key === "ArrowRight" || e.key === " ") {
        setIdx((v) => (v + 1) % (DISPLAY_PATTERN_DEFS.length + 1));
      }
      if (e.key === "ArrowLeft") {
        setIdx((v) => (v - 1 + DISPLAY_PATTERN_DEFS.length + 1) % (DISPLAY_PATTERN_DEFS.length + 1));
      }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [fullscreen]);

  const isGradient = idx === DISPLAY_PATTERN_DEFS.length;
  const current = isGradient ? null : DISPLAY_PATTERN_DEFS[idx];
  const overlayStyle: React.CSSProperties = isGradient
    ? { background: "linear-gradient(90deg,#000,#ef4444,#22c55e,#2563eb,#fff)" }
    : { backgroundColor: current!.hex };
  const labelOnDark = isGradient || ["#000000", "#2563EB", "#EF4444"].includes(current?.hex ?? "");

  return (
    <div className="rounded-[12px] border border-[#E2E8F0] dark:border-zinc-800 bg-white dark:bg-zinc-900 overflow-hidden shadow-sm">
      <div className="grid grid-cols-2 sm:grid-cols-3">
        {DISPLAY_PATTERN_DEFS.map((p, i) => (
          <button
            key={p.hex}
            type="button"
            onClick={() => openFullscreen(i)}
            className="relative h-20 sm:h-24 border-r border-b border-black/10 dark:border-white/10 cursor-pointer"
            style={{ backgroundColor: p.hex }}
            aria-label={t("openFullscreenPrefix") + t(`patterns.${p.key}`)}
          >
            <span
              className={cn(
                "absolute left-3 top-3 rounded-full px-2 py-1 text-caption font-semibold shadow-sm",
                ["#000000", "#2563EB", "#EF4444"].includes(p.hex) ? "bg-black/70 text-white" : "bg-white/85 text-[#0F172A]"
              )}
            >
              {t(`patterns.${p.key}`)}
            </span>
          </button>
        ))}
      </div>
      <div className="p-4 bg-zinc-50 dark:bg-zinc-950 border-t border-zinc-200 dark:border-zinc-800">
        <button
          type="button"
          onClick={() => openFullscreen(0)}
          className="inline-flex items-center gap-2 rounded-lg bg-[#0F172A] dark:bg-zinc-100 text-white dark:text-zinc-900 px-3.5 py-2 text-meta font-semibold cursor-pointer hover:opacity-90 transition-opacity"
        >
          <Icon.Display size={15} />
          {t("openFullscreenCta")}
        </button>
        <p className="mt-3 text-meta text-[#475569] dark:text-zinc-400">
          {t("hint")}
        </p>
        <div className="mt-3 rounded-lg border border-zinc-200 bg-white px-3 py-2 text-meta text-[#475569] dark:border-zinc-800 dark:bg-zinc-900 dark:text-zinc-400">
          {t("progress", { opened: inspectedPatternIds.length, total: DISPLAY_PATTERN_DEFS.length + 1 })}
        </div>
      </div>

      {fullscreen
        ? createPortal(
            <div
              className="fixed inset-0 z-[120] flex items-center justify-center cursor-pointer"
              style={overlayStyle}
              onClick={() => {
                setIdx((v) => (v + 1) % (DISPLAY_PATTERN_DEFS.length + 1));
              }}
            >
              <button
                type="button"
                onClick={(e) => { e.stopPropagation(); closeFullscreen(); }}
                className={cn(
                  "absolute top-5 right-5 inline-flex items-center gap-1.5 rounded-full px-3 h-9 text-meta font-semibold cursor-pointer",
                  labelOnDark ? "bg-white/85 text-[#0F172A]" : "bg-black/70 text-white"
                )}
              >
                <Icon.X size={16} /> {t("close")}
              </button>
              <div className={cn("absolute bottom-6 left-1/2 -translate-x-1/2 text-center text-meta font-medium px-3 py-1.5 rounded-full", labelOnDark ? "bg-white/85 text-[#0F172A]" : "bg-black/70 text-white")}>
                {isGradient ? t("gradient") : t(`patterns.${current!.key}`)}
                {" · "}
                {t("tapToChange")}
              </div>
            </div>,
            document.body
          )
        : null}
    </div>
  );
}

function QuickKeyboardVisual({ onMetrics }: { onMetrics: QuickVisualProps["onMetrics"] }) {
  const t = useTranslations("quickTest.visuals.keyboard");
  const [pressCounts, setPressCounts] = useState<Map<string, number>>(new Map());
  const [activeCodes, setActiveCodes] = useState<Set<string>>(new Set());
  const [includeNumpad, setIncludeNumpad] = useState<boolean>(KEYBOARD_THRESHOLDS.defaultIncludeNumpad);
  const [keyUnit, setKeyUnit] = useState(34);
  const keyboardWrapRef = useRef<HTMLDivElement>(null);
  const sessionRef = useRef(createKeyboardSession());
  const holdTimersRef = useRef<Map<string, number>>(new Map());
  const longHeldCodesRef = useRef<Set<string>>(new Set());
  const numpadCodes = useMemo(() => getNumpadKeyCodes(), []);
  const visibleCodes = useMemo(
    () => includeNumpad
      ? getVisibleKeyCodes()
      : getVisibleKeyCodes().filter((code) => !numpadCodes.includes(code)),
    [includeNumpad, numpadCodes]
  );
  const requiredCodes = useMemo(() => getRequiredLaptopKeyCodes(visibleCodes), [visibleCodes]);
  const requiredCodeSet = useMemo(() => new Set(requiredCodes), [requiredCodes]);
  const requiredHitCount = requiredCodes.filter((code) => (pressCounts.get(code) ?? 0) > 0).length;
  const optionalHitCount = visibleCodes.filter((code) => !requiredCodeSet.has(code) && (pressCounts.get(code) ?? 0) > 0).length;
  const keyHeight = Math.round(keyUnit * 1.12);

  useEffect(() => {
    const holdTimers = holdTimersRef.current;
    const disruptiveCodes = new Set([
      "Enter", "Space", "Backspace",
      "ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight",
      "PageUp", "PageDown", "Home", "End",
    ]);

    function preventPageAction(e: KeyboardEvent) {
      if (
        disruptiveCodes.has(e.code) ||
        e.code.startsWith("F") ||
        e.metaKey ||
        e.ctrlKey ||
        e.altKey
      ) {
        e.preventDefault();
      }
    }

    function report() {
      const heldCodes = Array.from(longHeldCodesRef.current);
      const base = finalizeKeyboardMetrics(sessionRef.current, requiredCodes, heldCodes);
      const testedCodes = new Set([...sessionRef.current.downTimes.keys(), ...heldCodes]);
      onMetrics("keyboard", {
        ...base,
        rawKeysTested: visibleCodes.filter((code) => testedCodes.has(code)).length,
        rawKeysTotal: visibleCodes.length,
      });
    }

    function onKeyDown(e: KeyboardEvent) {
      preventPageAction(e);
      if (e.repeat) return;

      recordKeyDown(sessionRef.current, e.code);
      const code = e.code;
      if (!holdTimers.has(code)) {
        const timer = window.setTimeout(() => {
          longHeldCodesRef.current.add(code);
          report();
        }, 1500);
        holdTimers.set(code, timer);
      }
      setActiveCodes((prev) => new Set([...prev, e.code]));
      setPressCounts((prev) => {
        const next = new Map(prev);
        next.set(e.code, (next.get(e.code) ?? 0) + 1);
        return next;
      });
      report();
    }

    function onKeyUp(e: KeyboardEvent) {
      preventPageAction(e);
      const code = e.code;
      recordKeyUp(sessionRef.current, code);
      const timer = holdTimers.get(code);
      if (timer) {
        clearTimeout(timer);
        holdTimers.delete(code);
      }
      setActiveCodes((prev) => {
        const next = new Set(prev);
        next.delete(e.code);
        return next;
      });
      report();
    }

    // The OS can swallow keyup entirely (Win key, Alt/Cmd-Tab). On blur or tab
    // hide, release everything so stuck keys don't poison the ghosting metric.
    const releaseAll = () => {
      clearPressedKeys(sessionRef.current);
      setActiveCodes(new Set());
      holdTimers.forEach((timer) => clearTimeout(timer));
      holdTimers.clear();
    };
    window.addEventListener("keydown", onKeyDown, true);
    window.addEventListener("keyup", onKeyUp, true);
    window.addEventListener("blur", releaseAll);
    document.addEventListener("visibilitychange", releaseAll);
    return () => {
      window.removeEventListener("keydown", onKeyDown, true);
      window.removeEventListener("keyup", onKeyUp, true);
      window.removeEventListener("blur", releaseAll);
      document.removeEventListener("visibilitychange", releaseAll);
      holdTimers.forEach((timer) => clearTimeout(timer));
      holdTimers.clear();
    };
  }, [onMetrics, requiredCodes, visibleCodes]);

  useEffect(() => {
    const node = keyboardWrapRef.current;
    if (!node) return;

    const updateSize = () => {
      const width = node.clientWidth;
      // Unit budget: main block (15u), navigation (3u), optional numpad (4u),
      // plus inter-block gaps and inner row gaps. Keep a readable lower bound;
      // overflow remains available only on very narrow screens.
      const layoutUnits = includeNumpad ? 24 : 19.5;
      const next = Math.max(24, Math.min(54, Math.floor((width - 56) / layoutUnits)));
      setKeyUnit(next);
    };

    updateSize();
    const observer = new ResizeObserver(updateSize);
    observer.observe(node);
    return () => observer.disconnect();
  }, [includeNumpad]);

  function getKeyColor(code: string) {
    if (!includeNumpad && numpadCodes.includes(code)) {
      return "bg-zinc-100 dark:bg-zinc-950 border-zinc-200 dark:border-zinc-800 text-[#64748B] dark:text-zinc-500 opacity-50";
    }
    if (activeCodes.has(code)) return "bg-brand-600 border-brand-600 text-[#052E16]";
    if ((pressCounts.get(code) ?? 0) > 0) return "bg-[#16A34A] border-[#16A34A] text-white";
    if (!requiredCodeSet.has(code)) {
      return "border-dashed bg-zinc-50 dark:bg-zinc-950 border-zinc-200 dark:border-zinc-800 text-[#64748B] dark:text-zinc-500";
    }
    return "bg-white dark:bg-zinc-900 border-zinc-200 dark:border-zinc-800 text-[#0F172A] dark:text-zinc-200";
  }

  return (
    <div className="rounded-[12px] border border-zinc-200 dark:border-zinc-800 bg-white dark:bg-zinc-900 p-4 sm:p-5 shadow-sm">
      <div className="mb-3 flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <div className="text-caption uppercase tracking-widest text-[#475569] dark:text-zinc-400 font-semibold">
            {t("layoutTitle")}
          </div>
          <div className="mt-1 text-meta text-[#475569] dark:text-zinc-400">
            {t("layoutHint")}
          </div>
        </div>
        <button
          type="button"
          onClick={() => setIncludeNumpad((value) => !value)}
          className={cn(
            "inline-flex min-h-11 shrink-0 items-center justify-center rounded-lg border px-4 text-meta font-semibold transition-colors",
            includeNumpad
              ? "border-brand-600/40 bg-brand-50 text-brand-700 dark:border-brand-600/35 dark:bg-brand-600/12 dark:text-brand-600"
              : "border-zinc-200 bg-white text-[#64748B] dark:border-zinc-800 dark:bg-zinc-900 dark:text-zinc-400"
          )}
        >
          {includeNumpad ? t("numpadIncluded") : t("numpadExcluded")}
        </button>
      </div>

      <div ref={keyboardWrapRef} className="overflow-x-auto">
        <div className="flex w-max min-w-full justify-center gap-4 select-none">
          <div className="min-w-max space-y-2">
            <div className="h-5" aria-hidden="true" />
            <div className="space-y-1.5">
              <QuickKeyboardBlock rows={KEYBOARD_LAYOUT} getKeyColor={getKeyColor} pressCounts={pressCounts} keyWidth={keyUnit} keyHeight={keyHeight} />
            </div>
          </div>
          <div className="min-w-max space-y-2">
            <div className="flex h-5 items-center text-caption font-semibold uppercase tracking-widest text-[#94A3B8] dark:text-zinc-600">
              {t("navigation")}
            </div>
            <div className="space-y-1.5">
              <QuickKeyboardBlock rows={NAV_CLUSTER} getKeyColor={getKeyColor} pressCounts={pressCounts} keyWidth={keyUnit} keyHeight={keyHeight} />
            </div>
          </div>
          {includeNumpad && (
            <div className="min-w-max space-y-2">
              <div className="flex h-5 items-center text-caption font-semibold uppercase tracking-widest text-[#94A3B8] dark:text-zinc-600">
                {t("numpad")}
              </div>
              <div className="space-y-1.5">
                <QuickKeyboardBlock rows={NUMPAD} getKeyColor={getKeyColor} pressCounts={pressCounts} keyWidth={keyUnit} keyHeight={keyHeight} />
              </div>
            </div>
          )}
        </div>
      </div>
      <div className="mt-4 rounded-[10px] border border-brand-100 bg-brand-50/70 p-4 text-body leading-relaxed text-brand-800 dark:border-brand-600/25 dark:bg-brand-600/10 dark:text-brand-500">
        {t("instruction")}
      </div>
      <div className="mt-3 grid gap-2 sm:grid-cols-2">
        <MiniStat label={t("coreProgress")} value={`${requiredHitCount}/${requiredCodes.length}`} ok={requiredHitCount / Math.max(1, requiredCodes.length) >= KEYBOARD_THRESHOLDS.quickMinCoveragePercent / 100} />
        <MiniStat label={t("optionalDetected")} value={`${optionalHitCount}`} ok={optionalHitCount > 0} />
      </div>
    </div>
  );
}

function QuickKeyboardBlock({
  rows,
  getKeyColor,
  pressCounts,
  keyWidth,
  keyHeight,
}: {
  rows: KeyDef[][];
  getKeyColor: (code: string) => string;
  pressCounts: Map<string, number>;
  keyWidth: number;
  keyHeight: number;
}) {
  return (
    <>
      {rows.map((row, rowIndex) => (
        <div key={rowIndex} className="flex justify-center gap-1">
          {row.map((key) => {
            const width = key.width || 1;
            const label = key.label === "META_KEY" ? metaKeyGlyph() : key.label;
            const labelFontSize = keyWidth >= 44 ? 13 : keyWidth >= 34 ? 12 : 10;
            const countFontSize = Math.max(9, Math.min(11, Math.round(keyWidth * 0.28)));
            const keyStyle = {
              width: `${width * keyWidth}px`,
              minWidth: `${Math.max(18, keyWidth - 8)}px`,
              height: `${keyHeight}px`,
              fontSize: `${labelFontSize}px`,
            };
            if (key.invisible) {
              return (
                <div
                  key={key.code}
                  aria-hidden="true"
                  style={keyStyle}
                />
              );
            }
            return (
              <div
                key={key.code}
                className={cn(
                  "relative flex select-none items-center justify-center overflow-hidden rounded-md border font-semibold transition-colors",
                  getKeyColor(key.code)
                )}
                style={keyStyle}
                title={key.code}
              >
                {label}
                {(pressCounts.get(key.code) ?? 0) > 1 && (
                  <span
                    className="absolute right-0.5 top-0.5 rounded-sm bg-black/15 px-0.5 font-bold leading-none"
                    style={{ fontSize: `${countFontSize}px` }}
                  >
                    ×{pressCounts.get(key.code)}
                  </span>
                )}
              </div>
            );
          })}
        </div>
      ))}
    </>
  );
}

function QuickTouchpadVisual({ onMetrics }: { onMetrics: QuickVisualProps["onMetrics"] }) {
  const t = useTranslations("quickTest.visuals.touchpad");
  const [pos, setPos] = useState<{ x: number; y: number } | null>(null);
  const [clicks, setClicks] = useState(0);
  const [rightClicks, setRightClicks] = useState(0);
  const [corners, setCorners] = useState({ tl: false, tr: false, bl: false, br: false });
  const [scrollDisplay, setScrollDisplay] = useState(0);
  const trailRef = useRef(0);
  const lastPtRef = useRef<{ x: number; y: number } | null>(null);
  const scrollRef = useRef(0);
  const clicksRef = useRef(0);
  const rightClicksRef = useRef(0);
  const cornersRef = useRef({ tl: false, tr: false, bl: false, br: false });
  const pointerTypesRef = useRef<Set<string>>(new Set());
  const pointerCountsRef = useRef({ touch: 0, mouse: 0, pen: 0 });

  function countPointer(type: string) {
    const t = type === "touch" || type === "pen" ? (type as "touch" | "pen") : "mouse";
    pointerCountsRef.current[t] += 1;
  }
  const cornersHit = Object.values(corners).filter(Boolean).length;

  function emit() {
    const types = [...pointerTypesRef.current];
    const cHit = Object.values(cornersRef.current).filter(Boolean).length;
    const pc = pointerCountsRef.current;
    const metrics: TouchpadTestMetrics = {
      pointerTypes: types,
      likelyTouchpad: types.includes("touch"),
      leftClicks: clicksRef.current,
      rightClicks: rightClicksRef.current,
      scrollPixels: Math.round(scrollRef.current),
      trailDistancePx: Math.round(trailRef.current),
      cornersHit: cHit,
      touchEvents: pc.touch,
      mouseEvents: pc.mouse,
      penEvents: pc.pen,
    };
    onMetrics("touchpad", metrics);
  }

  return (
    <div className="rounded-lg border border-zinc-200 dark:border-zinc-800 bg-white dark:bg-zinc-900 p-3 shadow-sm">
      <div
        className="input-test-area relative mx-auto aspect-[5/2] min-h-[120px] max-h-[168px] rounded-lg bg-[radial-gradient(circle_at_center,#EFF6FF,#F8FAFC)] dark:bg-[radial-gradient(circle_at_center,#172554,#09090b)] border border-dashed border-zinc-300 dark:border-zinc-700 overflow-hidden cursor-crosshair"
        onPointerDown={(e) => {
          pointerTypesRef.current.add(e.pointerType || "mouse");
          countPointer(e.pointerType || "mouse");
          if (e.button === 2 || (e.buttons & 2) === 2 || (e.button === 0 && e.ctrlKey)) {
            rightClicksRef.current += 1;
            setRightClicks(rightClicksRef.current);
          } else if (e.button === 0) {
            clicksRef.current += 1;
            setClicks(clicksRef.current);
          }
          lastPtRef.current = null;
          emit();
        }}
        onPointerMove={(e) => {
          pointerTypesRef.current.add(e.pointerType || "mouse");
          const rect = e.currentTarget.getBoundingClientRect();
          const x = e.clientX - rect.left;
          const y = e.clientY - rect.top;
          if (lastPtRef.current) {
            trailRef.current += Math.hypot(x - lastPtRef.current.x, y - lastPtRef.current.y);
          }
          lastPtRef.current = { x, y };
          setPos({ x, y });
          const nextCorners = {
            tl: cornersRef.current.tl || (x < rect.width * 0.18 && y < rect.height * 0.18),
            tr: cornersRef.current.tr || (x > rect.width * 0.82 && y < rect.height * 0.18),
            bl: cornersRef.current.bl || (x < rect.width * 0.18 && y > rect.height * 0.82),
            br: cornersRef.current.br || (x > rect.width * 0.82 && y > rect.height * 0.82),
          };
          cornersRef.current = nextCorners;
          setCorners(nextCorners);
          emit();
        }}
        onPointerLeave={() => { setPos(null); lastPtRef.current = null; }}
        onWheel={(e) => { scrollRef.current += Math.abs(e.deltaY); setScrollDisplay(Math.round(scrollRef.current)); emit(); }}
        onContextMenu={(e) => e.preventDefault()}
      >
        <div className="absolute inset-3 rounded-md border border-white/70 dark:border-white/10" />
        {(["tl", "tr", "bl", "br"] as const).map((corner) => {
          const position = {
            tl: "left-2 top-2",
            tr: "right-2 top-2",
            bl: "left-2 bottom-2",
            br: "right-2 bottom-2",
          }[corner];
          return (
            <span
              key={corner}
              className={cn(
                "absolute h-4 w-4 rounded-full border-2 transition-colors",
                position,
                corners[corner] ? "bg-[#16A34A] border-[#16A34A]" : "bg-white/70 dark:bg-zinc-950/50 border-[#94A3B8] dark:border-zinc-600"
              )}
            />
          );
        })}
        {pos ? (
          <div
            className="absolute h-5 w-5 rounded-full border-2 border-brand-600 bg-brand-600/20 -translate-x-1/2 -translate-y-1/2"
            style={{ left: pos.x, top: pos.y }}
          />
        ) : (
          <div className="absolute inset-0 flex flex-col items-center justify-center text-center text-[#475569] dark:text-zinc-300">
            <Icon.Touchpad size={22} className="text-brand-600" />
            <div className="mt-1 text-meta font-medium">
              {t("hint")}
            </div>
          </div>
        )}
      </div>
      <div className="mt-2 grid grid-cols-4 gap-1.5">
        <MiniStat label={t("corners")} value={`${cornersHit}/4`} ok={cornersHit === 4} />
        <MiniStat label={t("leftClick")} value={`${clicks}`} ok={clicks > 0} />
        <MiniStat label={t("rightClick")} value={`${rightClicks}`} ok={rightClicks > 0} />
        <MiniStat label={t("scroll")} value={scrollDisplay > 0 ? "OK" : "—"} ok={scrollDisplay > 0} />
      </div>
    </div>
  );
}

function QuickSpeakerVisual({ onMetrics }: { onMetrics: QuickVisualProps["onMetrics"] }) {
  const t = useTranslations("quickTest.visuals.speaker");
  const [playing, setPlaying] = useState<"L" | "C" | "R" | null>(null);
  const [completedChannels, setCompletedChannels] = useState(0);
  const [sequenceComplete, setSequenceComplete] = useState(false);
  const runIdRef = useRef(0);
  const toneRef = useRef<PlayingTone | null>(null);
  const audioCtxRef = useRef<AudioContext | null>(null);

  const channelPlan: Array<{ key: "L" | "C" | "R"; channel: ToneChannel; label: string }> = [
    { key: "L", channel: "left", label: t("leftChannel") },
    { key: "C", channel: "both", label: t("centerChannel") },
    { key: "R", channel: "right", label: t("rightChannel") },
  ];

  useEffect(() => {
    return () => {
      runIdRef.current += 1;
      toneRef.current?.stop();
      toneRef.current = null;
      if (audioCtxRef.current) void audioCtxRef.current.close();
      audioCtxRef.current = null;
    };
  }, []);

  async function runSequence() {
    const AudioCtx = window.AudioContext || (window as Window & { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
    if (!AudioCtx) return;

    const runId = ++runIdRef.current;
    toneRef.current?.stop();
    if (audioCtxRef.current) void audioCtxRef.current.close();
    const ctx = new AudioCtx();
    audioCtxRef.current = ctx;
    await resumeAudioContext(ctx);
    setSequenceComplete(false);
    setCompletedChannels(0);

    for (let channelIndex = 0; channelIndex < channelPlan.length; channelIndex += 1) {
      const item = channelPlan[channelIndex];
      if (runIdRef.current !== runId) return;
      setPlaying(item.key);

      for (const frequency of [440, 880]) {
        const tone = playTone(ctx, {
          frequency,
          channel: item.channel,
          duration: 700,
          volume: 0.22,
        });
        toneRef.current = tone;
        await new Promise((resolve) => window.setTimeout(resolve, 760));
        tone.stop();
        if (runIdRef.current !== runId) return;
        await new Promise((resolve) => window.setTimeout(resolve, 100));
      }
      setCompletedChannels(channelIndex + 1);
    }

    setPlaying(null);
    setSequenceComplete(true);
    toneRef.current = null;
    const metrics: SpeakerTestMetrics = analyzeSpeakerSession({
      channelsHeard: ["left", "both", "right"],
      frequenciesHeard: [440, 880],
      frequenciesTotal: 2,
      channelMappingConfirmed: true,
      cleanSoundConfirmed: true,
      distortionReported: false,
    });
    onMetrics("speaker", metrics);
  }

  return (
    <div className="rounded-[12px] border border-zinc-200 dark:border-zinc-800 bg-white dark:bg-zinc-900 p-4 sm:p-6 shadow-sm">
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
        {channelPlan.map((item, index) => {
          const active = playing === item.key;
          const completed = completedChannels > index;
          return (
            <div
              key={item.key}
              className={cn(
                "flex min-h-44 flex-col items-center justify-center rounded-[12px] border p-5 text-center transition-all",
                active
                  ? "border-brand-600 bg-brand-50 dark:bg-brand-600/12 ring-1 ring-brand-600"
                  : completed
                  ? "border-[#16A34A]/40 bg-[#F0FDF4] dark:bg-emerald-950/15"
                  : "border-zinc-200 bg-zinc-50 dark:border-zinc-800 dark:bg-zinc-950"
              )}
            >
              <div className="text-body font-semibold text-[#334155] dark:text-zinc-300">
                {item.label}
              </div>
              <div className={cn("mt-3 flex h-20 w-20 items-center justify-center rounded-full border shadow-sm", active ? "animate-pulse border-brand-600 bg-brand-600 text-white" : completed ? "border-[#16A34A]/40 bg-white text-[#16A34A] dark:bg-zinc-900" : "border-zinc-200 bg-white text-brand-600 dark:border-zinc-800 dark:bg-zinc-900")}>
                {completed ? <Icon.Check size={32} /> : <Icon.Speaker size={32} />}
              </div>
              <div className="mt-3 text-meta font-medium text-[#475569] dark:text-zinc-400">
                {active ? t("playing") : completed ? t("tested") : t("waiting")}
              </div>
            </div>
          );
        })}
      </div>
      <button
        type="button"
        onClick={() => void runSequence()}
        disabled={playing !== null}
        className="mt-4 inline-flex min-h-12 w-full items-center justify-center gap-2 rounded-lg bg-brand-600 px-5 text-body font-semibold text-white transition-colors hover:bg-brand-700 disabled:cursor-wait disabled:opacity-70"
      >
        {playing ? <Icon.Refresh size={20} className="animate-spin" /> : sequenceComplete ? <Icon.Refresh size={20} /> : <Icon.Play size={20} />}
        {playing ? t("sequencePlaying") : sequenceComplete ? t("replaySequence") : t("startSequence")}
      </button>
    </div>
  );
}

function QuickNetworkVisual({ onMetrics }: { onMetrics: QuickVisualProps["onMetrics"] }) {
  const t = useTranslations("quickTest.visuals.network");
  const [metrics, setMetrics] = useState<NetworkTestMetrics | null>(null);
  const [measuring, setMeasuring] = useState(true);

  useEffect(() => {
    let cancelled = false;
    measureNetwork().then(({ metrics: m }) => {
      if (cancelled) return;
      setMetrics(m);
      setMeasuring(false);
      onMetrics("network", m);
    });
    return () => { cancelled = true; };
    // onMetrics is stable (useCallback in parent)
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const online = metrics?.online ?? (typeof navigator !== "undefined" ? navigator.onLine : true);
  const quality = metrics?.quality ?? "unknown";
  const scoreLabel = quality === "good"
    ? t("qualityGood")
    : quality === "fair"
      ? t("qualityFair")
      : quality === "poor"
        ? t("qualityPoor")
        : t("qualityPending");

  return (
    <div className="rounded-[12px] border border-[#E2E8F0] dark:border-zinc-800 bg-white dark:bg-zinc-900 p-5 sm:p-6 shadow-sm">
      <div className="flex flex-col sm:flex-row sm:items-center gap-5">
        <div className={cn("relative w-24 h-24 rounded-full flex items-center justify-center shrink-0 overflow-hidden", online ? "bg-[#F0FDF4] dark:bg-emerald-950/30 text-[#15803D] dark:text-[#34D399]" : "bg-[#FEF2F2] dark:bg-rose-950/30 text-[#DC2626]")}>
          <span className={cn("absolute inset-2 rounded-full border", online ? "border-[#22C55E]/40" : "border-[#EF4444]/40")} />
          <span className={cn("absolute inset-5 rounded-full border", online ? "border-[#22C55E]/20" : "border-[#EF4444]/20")} />
          <span className="relative z-10 flex h-14 w-14 items-center justify-center rounded-full bg-white/80 dark:bg-zinc-950/50 shadow-sm">
            {measuring ? <Icon.Refresh size={30} className="animate-spin" /> : <Icon.Wifi size={34} />}
          </span>
        </div>
        <div className="min-w-0 flex-1">
          <div className="text-body font-semibold text-[#0F172A] dark:text-zinc-100">
            {measuring
              ? t("measuring")
              : online
              ? t("connected")
              : t("offline")}
          </div>
          <div className="mt-2 inline-flex items-center rounded-full border border-brand-600/25 bg-brand-600/10 px-2.5 py-1 text-meta font-semibold text-brand-700 dark:text-brand-500">
            {t("quality", { score: scoreLabel })}
          </div>
        </div>
      </div>
      <div className="mt-5 grid grid-cols-3 gap-2">
        <MiniStat label={t("httpLatency")} value={metrics?.httpLatencyMs != null ? `${metrics.httpLatencyMs}ms` : "—"} ok={metrics?.httpLatencyMs != null && metrics.httpLatencyMs < NETWORK_THRESHOLDS.ui.okLatencyMs} />
        <MiniStat label={t("variation")} value={metrics?.pingJitterMs != null ? `${metrics.pingJitterMs}ms` : "—"} ok={metrics?.pingJitterMs != null && metrics.pingJitterMs < NETWORK_THRESHOLDS.ui.okJitterMs} />
        <MiniStat label="Mbps" value={metrics?.downloadMbps != null ? `${metrics.downloadMbps}` : "—"} ok={metrics?.downloadMbps != null && metrics.downloadMbps >= NETWORK_THRESHOLDS.ui.okDownloadMbps} />
      </div>
    </div>
  );
}


function QuickMicVisual({ onMetrics }: { onMetrics: QuickVisualProps["onMetrics"] }) {
  const t = useTranslations("quickTest.visuals.microphone");
  const [enabled, setEnabled] = useState(false);
  const [bars, setBars] = useState<number[]>(Array(15).fill(12));
  const [error, setError] = useState(false);
  const [peakDb, setPeakDb] = useState<number | null>(null);

  useEffect(() => {
    if (!enabled) return;
    let cancelled = false;
    let raf = 0;
    let stream: MediaStream | null = null;
    let ctx: AudioContext | null = null;
    const acc = createMicAccumulator();
    // Baseline window must start when audio actually flows, not when the
    // permission prompt opens — otherwise the noise floor is measured in
    // silence while the user waits for getUserMedia to resolve.
    let startedAt = performance.now();
    let frames = 0;

    navigator.mediaDevices
      .getUserMedia({ audio: true })
      .then(async (s) => {
        if (cancelled) {
          s.getTracks().forEach((t) => t.stop());
          return;
        }
        stream = s;
        startedAt = performance.now();
        const AudioCtx = window.AudioContext || (window as Window & { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
        if (!AudioCtx) return;
        ctx = new AudioCtx();
        await resumeAudioContext(ctx);
        if (cancelled) return;
        const trackSettings = s.getAudioTracks()[0]?.getSettings?.() ?? {};
        const channels = (trackSettings as MediaTrackSettings).channelCount ?? 1;
        const sampleRate = ctx.sampleRate;
        const analyser = ctx.createAnalyser();
        analyser.fftSize = 256;
        const source = ctx.createMediaStreamSource(s);
        source.connect(analyser);
        const freq = new Uint8Array(analyser.frequencyBinCount);
        const time = new Uint8Array(analyser.fftSize);
        let peak = -Infinity;

        const tick = () => {
          if (cancelled) return;
          const elapsed = (performance.now() - startedAt) / 1000;
          const calibrating = elapsed < 2;
          analyser.getByteFrequencyData(freq);
          const newBars = Array.from(freq.slice(0, 15)).map((v) => Math.max(8, Math.round((v / 255) * 100)));
          setBars(newBars);
          analyser.getByteTimeDomainData(time);
          let sum = 0;
          let maxA = 0;
          for (let i = 0; i < time.length; i++) {
            const sample = (time[i] - 128) / 128;
            sum += sample * sample;
            maxA = Math.max(maxA, Math.abs(sample));
          }
          const rms = Math.sqrt(sum / time.length);
          const rmsDb = rms > 0 ? 20 * Math.log10(rms) : -Infinity;
          const pDb = maxA > 0 ? 20 * Math.log10(maxA) : -Infinity;
          pushMicFrame(acc, rmsDb, pDb, calibrating);
          if (isFinite(rmsDb) && rmsDb > peak) peak = rmsDb;
          if (isFinite(pDb) && pDb > peak) peak = pDb;
          setPeakDb(Math.round(peak * 10) / 10);

          frames++;
          const justHeard = acc.speechVoiceFrames === 8 || acc.speechVoiceFrames === 15;
          if (frames % 10 === 0 || justHeard) onMetrics("microphone", finalizeMicSession(acc, sampleRate, channels));
          raf = requestAnimationFrame(tick);
        };
        raf = requestAnimationFrame(tick);
      })
      .catch(() => {
        if (!cancelled) setError(true);
      });

    return () => {
      cancelled = true;
      cancelAnimationFrame(raf);
      stream?.getTracks().forEach((t) => t.stop());
      void ctx?.close();
    };
  }, [enabled, onMetrics]);

  if (!enabled) {
    return (
      <QuickPermissionGate
        icon={<Icon.Mic size={24} />}
        title={t("gateTitle")}
        body={t("gateBody")}
        action={t("gateAction")}
        onEnable={() => setEnabled(true)}
      />
    );
  }

  return (
    <div className="rounded-[12px] border border-zinc-200 dark:border-zinc-800 bg-white dark:bg-zinc-900 p-6 shadow-sm">
      <div className="flex items-end justify-center gap-1 h-32">
        {bars.map((h, i) => (
          <div key={i} className="w-2.5 rounded-sm bg-brand-600/80 transition-all duration-75" style={{ height: `${h}%` }} />
        ))}
      </div>
      <div className="mt-4 text-center text-meta text-[#475569] dark:text-zinc-400 tnum">
        {error
          ? t("denied")
          : peakDb != null && isFinite(peakDb)
          ? `Peak ${peakDb} dBFS`
          : t("speakHint")}
      </div>
    </div>
  );
}

function QuickCameraVisual({ onMetrics }: { onMetrics: QuickVisualProps["onMetrics"] }) {
  const t = useTranslations("quickTest.visuals.camera");
  const [enabled, setEnabled] = useState(false);
  const videoRef = useRef<HTMLVideoElement>(null);
  const streamRef = useRef<MediaStream | null>(null);
  const [error, setError] = useState(false);
  const [isLive, setIsLive] = useState(false);

  useEffect(() => {
    if (!enabled) return;
    let cancelled = false;
    navigator.mediaDevices
      .getUserMedia({ video: { width: { ideal: 1280 }, height: { ideal: 720 } } })
      .then((s) => {
        if (cancelled) { s.getTracks().forEach((t) => t.stop()); return; }
        streamRef.current = s;
        if (videoRef.current) {
          videoRef.current.srcObject = s;
          videoRef.current.onloadeddata = async () => {
            if (cancelled) return;
            setIsLive(true);
            const track = s.getVideoTracks()[0];
            const settings = track?.getSettings?.() ?? {};
            const base = {
              width: settings.width ?? videoRef.current?.videoWidth ?? 0,
              height: settings.height ?? videoRef.current?.videoHeight ?? 0,
              frameRate: Math.round(settings.frameRate ?? 0),
              deviceLabel: track?.label ?? "",
              facingMode: (settings as MediaTrackSettings).facingMode ?? "user",
            };
            if (videoRef.current) {
              const measured = await measureActualFrameRate(videoRef.current);
              if (!cancelled) onMetrics("camera", buildCameraMetrics(base, measured));
            }
          };
        }
      })
      .catch(() => { if (!cancelled) setError(true); });

    return () => {
      cancelled = true;
      setIsLive(false);
      streamRef.current?.getTracks().forEach((t) => t.stop());
      streamRef.current = null;
    };
  }, [enabled, onMetrics]);

  if (!enabled) {
    return (
      <QuickPermissionGate
        icon={<Icon.Camera size={24} />}
        title={t("gateTitle")}
        body={t("gateBody")}
        action={t("gateAction")}
        onEnable={() => setEnabled(true)}
      />
    );
  }

  return (
    <div className="rounded-[12px] border border-zinc-200 dark:border-zinc-800 bg-white dark:bg-zinc-900 overflow-hidden shadow-sm">
      <div className="aspect-[16/9] bg-gradient-to-br from-zinc-50 to-zinc-100 dark:from-zinc-950 dark:to-zinc-900 relative flex items-center justify-center">
        {!error ? (
          <video ref={videoRef} autoPlay playsInline muted className="w-full h-full object-cover" />
        ) : (
          <div className="w-32 h-32 rounded-full bg-[#CBD5E1]/40 dark:bg-zinc-800 text-[#64748B] dark:text-zinc-400 border border-zinc-200 dark:border-zinc-800 flex items-center justify-center shadow-inner">
            <Icon.Camera size={42} />
          </div>
        )}
        <div
          className={cn(
            "absolute top-3 left-3 inline-flex items-center gap-2 text-caption font-semibold text-white rounded-full px-2.5 h-7 shadow-sm",
            isLive ? "bg-[#DC2626]" : "bg-[#475569]"
          )}
        >
          {isLive && <span className="w-1.5 h-1.5 rounded-full bg-white animate-pulse" />}
          {isLive
            ? "LIVE"
            : t("waiting")}
        </div>
        {error && (
          <div className="absolute bottom-3 left-3 right-3 text-caption text-amber-200 bg-black/70 rounded-md px-3 py-2">
            {t("denied")}
          </div>
        )}
      </div>
    </div>
  );
}
