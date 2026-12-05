"use client";

import React, { useState, useEffect, useRef } from "react";
import { useLocale } from "next-intl";
import { useRouter } from "@/i18n/navigation";
import { Icon } from "@/components/shared/icons";
import { Button, Card, Badge, PageHeader, cn } from "@/components/shared/ui-primitives";
import { HomeBreadcrumb } from "@/components/shared/HomeBreadcrumb";
import { useTestStore } from "@/lib/store/testStore";
import {
  clearPressedKeys,
  createKeyboardSession,
  finalizeKeyboardMetrics,
  recordKeyDown,
  recordKeyUp,
  type KeyboardSession,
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
  type KeyState,
} from "@/lib/browser-tests/keyboard/keyboardLayout";
import type { KeyboardTestMetrics } from "@/lib/types/testMetrics";
import { KEYBOARD_THRESHOLDS } from "@/lib/diagnostics/thresholds";

export default function KeyboardTestClient() {
  const router = useRouter();
  const { setTestStatus, completeHardwareTest } = useTestStore();
  const lang = useLocale() === "en" ? "en" as const : "vi" as const;
  const [stage, setStage] = useState<"intro" | "live" | "result">("intro");


  const containerRef = useRef<HTMLDivElement>(null);
  const [scale, setScale] = useState(1);

  const [includeNumpad, setIncludeNumpad] = useState<boolean>(KEYBOARD_THRESHOLDS.defaultIncludeNumpad);
  const [includeNavCluster, setIncludeNavCluster] = useState(false);

  // Adaptive key sizing: scale keys down for wider layouts so they fit without
  // excessive CSS scale transforms. gap-1 = 4px between keys.
  const KS = includeNumpad ? 44 : includeNavCluster ? 48 : 54;
  const GAP = 4; // gap-1
  // Main block widest row = 15 key-units with 13 inter-key gaps
  const mainW = 15 * KS + 13 * GAP;
  // Nav cluster = 3 keys, 2 gaps
  const navW = includeNavCluster ? 3 * KS + 2 * GAP : 0;
  // Numpad = 4 keys, 3 gaps
  const numW = includeNumpad ? 4 * KS + 3 * GAP : 0;
  // Chassis: p-6 = 24px each side, gap-4 = 16px between sections
  const sectionGaps = (includeNavCluster ? 16 : 0) + (includeNumpad ? 16 : 0);
  const chassisPad = 48; // p-6 each side
  const baseWidth = mainW + navW + numW + sectionGaps + chassisPad;
  // Height: main has 6 rows (fn + 5 alpha), nav/numpad each have 6 data rows + header
  const innerH = 6 * KS + 38; // fn row + gap(8) + 5 rows + 4 inter-row gaps(4*6=24)
  const chassisHeight = innerH + chassisPad;

  useEffect(() => {
    if (stage !== "live") return;
    const container = containerRef.current;
    if (!container) return;

    const observer = new ResizeObserver((entries) => {
      for (const entry of entries) {
        const width = entry.contentRect.width;
        if (width < baseWidth) {
          setScale(width / baseWidth);
        } else {
          setScale(1);
        }
      }
    });

    observer.observe(container);
    return () => observer.disconnect();
  }, [stage, baseWidth]);

  const [keyStates, setKeyStates] = useState<Map<string, KeyState>>(new Map());
  const [lastKey, setLastKey] = useState<string | null>(null);
  const [heldKeys, setHeldKeys] = useState<Set<string>>(new Set());

  const holdTimersRef = useRef<Map<string, number>>(new Map());
  const longHeldCodesRef = useRef<Set<string>>(new Set());
  const numpadCodes = getNumpadKeyCodes();
  const navCodes = NAV_CLUSTER.flat().filter((key) => !key.invisible).map((key) => key.code);
  const allCodes = getVisibleKeyCodes().filter((code) => {
    if (!includeNumpad && numpadCodes.includes(code)) return false;
    if (!includeNavCluster && navCodes.includes(code)) return false;
    return true;
  });
  const requiredCodes = getRequiredLaptopKeyCodes(allCodes);
  const requiredCodeSet = new Set(requiredCodes);
  const layoutProfile = includeNumpad ? "full-size" : includeNavCluster ? "tenkeyless" : "compact";
  const kbSessionRef = useRef<KeyboardSession>(createKeyboardSession());

  useEffect(() => {
    const currentTimers = holdTimersRef.current;
    if (stage !== "live") return;

    function down(e: KeyboardEvent) {
      const code = e.code;

      // Keep browser escape hatches available while preventing keys such as
      // Space, arrows, and F5 from navigating or refreshing during the test.
      const isAccessibilityKey =
        code === "Tab" ||
        code === "Escape" ||
        (e.metaKey && code === "KeyQ") ||
        (e.ctrlKey && code === "KeyR");

      if (!isAccessibilityKey) {
        e.preventDefault();
      }

      // Native autorepeat is expected while a key is held. Counting it as
      // separate presses would create false chatter warnings.
      if (e.repeat) return;

      recordKeyDown(kbSessionRef.current, code);
      setLastKey(code);

      setKeyStates((prev) => {
        const next = new Map(prev);
        const current = next.get(code);
        if (current === "released") {
          next.set(code, "pressed");
        } else if (!current || current === "untested") {
          next.set(code, "pressed");
        }
        return next;
      });

      // Detect held keys (key held > 1.5s without release)
      if (!currentTimers.has(code)) {
        const timer = window.setTimeout(() => {
          longHeldCodesRef.current.add(code);
          setHeldKeys((prev) => new Set([...prev, code]));
          setKeyStates((prev) => {
            const next = new Map(prev);
            next.set(code, "held");
            return next;
          });
        }, 1500);
        currentTimers.set(code, timer);
      }
    }

    function up(e: KeyboardEvent) {
      const code = e.code;
      recordKeyUp(kbSessionRef.current, code);

      // Clear hold timer
      const timer = currentTimers.get(code);
      if (timer) {
        clearTimeout(timer);
        currentTimers.delete(code);
      }

      setKeyStates((prev) => {
        const next = new Map(prev);
        next.set(code, "released");
        return next;
      });

      setHeldKeys((prev) => {
        const next = new Set(prev);
        next.delete(code);
        return next;
      });
    }

    // The OS can swallow keyup entirely (Win key, Alt/Cmd-Tab). On blur or tab
    // hide, release everything so stuck keys don't poison the ghosting metric.
    const releaseAll = () => {
      clearPressedKeys(kbSessionRef.current);
      setHeldKeys(new Set());
      currentTimers.forEach((timer) => clearTimeout(timer));
      currentTimers.clear();
    };
    window.addEventListener("keydown", down);
    window.addEventListener("keyup", up);
    window.addEventListener("blur", releaseAll);
    document.addEventListener("visibilitychange", releaseAll);
    return () => {
      window.removeEventListener("keydown", down);
      window.removeEventListener("keyup", up);
      window.removeEventListener("blur", releaseAll);
      document.removeEventListener("visibilitychange", releaseAll);
      currentTimers.forEach((timer) => clearTimeout(timer));
      currentTimers.clear();
    };
  }, [stage]);

  function start() {
    setTestStatus("keyboard", "testing");
    kbSessionRef.current = createKeyboardSession();
    longHeldCodesRef.current = new Set();
    setKeyStates(new Map());
    setHeldKeys(new Set());
    setLastKey(null);
    setStage("live");
  }

  const [validationMessage, setValidationMessage] = useState("");

  function finish(r: "passed" | "failed" | "untested") {
    if (r === "passed" && coverage < 85) {
      setValidationMessage(
        lang === "vi"
          ? `Cần thử ít nhất 85% nhóm phím cốt lõi (hiện tại ${coverage}%). Bạn vẫn có thể Bỏ qua.`
          : `Test at least 85% of the core keys (currently ${coverage}%). You can still Skip.`
      );
      return;
    }
    setValidationMessage("");
    const baseMetrics = finalizeKeyboardMetrics(
      kbSessionRef.current,
      requiredCodes,
      Array.from(longHeldCodesRef.current)
    );
    const testedCodes = new Set([...kbSessionRef.current.downTimes.keys(), ...longHeldCodesRef.current]);
    const metrics: KeyboardTestMetrics = {
      ...baseMetrics,
      rawKeysTested: allCodes.filter((code) => testedCodes.has(code)).length,
      rawKeysTotal: allCodes.length,
      layoutProfile,
      optionalGroups: [
        !includeNumpad ? "numpad" : "",
        !includeNavCluster ? "navigation" : "",
      ].filter(Boolean),
    };
    completeHardwareTest("keyboard",
      r,
      metrics
    );
    router.push("/test/touchpad");
  }

  const testedCount = requiredCodes.filter((code) => keyStates.has(code)).length;
  const totalKeys = requiredCodes.length;
  const optionalTestedCount = allCodes.filter((code) => !requiredCodeSet.has(code) && keyStates.has(code)).length;
  const coverage = totalKeys > 0 ? Math.round((testedCount / totalKeys) * 100) : 0;

  function getKeyStyle(code: string) {
    const state = keyStates.get(code);
    const optional = !requiredCodeSet.has(code);
    switch (state) {
      case "pressed":
        return {
          className: "bg-brand-600 text-[#052E16] border-brand-700 border-b-0",
          style: { transform: "translateY(3px)" },
        };
      case "released":
        return {
          className: "bg-emerald-500 text-white border-emerald-650 border-b-2 border-b-emerald-700",
          style: { transform: "translateY(1px)" },
        };
      case "held":
        return {
          className: "bg-amber-500 text-white border-amber-600 border-b-2 border-b-amber-700 animate-pulse",
          style: { transform: "translateY(1px)" },
        };
      default:
        return {
          className: cn(
            "bg-white dark:bg-zinc-800 border-zinc-200 dark:border-zinc-700 border-b-[3.5px] border-b-zinc-300 dark:border-b-zinc-950 text-zinc-800 dark:text-zinc-250 shadow-sm",
            optional && "border-dashed bg-zinc-50 text-[#64748B] dark:bg-zinc-950 dark:text-zinc-500 dark:border-zinc-700"
          ),
          style: {},
        };
    }
  }

  return (
    <div className="w-full">
      <HomeBreadcrumb
        items={[{ label: lang === "vi" ? "Bài kiểm tra" : "Tests", href: "/test" }]}
        current={lang === "vi" ? "Bàn phím" : "Keyboard"}
      />

      <PageHeader
        kicker={lang === "vi" ? "BÀI KIỂM TRA · ~2 phút" : "TEST · ~2 min"}
        title={lang === "vi" ? "Bàn phím" : "Keyboard"}
        subtitle={
          lang === "vi"
            ? "Kiểm tra nhóm phím cốt lõi; các phím khác vẫn ghi nhận nhưng không bắt buộc."
            : "Check the core keys; all other keys are recorded but remain optional."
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
                <Icon.Keyboard size={20} />
              </div>
              <div className="min-w-0">
                <div className="text-body leading-relaxed text-foreground">
                  {lang === "vi"
                    ? "Nhấn chữ A–Z, hàng số và các phím cơ bản. F1–F12, điều hướng, numpad và các phím phụ là tùy chọn."
                    : "Press A–Z, the number row, and basic keys. F1–F12, navigation, numpad, and secondary keys are optional."}
                </div>
                <div className="mt-3 flex flex-wrap gap-2">
                  <Badge tone="neutral" leftIcon={<Icon.Clock size={13} />}>
                    {lang === "vi" ? "~2 phút" : "~2 min"}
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
          <div className="p-4 sm:p-6">
            {/* Coverage & last key */}
            <div className="flex items-center justify-between mb-4">
              <div className="flex items-center gap-4">
                <div className="text-meta" aria-live="polite" aria-atomic="true">
                  <span className="text-[#64748B] dark:text-zinc-400">{lang === "vi" ? "Phím cốt lõi:" : "Core keys:"}</span>
                  <span className={cn("ml-1.5 font-bold tnum", coverage >= 90 ? "text-[#22C55E]" : coverage >= 50 ? "text-brand-600" : "text-[#64748B]")}>{coverage}%</span>
                  <span className="ml-1 text-[#94A3B8] dark:text-zinc-600 tnum">({testedCount}/{totalKeys})</span>
                </div>
                {heldKeys.size > 0 && (
                  <div role="alert" aria-live="assertive">
                    <Badge tone="bad" leftIcon={<Icon.Alert size={12} />}>
                      {lang === "vi" ? `${heldKeys.size} phím đang giữ` : `${heldKeys.size} key(s) held`}
                    </Badge>
                  </div>
                )}
              </div>
              {lastKey && (
                <div className="text-meta text-[#94A3B8] dark:text-zinc-550">
                  {lang === "vi" ? "Phím cuối:" : "Last:"} <span className="font-mono font-semibold text-[#0F172A] dark:text-zinc-200">{lastKey}</span>
                </div>
              )}
            </div>

            {/* Legend */}
            <div className="flex items-center gap-3 mb-4 text-caption text-[#64748B] dark:text-zinc-500">
              <span className="flex items-center gap-1"><span className="w-2.5 h-2.5 rounded-sm bg-[#E2E8F0] dark:bg-zinc-850 border border-zinc-300 dark:border-zinc-700" />{lang === "vi" ? "Chưa kiểm tra" : "Untested"}</span>
              <span className="flex items-center gap-1"><span className="w-2.5 h-2.5 rounded-sm bg-brand-600" />{lang === "vi" ? "Đang nhấn" : "Pressing"}</span>
              <span className="flex items-center gap-1"><span className="w-2.5 h-2.5 rounded-sm bg-[#22C55E]" />{lang === "vi" ? "OK (nhả)" : "OK (released)"}</span>
              <span className="flex items-center gap-1"><span className="w-2.5 h-2.5 rounded-sm bg-[#F59E0B]" />{lang === "vi" ? "Giữ lâu" : "Held"}</span>
              <span className="flex items-center gap-1"><span className="w-2.5 h-2.5 rounded-sm border border-dashed border-zinc-400 bg-zinc-50 dark:bg-zinc-950" />{lang === "vi" ? `Tùy chọn · đã thử ${optionalTestedCount}` : `Optional · ${optionalTestedCount} tested`}</span>
            </div>

            {/* Layout toggles */}
            <div className="mb-4 flex flex-wrap gap-2 justify-end">
              <button
                type="button"
                onClick={() => setIncludeNavCluster((v) => !v)}
                className={cn(
                  "inline-flex min-h-11 items-center justify-center rounded-lg border px-4 text-meta font-semibold transition-colors cursor-pointer",
                  includeNavCluster
                    ? "border-brand-600/40 bg-brand-50 text-brand-700 dark:border-brand-600/35 dark:bg-brand-600/12 dark:text-brand-600"
                    : "border-zinc-200 bg-white text-[#64748B] dark:border-zinc-800 dark:bg-zinc-900 dark:text-zinc-400"
                )}
              >
                {includeNavCluster
                  ? lang === "vi" ? "✓ Cụm điều hướng" : "✓ Navigation"
                  : lang === "vi" ? "+ Cụm điều hướng" : "+ Navigation"}
              </button>
              <button
                type="button"
                onClick={() => setIncludeNumpad((v) => !v)}
                className={cn(
                  "inline-flex min-h-11 items-center justify-center rounded-lg border px-4 text-meta font-semibold transition-colors cursor-pointer",
                  includeNumpad
                    ? "border-brand-600/40 bg-brand-50 text-brand-700 dark:border-brand-600/35 dark:bg-brand-600/12 dark:text-brand-600"
                    : "border-zinc-200 bg-white text-[#64748B] dark:border-zinc-800 dark:bg-zinc-900 dark:text-zinc-400"
                )}
              >
                {includeNumpad
                  ? lang === "vi" ? "✓ Phím số" : "✓ Numpad"
                  : lang === "vi" ? "+ Phím số" : "+ Numpad"}
              </button>
            </div>

            {/* Keyboard chassis */}
            <div ref={containerRef} className="-mx-4 sm:-mx-6 overflow-hidden">
              <div 
                style={{ 
                  height: `${chassisHeight * scale}px`,
                  transition: "height 0.2s ease"
                }}
                className="w-full overflow-hidden flex justify-center"
              >
                <div 
                  style={{ 
                    transform: `scale(${scale})`, 
                    transformOrigin: "top center",
                    width: `${baseWidth}px`
                  }}
                  className="flex gap-4 p-6 bg-zinc-100 dark:bg-zinc-900 border-2 border-zinc-200 dark:border-zinc-800 rounded-2xl shadow-lg select-none shrink-0"
                >
                  {/* Main QWERTY block */}
                  <div className="min-w-max">
                    <div className="space-y-1.5">
                      <KeyboardBlock rows={KEYBOARD_LAYOUT} getKeyStyle={getKeyStyle} keyWidth={KS} keyHeight={KS} fnRow />
                    </div>
                  </div>
                  {/* Nav cluster */}
                  {includeNavCluster && (
                    <div className="min-w-max">
                      <div className="space-y-1.5">
                        <KeyboardBlock rows={NAV_CLUSTER} getKeyStyle={getKeyStyle} keyWidth={KS} keyHeight={KS} />
                      </div>
                    </div>
                  )}
                  {/* Numpad */}
                  {includeNumpad && (
                    <div className="min-w-max">
                      <div className="space-y-1.5">
                        <KeyboardBlock rows={NUMPAD} getKeyStyle={getKeyStyle} keyWidth={KS} keyHeight={KS} />
                      </div>
                    </div>
                  )}
                </div>
              </div>
            </div>

            <div className="mt-8 pt-6 border-t border-[#E2E8F0] dark:border-zinc-800 flex flex-col sm:flex-row gap-3 sm:items-center sm:justify-end">
              <Button variant="outline" leftIcon={<Icon.X size={16} />} onClick={() => finish("failed")}>
                {lang === "vi" ? "Có phím kẹt/liệt" : "Stuck/dead keys found"}
              </Button>
              <Button variant="outline" leftIcon={<Icon.ChevronRight size={16} />} onClick={() => finish("untested")}>
                {lang === "vi" ? "Bỏ qua bài này" : "Skip this test"}
              </Button>
              <Button variant="success" leftIcon={<Icon.Check size={16} />} onClick={() => finish("passed")} disabled={coverage < 85}>
                {lang === "vi" ? "Đánh dấu các phím đã kiểm tra là đạt" : "Mark checked keys as passed"}
              </Button>
            </div>
            {validationMessage && (
              <p role="alert" className="mt-3 text-meta font-medium text-amber-700 dark:text-amber-300">
                {validationMessage}
              </p>
            )}
            {coverage < 85 && !validationMessage && (
              <p className="mt-3 text-meta text-[#64748B] dark:text-zinc-500">
                {lang === "vi"
                  ? `Cần thử ít nhất 85% nhóm phím cốt lõi (hiện tại ${coverage}%).`
                  : `Test at least 85% of the core keys (currently ${coverage}%).`}
              </p>
            )}
          </div>
        )}
      </Card>
    </div>
  );
}

function KeyboardBlock({
  rows,
  getKeyStyle,
  keyWidth,
  keyHeight,
  fnRow,
}: {
  rows: KeyDef[][];
  getKeyStyle: (code: string) => { className: string; style?: React.CSSProperties };
  keyWidth: number;
  keyHeight: number;
  fnRow?: boolean;
}) {
  // Font size adapts to key size
  const fontSize = keyWidth >= 54 ? 15 : keyWidth >= 48 ? 14 : keyWidth >= 44 ? 13 : 12;

  return (
    <>
      {rows.map((row, ri) => {
        // For the main block, row 0 is the function row (13 keys = 13 units).
        // Other rows are 15 units wide. Add spacers so they align.
        const isFnRow = fnRow && ri === 0;
        return (
          <div key={ri} className="flex gap-1" style={isFnRow ? { marginBottom: 4 } : undefined}>
            {isFnRow && (
              // After Esc: 0.5-unit gap; then every 4 keys: 0.25-unit gap
              <>
                {row.map((key, ki) => {
                  const w = key.width || 1;
                  const keyStyle = getKeyStyle(key.code);
                  const gapAfter = ki === 0 ? keyWidth * 0.5 : (ki === 4 || ki === 8) ? keyWidth * 0.25 : 0;
                  return (
                    <React.Fragment key={key.code}>
                      <div
                        className={cn(
                          "rounded-lg flex items-center justify-center font-bold select-none transition-all duration-75 border",
                          keyStyle.className
                        )}
                        style={{
                          width: `${w * keyWidth}px`,
                          height: `${keyHeight}px`,
                          fontSize: `${fontSize}px`,
                          ...keyStyle.style,
                        }}
                        title={key.code}
                      >
                        {key.label === "META_KEY" ? metaKeyGlyph() : key.label}
                      </div>
                      {gapAfter > 0 && <div style={{ width: `${gapAfter}px` }} aria-hidden="true" />}
                    </React.Fragment>
                  );
                })}
              </>
            )}
            {!isFnRow && row.map((key) => {
              const w = key.width || 1;
              if (key.invisible) {
                return (
                  <div
                    key={key.code}
                    aria-hidden="true"
                    style={{ width: `${w * keyWidth}px`, height: `${keyHeight}px` }}
                  />
                );
              }
              const keyStyle = getKeyStyle(key.code);
              return (
                <div
                  key={key.code}
                  className={cn(
                    "rounded-lg flex items-center justify-center font-bold select-none transition-all duration-75 border",
                    keyStyle.className
                  )}
                  style={{
                    width: `${w * keyWidth}px`,
                    height: `${keyHeight}px`,
                    fontSize: `${fontSize}px`,
                    ...keyStyle.style,
                  }}
                  title={key.code}
                >
                  {key.label === "META_KEY" ? metaKeyGlyph() : key.label}
                </div>
              );
            })}
          </div>
        );
      })}
    </>
  );
}
