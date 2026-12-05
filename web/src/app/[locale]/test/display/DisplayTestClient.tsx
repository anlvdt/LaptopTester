"use client";

import React, { useState, useEffect, useRef, useCallback } from "react";
import { createPortal } from "react-dom";
import { useLocale } from "next-intl";
import { useRouter } from "@/i18n/navigation";
import { Icon } from "@/components/shared/icons";
import { Button, Card, Badge, PageHeader, cn } from "@/components/shared/ui-primitives";
import { HomeBreadcrumb } from "@/components/shared/HomeBreadcrumb";
import { useTestStore } from "@/lib/store/testStore";
import { initTestResults, type DisplayTest } from "@/lib/browser-tests/display/displayTests";
import { renderSolidColor, renderGradient, renderCheckerboard, renderCalibration, renderGhostingTest } from "@/lib/browser-tests/display/patternRenderer";
import type { DisplayTestMetrics } from "@/lib/types/testMetrics";

export default function DisplayTestClient() {
  const router = useRouter();
  const { setTestStatus, completeHardwareTest } = useTestStore();
  const lang = useLocale() === "en" ? "en" as const : "vi" as const;
  const [stage, setStage] = useState<"intro" | "live" | "result">("intro");

  const [tests, setTests] = useState<DisplayTest[]>(() => initTestResults());
  const [currentIdx, setCurrentIdx] = useState(0);
  const [fullscreen, setFullscreen] = useState(false);
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const fullCanvasRef = useRef<HTMLCanvasElement>(null);
  const cancelAnimRef = useRef<(() => void) | null>(null);

  const currentTest = tests[currentIdx];

  function openFullscreen() {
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

  const renderPattern = useCallback((canvas: HTMLCanvasElement, test: DisplayTest) => {
    if (cancelAnimRef.current) {
      cancelAnimRef.current();
      cancelAnimRef.current = null;
    }

    canvas.width = canvas.clientWidth * (window.devicePixelRatio || 1);
    canvas.height = canvas.clientHeight * (window.devicePixelRatio || 1);

    switch (test.patternType) {
      case "solid":
        renderSolidColor(canvas, test.backgroundColor || "#000");
        break;
      case "gradient":
        renderGradient(canvas);
        break;
      case "checker":
        renderCheckerboard(canvas, Math.max(20, Math.round(canvas.width / 60)));
        break;
      case "calibration":
        renderCalibration(canvas);
        break;
      case "moving":
        cancelAnimRef.current = renderGhostingTest(canvas);
        break;
      default:
        renderSolidColor(canvas, "#000");
    }
  }, []);

  useEffect(() => {
    if (stage !== "live") return;
    if (canvasRef.current && currentTest) {
      renderPattern(canvasRef.current, currentTest);
    }
    return () => {
      if (cancelAnimRef.current) {
        cancelAnimRef.current();
        cancelAnimRef.current = null;
      }
    };
  }, [stage, currentIdx, renderPattern, currentTest]);

  useEffect(() => {
    if (!fullscreen) return;
    if (fullCanvasRef.current && currentTest) {
      renderPattern(fullCanvasRef.current, currentTest);
    }
    return () => {
      if (cancelAnimRef.current) {
        cancelAnimRef.current();
        cancelAnimRef.current = null;
      }
    };
  }, [fullscreen, currentIdx, renderPattern, currentTest]);

  // Keep the overlay in sync when native fullscreen exits via Esc or browser UI.
  useEffect(() => {
    const onFullscreenChange = () => {
      if (!document.fullscreenElement) setFullscreen(false);
    };
    document.addEventListener("fullscreenchange", onFullscreenChange);
    return () => document.removeEventListener("fullscreenchange", onFullscreenChange);
  }, []);

  const nextPattern = useCallback(() => {
    setTests((prev) => prev.map((t, i) => (i === currentIdx ? { ...t, result: "pass" } : t)));
    if (currentIdx < tests.length - 1) {
      setCurrentIdx(currentIdx + 1);
    } else {
      closeFullscreen();
    }
  }, [currentIdx, tests]);

  const prevPattern = useCallback(() => {
    if (currentIdx > 0) {
      setCurrentIdx(currentIdx - 1);
    }
  }, [currentIdx]);

  // Fullscreen controller
  useEffect(() => {
    if (!fullscreen) return;
    const handler = (e: KeyboardEvent) => {
      if (e.key === "Escape") {
        closeFullscreen();
      } else if (e.key === "ArrowRight" || e.key === "Space" || e.key === " " || e.key === "Enter") {
        nextPattern();
      } else if (e.key === "ArrowLeft") {
        prevPattern();
      }
    };
    window.addEventListener("keydown", handler);
    return () => window.removeEventListener("keydown", handler);
  }, [fullscreen, nextPattern, prevPattern]);

  const [autoplay, setAutoplay] = useState(false);

  useEffect(() => {
    if (!autoplay || !fullscreen) return;
    const timer = setTimeout(() => {
      if (currentIdx < tests.length - 1) {
        nextPattern();
      } else {
        nextPattern();
        setAutoplay(false);
      }
    }, 2500);
    return () => clearTimeout(timer);
  }, [autoplay, fullscreen, currentIdx, tests.length, nextPattern]);

  function start(auto = false) {
    setTestStatus("display", "testing");
    setTests(initTestResults());
    setCurrentIdx(0);
    setStage("live");
    setAutoplay(auto);
    openFullscreen();
  }

  const inspectedIds = tests.filter((t) => t.result === "pass" || t.result === "fail").map((t) => t.id);
  const canPass = inspectedIds.length === tests.length;
  const [validationMessage, setValidationMessage] = useState("");

  function finishAll(verdict: "passed" | "failed" | "untested") {
    if (verdict === "passed" && !canPass) {
      setValidationMessage(
        lang === "vi"
          ? "Hãy xem đủ tất cả mẫu trước khi đánh dấu đạt."
          : "Inspect every pattern before marking this test as passed."
      );
      return;
    }
    setValidationMessage("");
    const passedPatterns = tests.filter((t) => t.result === "pass");
    const failedPatterns = tests.filter((t) => t.result === "fail");
    const skippedPatterns = tests.filter((t) => t.result === "pending" || t.result === "skip");
    const metrics: DisplayTestMetrics = {
      totalPatterns: tests.length,
      passed: passedPatterns.length,
      failed: failedPatterns.length,
      skipped: skippedPatterns.length,
      failedPatternIds: failedPatterns.map((t) => t.id),
      inspectedPatternIds: inspectedIds,
      inspectionMethod: inspectedIds.length > 0 ? "detailed-patterns" : undefined,
    };
    completeHardwareTest(
      "display",
      verdict,
      metrics
    );
    router.push("/test/keyboard");
  }

  return (
    <div className="w-full">
      <HomeBreadcrumb
        items={[{ label: lang === "vi" ? "Bài kiểm tra" : "Tests", href: "/test" }]}
        current={lang === "vi" ? "Màn hình" : "Display"}
      />

      <PageHeader
        kicker={lang === "vi" ? `BÀI KIỂM TRA · ${tests.length} mẫu` : `TEST · ${tests.length} patterns`}
        title={lang === "vi" ? "Màn hình" : "Display"}
        subtitle={
          lang === "vi"
            ? "Điểm chết, màu sắc, hở sáng, banding, ghosting, calibration. Kiểm tra từng mẫu và đánh giá."
            : "Dead pixels, colour, backlight bleed, banding, ghosting, calibration. Review each pattern and judge."
        }
        right={
          <Badge tone="brand" leftIcon={<span className="relative inline-block w-2 h-2 rounded-full bg-brand-600 pulse-dot" />}>
            {`${currentIdx + 1}/${tests.length}`}
          </Badge>
        }
      />

      <Card className="overflow-hidden shadow-sm">
        {stage === "intro" && (
          <div className="flex flex-col">
            <div className="flex items-start gap-4 p-5 sm:p-6">
              <div className="flex h-11 w-11 shrink-0 items-center justify-center rounded-md border border-border bg-muted text-foreground">
                <Icon.Display size={20} />
              </div>
              <div className="min-w-0">
                <div className="text-body leading-relaxed text-foreground">
                  {lang === "vi"
                    ? "Xem lần lượt các mẫu toàn màn hình và đánh dấu nếu thấy lỗi."
                    : "Review each full-screen pattern and mark any visible issue."}
                </div>
                <div className="mt-3 flex flex-wrap gap-2">
                  <Badge tone="neutral" leftIcon={<Icon.Clock size={13} />}>
                    {lang === "vi" ? "~2 phút" : "~2 min"}
                  </Badge>
                  <Badge tone="neutral" leftIcon={<Icon.ShieldCheck size={13} />}>
                    {lang === "vi" ? "Quan sát thủ công" : "User observed"}
                  </Badge>
                </div>
              </div>
            </div>
            <div className="flex flex-col-reverse gap-2 border-t border-border px-5 py-4 sm:flex-row sm:justify-end sm:px-6">
              <Button size="md" variant="secondary" onClick={() => start(true)} leftIcon={<Icon.Play size={16} />}>
                {lang === "vi" ? "Trình chiếu tự động" : "Autoplay slideshow"}
              </Button>
              <Button size="md" variant="primary" onClick={() => start(false)} rightIcon={<Icon.ArrowRight size={16} />}>
                {lang === "vi" ? "Bắt đầu thủ công" : "Start manual"}
              </Button>
            </div>
          </div>
        )}
        {stage === "live" && currentTest && (
          <div className="p-6 sm:p-8">
            {/* Progress dots */}
            <div className="flex items-center gap-1.5 mb-4">
              {tests.map((t, i) => (
                <button
                  key={t.id}
                  onClick={() => setCurrentIdx(i)}
                  className={cn(
                    "w-2.5 h-2.5 rounded-full transition-colors cursor-pointer",
                    i === currentIdx ? "bg-brand-600 scale-125" :
                    t.result === "pass" ? "bg-[#22C55E]" :
                    t.result === "fail" ? "bg-[#EF4444]" :
                    t.result === "skip" ? "bg-[#CBD5E1] dark:bg-zinc-700" :
                    "bg-[#E2E8F0] dark:bg-zinc-800"
                  )}
                />
              ))}
              <span className="ml-2 text-meta text-[#94A3B8] dark:text-zinc-500 tnum">{currentIdx + 1}/{tests.length}</span>
            </div>

            {/* Test title & instruction */}
            <h3 className="text-body font-semibold text-[#0F172A] dark:text-zinc-100">
              {lang === "vi" ? currentTest.nameVi : currentTest.nameEn}
            </h3>
            <p className="mt-1 text-body text-[#64748B] dark:text-zinc-400">
              {lang === "vi" ? currentTest.instructionVi : currentTest.instructionEn}
            </p>

            {/* Canvas preview */}
            <div
              className="mt-4 relative rounded-[12px] border border-zinc-200 dark:border-zinc-800 overflow-hidden shadow-md cursor-pointer max-w-2xl mx-auto aspect-[16/9] w-full bg-black"
              onClick={() => start(false)}
            >
              <canvas
                ref={canvasRef}
                className="w-full h-full block"
              />
              <div className="absolute top-3 right-3 inline-flex h-7 items-center gap-1.5 rounded-full border border-border bg-card/80 px-2.5 text-caption font-medium text-foreground shadow-sm backdrop-blur">
                <Icon.Display size={12} />
                {lang === "vi" ? "Click để xem toàn màn hình" : "Click for full screen"}
              </div>
            </div>

            {/* Fullscreen controls */}
            <div className="mt-4 flex gap-3 justify-center">
              <Button variant="primary" onClick={() => start(true)} leftIcon={<Icon.Play size={14} />}>
                {lang === "vi" ? "Chạy tự động" : "Autoplay slideshow"}
              </Button>
              <Button variant="secondary" onClick={() => start(false)} leftIcon={<Icon.Display size={14} />}>
                {lang === "vi" ? "Xem toàn màn hình" : "Full screen"}
              </Button>
            </div>

            {/* Fullscreen overlay — portal to document.body so overflow-hidden
                parents (sidebars, cards) cannot clip the fixed-position cover. */}
            {fullscreen
              ? createPortal(
                  <div
                    className="fixed inset-0 z-[60] cursor-pointer bg-black select-none"
                    onMouseDown={(e) => e.preventDefault()}
                    onClick={nextPattern}
                  >
                    <canvas
                      ref={fullCanvasRef}
                      className="w-full h-full block"
                    />
                    <div className="absolute top-4 right-4 inline-flex h-8 items-center gap-2 rounded-full border border-border bg-card/90 px-3 text-caption font-semibold text-foreground shadow-md backdrop-blur">
                      <Icon.Display size={13} /> {autoplay ? (lang === "vi" ? "Đang chạy tự động · Click để chuyển nhanh · ESC: thoát" : "Autoplay active · Click to skip · ESC: exit") : (lang === "vi" ? "Click/Space: chuyển mẫu · ESC: thoát" : "Click/Space: next · ESC: exit")}
                    </div>
                  </div>,
                  document.body
                )
              : null}

            {/* Final verdict prompt */}
            <div className="mt-8 pt-6 border-t border-[#E2E8F0] dark:border-zinc-800">
              <h4 className="text-body font-semibold text-[#0F172A] dark:text-zinc-200 mb-3">
                {lang === "vi" ? "Màn hình có lỗi hiển thị nào không?" : "Are there any screen display issues?"}
              </h4>
              <div className="flex flex-wrap gap-3">
                <Button variant="outline" leftIcon={<Icon.X size={16} />} onClick={() => finishAll("failed")}>
                  {lang === "vi" ? "Có lỗi hiển thị (Lỗi)" : "Yes, issues found (Fail)"}
                </Button>
                <Button variant="outline" leftIcon={<Icon.ChevronRight size={16} />} onClick={() => finishAll("untested")}>
                  {lang === "vi" ? "Bỏ qua bài này" : "Skip this test"}
                </Button>
                <Button variant="success" leftIcon={<Icon.Check size={16} />} onClick={() => finishAll("passed")} disabled={!canPass}>
                  {lang === "vi" ? "Không thấy lỗi ở mẫu đã soi (Đạt)" : "No issue observed in inspected patterns (Pass)"}
                </Button>
              </div>
              {!canPass && (
                <p className="mt-2 text-meta text-[#64748B] dark:text-zinc-500">
                  {lang === "vi"
                    ? `Đã xem ${inspectedIds.length}/${tests.length} mẫu.`
                    : `Inspected ${inspectedIds.length}/${tests.length} patterns.`}
                </p>
              )}
              {validationMessage && (
                <p role="alert" className="mt-2 text-meta font-medium text-amber-700 dark:text-amber-300">
                  {validationMessage}
                </p>
              )}
            </div>
          </div>
        )}
      </Card>
    </div>
  );
}
