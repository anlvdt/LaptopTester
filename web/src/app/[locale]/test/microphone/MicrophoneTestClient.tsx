"use client";

import React, { useState, useEffect, useRef } from "react";
import { useLocale } from "next-intl";
import { useRouter } from "@/i18n/navigation";
import { Icon } from "@/components/shared/icons";
import { Button, Card, Badge, PageHeader, PermissionExplainer, cn } from "@/components/shared/ui-primitives";
import { HomeBreadcrumb } from "@/components/shared/HomeBreadcrumb";
import { useTestStore } from "@/lib/store/testStore";
import { analyzeMicrophoneSample } from "@/lib/browser-tests/microphone/micAnalysis";
import {
  createMicAccumulator,
  finalizeMicSession,
  micConfirmReady,
  pushMicFrame,
  resumeAudioContext,
  type MicAccumulator,
} from "@/lib/browser-tests/microphone/micSession";
import { enumerateMediaDevices, type DeviceInventoryItem } from "@/lib/utils/hardwareDetector";

interface MicMetrics {
  avgDb: number;
  peakDb: number;
  noiseFloorDb: number;
  sampleRate: number;
  channels: number;
}

export default function MicrophoneTestClient() {
  const router = useRouter();
  const { setTestStatus, completeHardwareTest } = useTestStore();
  const lang = useLocale() === "en" ? "en" as const : "vi" as const;
  const [stage, setStage] = useState<"intro" | "live" | "result">("intro");
  const [showPerm, setShowPerm] = useState(false);
  const [elapsedSec, setElapsedSec] = useState(0);
  const [validationMessage, setValidationMessage] = useState("");
  const [canConfirmPass, setCanConfirmPass] = useState(false);

  const [bars, setBars] = useState<number[]>(Array(28).fill(8));
  const metricsRef = useRef<MicMetrics>({ avgDb: -Infinity, peakDb: -Infinity, noiseFloorDb: 0, sampleRate: 0, channels: 0 });
  const [liveMetrics, setLiveMetrics] = useState<MicMetrics>({ avgDb: -Infinity, peakDb: -Infinity, noiseFloorDb: 0, sampleRate: 0, channels: 0 });
  const micAccRef = useRef<MicAccumulator | null>(null);
  const [microphones, setMicrophones] = useState<DeviceInventoryItem[]>([]);
  const [selectedMicrophoneId, setSelectedMicrophoneId] = useState("");

  useEffect(() => {
    enumerateMediaDevices().then((devices) => {
      const audioDevices = devices.filter((device) => device.kind === "audioinput");
      setMicrophones(audioDevices);
      setSelectedMicrophoneId((current) => current || audioDevices[0]?.deviceId || "");
    });
  }, []);

  useEffect(() => {
    if (stage !== "live") return;

    let cancelled = false;
    let audioContext: AudioContext | null = null;
    let analyser: AnalyserNode | null = null;
    let micStream: MediaStream | null = null;
    let source: MediaStreamAudioSourceNode | null = null;
    let animationFrameId = 0;
    let peakDb = -Infinity;
    let startedAt = 0;

    navigator.mediaDevices
      .getUserMedia({
        audio: selectedMicrophoneId ? { deviceId: { exact: selectedMicrophoneId } } : true,
      })
      .then(async (stream) => {
        if (cancelled) {
          stream.getTracks().forEach((track) => track.stop());
          return;
        }
        micStream = stream;
        const AudioContextClass = window.AudioContext || (window as unknown as { webkitAudioContext: typeof AudioContext }).webkitAudioContext;
        audioContext = new AudioContextClass();
        await resumeAudioContext(audioContext);
        if (cancelled) {
          stream.getTracks().forEach((track) => track.stop());
          return;
        }
        analyser = audioContext.createAnalyser();
        analyser.fftSize = 256;
        analyser.smoothingTimeConstant = 0.3;

        source = audioContext.createMediaStreamSource(stream);
        source.connect(analyser);

        // Record stream properties
        const track = stream.getAudioTracks()[0];
        const settings = track.getSettings();
        enumerateMediaDevices().then((devices) => {
          if (cancelled) return;
          const audioDevices = devices.filter((device) => device.kind === "audioinput");
          setMicrophones(audioDevices);
          setSelectedMicrophoneId(settings.deviceId || selectedMicrophoneId);
        });
        metricsRef.current.sampleRate = audioContext.sampleRate;
        metricsRef.current.channels = settings.channelCount || 1;
        micAccRef.current = createMicAccumulator();
        startedAt = performance.now();

        const frequencyData = new Uint8Array(analyser.frequencyBinCount);
        const timeDomainData = new Uint8Array(analyser.fftSize);

        const updateAnalyser = () => {
          if (cancelled || !analyser) return;
          const elapsed = startedAt ? (performance.now() - startedAt) / 1000 : 0;
          setElapsedSec(Math.round(elapsed * 10) / 10);
          const calibrating = startedAt === 0 || elapsed < 2;

          // Frequency domain for visualization bars
          analyser.getByteFrequencyData(frequencyData);
          const newBars = Array.from(frequencyData)
            .slice(0, 28)
            .map((val) => Math.max(8, Math.round((val / 255) * 100)));
          while (newBars.length < 28) newBars.push(8);
          setBars(newBars);

          // Time domain for real RMS & peak dB computation
          analyser.getByteTimeDomainData(timeDomainData);

          let sumSquares = 0;
          let maxAmplitude = 0;
          for (let i = 0; i < timeDomainData.length; i++) {
            const sample = (timeDomainData[i] - 128) / 128;
            sumSquares += sample * sample;
            const absVal = Math.abs(sample);
            if (absVal > maxAmplitude) maxAmplitude = absVal;
          }

          const rms = Math.sqrt(sumSquares / timeDomainData.length);
          const rmsDb = rms > 0 ? 20 * Math.log10(rms) : -Infinity;
          const currentPeakDb = maxAmplitude > 0 ? 20 * Math.log10(maxAmplitude) : -Infinity;

          if (currentPeakDb > peakDb) peakDb = currentPeakDb;

          if (micAccRef.current) {
            pushMicFrame(micAccRef.current, rmsDb, currentPeakDb, calibrating);
            if (micAccRef.current.totalFrames % 10 === 0) {
              setCanConfirmPass(
                micConfirmReady(
                  finalizeMicSession(
                    micAccRef.current,
                    metricsRef.current.sampleRate,
                    metricsRef.current.channels,
                  ),
                ),
              );
            }
          }

          const noiseFloor = micAccRef.current && isFinite(micAccRef.current.cachedFloor)
            ? micAccRef.current.cachedFloor
            : rmsDb;

          const updated: MicMetrics = {
            avgDb: Math.round(rmsDb * 10) / 10,
            peakDb: Math.round(peakDb * 10) / 10,
            noiseFloorDb: Math.round(noiseFloor * 10) / 10,
            sampleRate: metricsRef.current.sampleRate,
            channels: metricsRef.current.channels,
          };
          metricsRef.current = updated;
          setLiveMetrics(updated);

          animationFrameId = requestAnimationFrame(updateAnalyser);
        };

        animationFrameId = requestAnimationFrame(updateAnalyser);
      })
      .catch((err) => {
        if (cancelled) return;
        console.error("Microphone analysis failed:", err);
        setShowPerm(true);
      });

    return () => {
      cancelled = true;
      cancelAnimationFrame(animationFrameId);
      if (source) source.disconnect();
      if (analyser) analyser.disconnect();
      if (audioContext) audioContext.close();
      if (micStream) micStream.getTracks().forEach((track) => track.stop());
    };
  }, [stage, selectedMicrophoneId]);

  function start() {
    setShowPerm(true);
  }

  function allowPerm() {
    setShowPerm(false);
    setTestStatus("microphone", "testing");
    micAccRef.current = null;
    setElapsedSec(0);
    setCanConfirmPass(false);
    setValidationMessage("");
    setStage("live");
  }

  function cancelPerm() {
    setShowPerm(false);
  }

  function finish(r: "passed" | "failed" | "untested") {
    const m = metricsRef.current;
    const acc = micAccRef.current;
    if (r === "passed") {
      const metricsPreview =
        acc && m.sampleRate > 0
          ? finalizeMicSession(acc, m.sampleRate, m.channels)
          : undefined;
      if (!micConfirmReady(metricsPreview)) {
        setValidationMessage(
          lang === "vi"
            ? "Hãy giữ im lặng cho pha lấy nền rồi nói vài tiếng trước khi đánh dấu đạt. Bạn vẫn có thể bỏ qua hoặc báo lỗi."
            : "Stay quiet for the baseline and speak a few words before marking this as passed. You can still skip or report an issue."
        );
        return;
      }
    }
    setStage("result");
    const metrics =
      acc && m.sampleRate > 0
        ? finalizeMicSession(acc, m.sampleRate, m.channels)
        : analyzeMicrophoneSample({
            peakDbfs: m.peakDb,
            avgDbfs: m.avgDb,
            noiseFloorDbfs: m.noiseFloorDb,
            sampleRateHz: m.sampleRate,
            channels: m.channels,
          });
    completeHardwareTest("microphone",
      r,
      metrics
    );
    router.push("/test/speaker");
  }

  function formatDb(db: number): string {
    if (!isFinite(db)) return "−∞ dB";
    return `${db > 0 ? "" : ""}${db.toFixed(1)} dBFS`;
  }

  return (
    <div className="w-full">
      <HomeBreadcrumb
        items={[{ label: lang === "vi" ? "Bài kiểm tra" : "Tests", href: "/test" }]}
        current={lang === "vi" ? "Micrô" : "Microphone"}
      />

      <PageHeader
        kicker={lang === "vi" ? "BÀI KIỂM TRA · ~30 giây" : "TEST · ~30s"}
        title={lang === "vi" ? "Micrô" : "Microphone"}
        subtitle={
          lang === "vi"
            ? "Lấy nền nhiễu trước, rồi đo giọng nói bằng dBFS, SNR, clipping và tỉ lệ hoạt động giọng."
            : "Noise baseline first, then measures speech using dBFS, SNR, clipping, and voice activity."
        }
        right={
          <Badge tone={stage === "live" ? "brand" : "neutral"} leftIcon={<span className={cn("relative inline-block w-2 h-2 rounded-full", stage === "live" ? "bg-brand-600 pulse-dot" : "bg-slate-400")} />}>
            {stage === "live"
              ? lang === "vi" ? "Đang chạy" : "Active"
              : lang === "vi" ? "Chờ cấp quyền" : "Waiting for permission"}
          </Badge>
        }
      />

      <Card className="overflow-hidden shadow-sm">
        {stage === "intro" && (
          <div className="flex flex-col">
            <div className="flex items-start gap-4 p-5 sm:p-6">
              <div className="flex h-11 w-11 shrink-0 items-center justify-center rounded-md border border-border bg-muted text-foreground">
                <Icon.Mic size={20} />
              </div>
              <div className="min-w-0">
                <div className="text-body leading-relaxed text-foreground">
                  {lang === "vi"
                    ? "Khi bắt đầu, giữ im lặng khoảng 2 giây để lấy nền. Sau đó nói bình thường để hệ thống tính SNR tương đối theo chính micro này."
                    : "After starting, stay quiet for about 2 seconds to capture the baseline. Then speak normally so SNR is computed relative to this microphone."}
                </div>
                <div className="mt-3 flex flex-wrap gap-2">
                  <Badge tone="brand" leftIcon={<Icon.Lock size={13} />}>
                    {lang === "vi" ? "Cần quyền micro" : "Needs microphone permission"}
                  </Badge>
                  <Badge tone="neutral" leftIcon={<Icon.Clock size={13} />}>
                    {lang === "vi" ? "~30 giây" : "~30s"}
                  </Badge>
                  <Badge tone="neutral" leftIcon={<Icon.ShieldCheck size={13} />}>
                    {lang === "vi" ? "Riêng tư" : "Private"}
                  </Badge>
                </div>
                {microphones.length > 1 && (
                  <label className="mt-4 block max-w-md">
                    <span className="text-meta uppercase tracking-widest text-[#64748B] dark:text-zinc-500 font-semibold">
                      {lang === "vi" ? "Chọn micro" : "Select microphone"}
                    </span>
                    <select
                      value={selectedMicrophoneId}
                      onChange={(event) => setSelectedMicrophoneId(event.target.value)}
                      className="mt-1 h-10 w-full rounded-lg border border-border bg-white dark:bg-zinc-900 px-3 text-body text-foreground outline-none focus:ring-2 focus:ring-brand-600"
                    >
                      {microphones.map((microphone, index) => (
                        <option key={`${microphone.deviceId}-${index}`} value={microphone.deviceId}>
                          {microphone.label || `${lang === "vi" ? "Micro" : "Microphone"} ${index + 1}`}
                        </option>
                      ))}
                    </select>
                  </label>
                )}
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
              {lang === "vi" ? "Phân tích âm thanh thời gian thực" : "Real-time audio analysis"}
            </h3>
            <div className="mb-3">
              <Badge tone={elapsedSec < 2 ? "warn" : "brand"} leftIcon={<Icon.Info size={13} />}>
                {elapsedSec < 2
                  ? lang === "vi" ? "Đang lấy nền: giữ im lặng" : "Calibrating baseline: stay quiet"
                  : lang === "vi" ? "Hãy nói bình thường" : "Speak normally"}
              </Badge>
            </div>
            <div className="rounded-[12px] border border-[#E2E8F0] dark:border-zinc-800 bg-white dark:bg-zinc-900/50 p-6 shadow-sm">
              <div className="flex items-end justify-center gap-1 h-40">
                {bars.map((h, i) => (
                  <div
                    key={i}
                    className="w-2.5 rounded-sm bg-brand-600 dark:bg-brand-500 transition-all duration-100"
                    style={{ height: `${h}%`, opacity: 0.4 + h / 200 }}
                  />
                ))}
              </div>
              <div className="mt-4 grid grid-cols-3 text-center gap-3">
                <Metric2 label={lang === "vi" ? "RMS hiện tại" : "Current RMS"} value={formatDb(liveMetrics.avgDb)} />
                <Metric2 label={lang === "vi" ? "Đỉnh (max)" : "Peak (max)"} value={formatDb(liveMetrics.peakDb)} />
                <Metric2 label={lang === "vi" ? "Nhiễu nền" : "Noise floor"} value={formatDb(liveMetrics.noiseFloorDb)} />
              </div>
              <div className="mt-3 flex items-center justify-center gap-4 text-meta text-[#94A3B8] dark:text-zinc-600">
                <span>{liveMetrics.sampleRate > 0 ? `${(liveMetrics.sampleRate / 1000).toFixed(1)} kHz` : "—"}</span>
                <span>·</span>
                <span>{liveMetrics.channels > 0 ? (liveMetrics.channels === 1 ? "Mono" : "Stereo") : "—"}</span>
                <span>·</span>
                <span>{elapsedSec.toFixed(1)}s</span>
                <span>·</span>
                <span>dBFS (relative to full scale)</span>
              </div>
              <div className="mt-3 grid grid-cols-2 gap-2 text-meta text-[#64748B] dark:text-zinc-400">
                <div className="rounded-lg border border-zinc-200 bg-zinc-50 px-3 py-2 dark:border-zinc-800 dark:bg-zinc-950/35">
                  <span className="font-semibold text-[#0F172A] dark:text-zinc-200">
                    {lang === "vi" ? "Pha nền" : "Baseline"}
                  </span>
                  <span className="ml-1 tnum">{Math.min(elapsedSec, 2).toFixed(1)}s</span>
                </div>
                <div className="rounded-lg border border-zinc-200 bg-zinc-50 px-3 py-2 dark:border-zinc-800 dark:bg-zinc-950/35">
                  <span className="font-semibold text-[#0F172A] dark:text-zinc-200">
                    {lang === "vi" ? "Pha nói" : "Speech"}
                  </span>
                  <span className="ml-1 tnum">{Math.max(0, elapsedSec - 2).toFixed(1)}s</span>
                </div>
              </div>
              {microphones.length > 1 && (
                <label className="mt-4 mx-auto block max-w-md text-left">
                  <span className="text-meta uppercase tracking-widest text-[#64748B] dark:text-zinc-500 font-semibold">
                    {lang === "vi" ? "Micro đang kiểm tra" : "Microphone under test"}
                  </span>
                  <select
                    value={selectedMicrophoneId}
                    onChange={(event) => setSelectedMicrophoneId(event.target.value)}
                    className="mt-1 h-10 w-full rounded-lg border border-border bg-white dark:bg-zinc-900 px-3 text-body text-foreground outline-none focus:ring-2 focus:ring-brand-600"
                  >
                    {microphones.map((microphone, index) => (
                      <option key={`${microphone.deviceId}-${index}`} value={microphone.deviceId}>
                        {microphone.label || `${lang === "vi" ? "Micro" : "Microphone"} ${index + 1}`}
                      </option>
                    ))}
                  </select>
                </label>
              )}
            </div>

            <div className="mt-8 pt-6 border-t border-[#E2E8F0] dark:border-zinc-800 flex flex-col sm:flex-row gap-3 sm:items-center sm:justify-end">
              <Button variant="outline" leftIcon={<Icon.X size={16} />} onClick={() => finish("failed")}>
                {lang === "vi" ? "Không, có lỗi thu âm" : "No, it's broken"}
              </Button>
              <Button variant="outline" leftIcon={<Icon.ChevronRight size={16} />} onClick={() => finish("untested")}>
                {lang === "vi" ? "Bỏ qua bài này" : "Skip this test"}
              </Button>
              <Button
                variant={canConfirmPass ? "success" : "secondary"}
                disabled={!canConfirmPass}
                leftIcon={<Icon.Check size={16} />}
                onClick={() => finish("passed")}
              >
                {lang === "vi" ? "Mọi thứ ổn" : "All good"}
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

      <PermissionExplainer
        open={showPerm}
        icon={<Icon.Mic size={22} />}
        contextLabel={lang === "vi" ? "Bài kiểm tra micro" : "Microphone test"}
        title={lang === "vi" ? "Chúng tôi cần truy cập micro" : "Microphone access needed"}
        body={
          lang === "vi"
            ? "Để chạy bài kiểm tra này, trình duyệt sẽ hỏi quyền truy cập. Toàn bộ dữ liệu xử lý trực tiếp trên máy hiện tại — không có gì được gửi đi."
            : "To run this test, your browser will ask you to allow access. Everything is processed locally — nothing leaves your device."
        }
        allowLabel={lang === "vi" ? "Cho phép & tiếp tục" : "Allow & continue"}
        cancelLabel={lang === "vi" ? "Huỷ" : "Cancel"}
        onAllow={allowPerm}
        onCancel={cancelPerm}
      />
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
