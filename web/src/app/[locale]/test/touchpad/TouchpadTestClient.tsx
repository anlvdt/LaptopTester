"use client";

import React, { useState, useEffect, useRef, useCallback } from "react";
import { useLocale } from "next-intl";
import { useRouter } from "@/i18n/navigation";
import { Icon } from "@/components/shared/icons";
import { Button, Card, Badge, PageHeader, cn } from "@/components/shared/ui-primitives";
import { HomeBreadcrumb } from "@/components/shared/HomeBreadcrumb";
import { useTestStore } from "@/lib/store/testStore";
import { scoreTouchpadDetailed, TOUCHPAD_THRESHOLDS } from "@/lib/diagnostics/thresholds";

interface TrailPoint {
  x: number;
  y: number;
  t: number;
}

export default function TouchpadTestClient() {
  const router = useRouter();
  const { setTestStatus, completeHardwareTest } = useTestStore();
  const pointerTypesRef = useRef<Set<string>>(new Set());
  const pointerCountsRef = useRef({ touch: 0, mouse: 0, pen: 0 });
  const lang = useLocale() === "en" ? "en" as const : "vi" as const;
  const [stage, setStage] = useState<"intro" | "live" | "result">("intro");

  const [pos, setPos] = useState<{ x: number; y: number } | null>(null);
  const [clicks, setClicks] = useState({ L: 0, R: 0, middle: 0, double: 0 });
  const [scrollDelta, setScrollDelta] = useState({ x: 0, y: 0 });
  const [maxTouches, setMaxTouches] = useState(0);
  const [trail, setTrail] = useState<TrailPoint[]>([]);
  const [totalDistance, setTotalDistance] = useState(0);
  const [corners, setCorners] = useState({ tl: false, tr: false, bl: false, br: false });
  const [validationMessage, setValidationMessage] = useState("");
  const [testAreaSize, setTestAreaSize] = useState({ width: 0, height: 0 });
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const areaRef = useRef<HTMLDivElement>(null);
  const lastPosRef = useRef<{ x: number; y: number } | null>(null);

  useEffect(() => {
    if (stage !== "live") return;
    const preventSelection = (e: Event) => e.preventDefault();
    document.addEventListener("selectstart", preventSelection);
    window.getSelection()?.removeAllRanges();
    return () => document.removeEventListener("selectstart", preventSelection);
  }, [stage]);

  // Draw trail on canvas
  useEffect(() => {
    if (stage !== "live") return;
    const canvas = canvasRef.current;
    if (!canvas) return;
    const ctx = canvas.getContext("2d");
    if (!ctx) return;

    canvas.width = canvas.clientWidth * (window.devicePixelRatio || 1);
    canvas.height = canvas.clientHeight * (window.devicePixelRatio || 1);
    const scale = window.devicePixelRatio || 1;

    ctx.clearRect(0, 0, canvas.width, canvas.height);

    if (trail.length < 2) return;

    ctx.strokeStyle = "rgba(37, 99, 235, 0.4)";
    ctx.lineWidth = 2 * scale;
    ctx.lineCap = "round";
    ctx.lineJoin = "round";
    ctx.beginPath();
    ctx.moveTo(trail[0].x * scale, trail[0].y * scale);
    for (let i = 1; i < trail.length; i++) {
      ctx.lineTo(trail[i].x * scale, trail[i].y * scale);
    }
    ctx.stroke();
  }, [trail, stage]);

  const handlePointerMove = useCallback((e: React.PointerEvent<HTMLDivElement>) => {
    pointerTypesRef.current.add(e.pointerType);
    const t = e.pointerType as "touch" | "mouse" | "pen";
    if (t in pointerCountsRef.current) {
      pointerCountsRef.current[t]++;
    }

    const r = e.currentTarget.getBoundingClientRect();
    const x = e.clientX - r.left;
    const y = e.clientY - r.top;
    setTestAreaSize({ width: Math.round(r.width), height: Math.round(r.height) });
    setPos({ x, y });

    // Track trail
    setTrail((prev) => {
      const next = [...prev, { x, y, t: Date.now() }];
      if (next.length > 2000) return next.slice(-1500);
      return next;
    });

    // Accumulate distance
    if (lastPosRef.current) {
      const dx = x - lastPosRef.current.x;
      const dy = y - lastPosRef.current.y;
      const dist = Math.sqrt(dx * dx + dy * dy);
      if (dist > 1) {
        setTotalDistance((prev) => prev + dist);
      }
    }
    lastPosRef.current = { x, y };

    // Corner detection is relative to the rendered test area, not a fixed
    // touchpad size. This keeps the protocol fair across laptop models.
    const w = r.width;
    const h = r.height;
    const marginX = Math.max(28, w * 0.12);
    const marginY = Math.max(28, h * 0.12);
    if (x < marginX && y < marginY) setCorners((c) => ({ ...c, tl: true }));
    if (x > w - marginX && y < marginY) setCorners((c) => ({ ...c, tr: true }));
    if (x < marginX && y > h - marginY) setCorners((c) => ({ ...c, bl: true }));
    if (x > w - marginX && y > h - marginY) setCorners((c) => ({ ...c, br: true }));
  }, []);

  function start() {
    setTestStatus("touchpad", "testing");
    pointerTypesRef.current = new Set();
    pointerCountsRef.current = { touch: 0, mouse: 0, pen: 0 };
    setClicks({ L: 0, R: 0, middle: 0, double: 0 });
    setScrollDelta({ x: 0, y: 0 });
    setMaxTouches(0);
    setTrail([]);
    setTotalDistance(0);
    setCorners({ tl: false, tr: false, bl: false, br: false });
    setValidationMessage("");
    setTestAreaSize({ width: 0, height: 0 });
    setPos(null);
    lastPosRef.current = null;
    setStage("live");
  }

  function finish(r: "passed" | "failed" | "untested") {
    if (r === "passed" && !canPass) {
      setValidationMessage(
        lang === "vi"
          ? "Hãy rê đủ vùng, click và cuộn trước khi đánh dấu đạt."
          : "Sweep enough area, click, and scroll before marking this as passed."
      );
      return;
    }
    const types = Array.from(pointerTypesRef.current);
    const pc = pointerCountsRef.current;
    const metrics = {
      pointerTypes: types,
      likelyTouchpad: types.includes("touch"),
      coverageScore,
      testAreaWidthPx: testAreaSize.width,
      testAreaHeightPx: testAreaSize.height,
      leftClicks: clicks.L,
      rightClicks: clicks.R,
      scrollPixels: Math.abs(scrollDelta.y) + Math.abs(scrollDelta.x),
      horizontalScrollPixels: Math.abs(scrollDelta.x),
      trailDistancePx: Math.round(totalDistance),
      cornersHit,
      touchEvents: pc.touch,
      mouseEvents: pc.mouse,
      penEvents: pc.pen,
    };
    completeHardwareTest("touchpad",
      r,
      metrics
    );
    router.push("/test/camera");
  }

  const cornersHit = Object.values(corners).filter(Boolean).length;
  const areaDiagonal = Math.max(1, Math.hypot(testAreaSize.width || 640, testAreaSize.height || 360));
  const normalizedDistance = Math.min(1, totalDistance / (areaDiagonal * 1.4));
  const coverageScore = scoreTouchpadDetailed({
    cornersHit,
    leftClicks: clicks.L,
    rightClicks: clicks.R,
    scrollPixels: Math.abs(scrollDelta.y) + Math.abs(scrollDelta.x),
    trailNormalized: normalizedDistance,
  });
  const canPass =
    clicks.L > 0 &&
    cornersHit >= 3 &&
    coverageScore >= TOUCHPAD_THRESHOLDS.warnScore;

  return (
    <div className="w-full">
      <HomeBreadcrumb
        items={[{ label: lang === "vi" ? "Bài kiểm tra" : "Tests", href: "/test" }]}
        current={lang === "vi" ? "Touchpad" : "Touchpad"}
      />

      <PageHeader
        kicker={lang === "vi" ? "BÀI KIỂM TRA · ~2 phút" : "TEST · ~2 min"}
        title={lang === "vi" ? "Touchpad" : "Touchpad"}
        subtitle={
          lang === "vi"
            ? "Kiểm tra độ mượt, click, cuộn và khả năng rê tới toàn bộ vùng touchpad."
            : "Check smooth tracking, clicks, scrolling, and movement across the touchpad area."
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
                <Icon.Touchpad size={20} />
              </div>
              <div className="min-w-0">
                <div className="text-body leading-relaxed text-foreground">
                  {lang === "vi"
                    ? "Mỗi model có kích thước touchpad khác nhau. Bài này đo tương đối theo vùng kiểm tra: quét 4 góc, click trái/phải, cuộn và quãng đường rê."
                    : "Every model has a different touchpad size. This test measures relative coverage in the test area: four corners, left/right clicks, scroll, and movement distance."}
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
          <div className="p-4 sm:p-5 select-none" onDragStart={(e) => e.preventDefault()}>
            <h3 className="text-caption uppercase tracking-widest text-[#64748B] dark:text-zinc-400 font-semibold mb-2">
              {lang === "vi" ? "Vùng kiểm tra con trỏ" : "Pointer tracking area"}
            </h3>

            {/* Drawing/tracking area */}
            <div
              ref={areaRef}
              className="input-test-area relative mx-auto aspect-[5/2] w-full max-w-xl min-h-[128px] max-h-[200px] rounded-lg border border-dashed border-zinc-200 dark:border-zinc-800 bg-zinc-50 dark:bg-zinc-950/40 overflow-hidden cursor-crosshair shadow-inner"
              style={{ touchAction: "none" }}
              onPointerDown={(e) => {
                pointerTypesRef.current.add(e.pointerType);
                const t = e.pointerType as "touch" | "mouse" | "pen";
                if (t in pointerCountsRef.current) {
                  pointerCountsRef.current[t]++;
                }
                const isSecondary = e.button === 2 || (e.buttons & 2) === 2 || (e.button === 0 && e.ctrlKey);
                if (isSecondary) {
                  setClicks((c) => ({ ...c, R: c.R + 1 }));
                } else if (e.button === 1) {
                  setClicks((c) => ({ ...c, middle: c.middle + 1 }));
                } else if (e.button === 0) {
                  setClicks((c) => ({ ...c, L: c.L + 1 }));
                }
              }}
              onPointerMove={handlePointerMove}
              onMouseLeave={() => setPos(null)}
              onDoubleClick={() => setClicks((c) => ({ ...c, double: c.double + 1 }))}
              onContextMenu={(e) => {
                e.preventDefault();
              }}
              onWheel={(e) => {
                setScrollDelta((prev) => ({
                  x: prev.x + Math.abs(e.deltaX),
                  y: prev.y + Math.abs(e.deltaY),
                }));
              }}
              onTouchStart={(e) => {
                const count = e.touches.length;
                setMaxTouches((prev) => Math.max(prev, count));
              }}
            >
              {/* Trail canvas */}
              <canvas
                ref={canvasRef}
                className="absolute inset-0 w-full h-full pointer-events-none"
              />

              {/* Current cursor */}
              {pos && (
                <div
                  className="absolute w-6 h-6 rounded-full bg-brand-600/25 border-2 border-brand-600 pointer-events-none -translate-x-1/2 -translate-y-1/2"
                  style={{ left: pos.x, top: pos.y }}
                />
              )}

              {/* Corner indicators */}
              {(["tl", "tr", "bl", "br"] as const).map((corner) => {
                const hit = corners[corner];
                const posClass = {
                  tl: "top-2 left-2",
                  tr: "top-2 right-2",
                  bl: "bottom-2 left-2",
                  br: "bottom-2 right-2",
                }[corner];
                return (
                  <div
                    key={corner}
                    className={cn(
                      "absolute w-5 h-5 rounded-full border-2 transition-colors",
                      posClass,
                      hit ? "bg-[#22C55E] border-[#22C55E]" : "bg-transparent border-[#CBD5E1] dark:border-zinc-700"
                    )}
                  />
                );
              })}

              {/* Stats overlay */}
              <div className="absolute bottom-2 left-1/2 -translate-x-1/2 text-caption text-[#64748B] dark:text-zinc-400 tnum bg-white dark:bg-zinc-900 border border-[#E2E8F0] dark:border-zinc-800 rounded-md px-2 py-0.5 flex flex-wrap items-center gap-x-2 gap-y-0.5 shadow-sm select-none whitespace-nowrap">
                <span>L:{clicks.L}</span>
                <span>R:{clicks.R}</span>
                <span>Mid:{clicks.middle}</span>
                <span>Dbl:{clicks.double}</span>
                <span className="text-[#CBD5E1] dark:text-zinc-700">|</span>
                <span>Scroll:{Math.round(scrollDelta.y)}</span>
                {maxTouches > 0 && <span>Touch:{maxTouches}pt</span>}
                {pos && <span>{Math.round(pos.x)},{Math.round(pos.y)}</span>}
              </div>
            </div>

            {/* Metrics grid */}
            <div className="mt-3 grid grid-cols-2 sm:grid-cols-4 gap-2">
              <MetricCard
                label={lang === "vi" ? "Điểm phủ" : "Coverage score"}
                value={`${coverageScore}/100`}
                ok={coverageScore >= 70}
              />
              <MetricCard
                label={lang === "vi" ? "Click trái/phải" : "Left/right clicks"}
                value={`${clicks.L + clicks.R + clicks.middle}`}
                ok={clicks.L > 0 && clicks.R > 0}
              />
              <MetricCard
                label={lang === "vi" ? "Cuộn (scroll)" : "Scroll delta"}
                value={scrollDelta.y > 0 ? `${Math.round(scrollDelta.y)}px` : "—"}
                ok={scrollDelta.y > 100}
              />
              <MetricCard
                label={lang === "vi" ? "Quãng đường" : "Distance"}
                value={totalDistance > 0 ? `${Math.round(totalDistance)}px` : "—"}
                ok={totalDistance > 500}
              />
            </div>
            <div className="mt-4 pt-4 border-t border-[#E2E8F0] dark:border-zinc-800 flex flex-col sm:flex-row gap-2 sm:items-center sm:justify-end">
              <Button variant="outline" leftIcon={<Icon.X size={16} />} onClick={() => finish("failed")}>
                {lang === "vi" ? "Có lỗi loạn/kẹt" : "Touchpad broken"}
              </Button>
              <Button variant="outline" leftIcon={<Icon.ChevronRight size={16} />} onClick={() => finish("untested")}>
                {lang === "vi" ? "Bỏ qua bài này" : "Skip this test"}
              </Button>
              <Button variant="success" leftIcon={<Icon.Check size={16} />} onClick={() => finish("passed")} disabled={!canPass}>
                {lang === "vi" ? "Hoạt động mượt mà" : "Works fine"}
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

function MetricCard({ label, value, ok }: { label: string; value: string; ok: boolean }) {
  return (
    <div className={cn(
      "rounded-md border px-2.5 py-2 transition-colors",
      ok ? "border-[#22C55E]/30 bg-[#F0FDF4] dark:bg-emerald-950/15 dark:border-emerald-800/30" : "border-zinc-200 dark:border-zinc-800 bg-zinc-50 dark:bg-zinc-900"
    )}>
      <div className="text-caption uppercase tracking-widest text-[#94A3B8] dark:text-zinc-500 font-semibold">{label}</div>
      <div className="mt-0.5 text-body font-bold tnum text-[#0F172A] dark:text-zinc-200">{value}</div>
    </div>
  );
}
