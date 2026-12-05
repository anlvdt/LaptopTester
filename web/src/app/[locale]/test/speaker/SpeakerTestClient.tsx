"use client";

import React, { useState, useEffect, useRef } from "react";
import { useLocale } from "next-intl";
import { useRouter } from "@/i18n/navigation";
import { Icon } from "@/components/shared/icons";
import { Button, Card, Badge, PageHeader, cn } from "@/components/shared/ui-primitives";
import { HomeBreadcrumb } from "@/components/shared/HomeBreadcrumb";
import { useTestStore } from "@/lib/store/testStore";
import { analyzeSpeakerSession } from "@/lib/browser-tests/speaker/speakerAnalysis";
import { playTone, FREQUENCY_TESTS, type PlayingTone, type ToneChannel } from "@/lib/browser-tests/speaker/toneGenerator";
import { enumerateMediaDevices, type DeviceInventoryItem } from "@/lib/utils/hardwareDetector";

type TestPhase = "channel" | "frequency";

export default function SpeakerTestClient() {
  const router = useRouter();
  const { setTestStatus, completeHardwareTest } = useTestStore();
  const lang = useLocale() === "en" ? "en" as const : "vi" as const;
  const [stage, setStage] = useState<"intro" | "live" | "result">("intro");

  const [testPhase, setTestPhase] = useState<TestPhase>("channel");
  const [playing, setPlaying] = useState<string | null>(null);
  const audioCtxRef = useRef<AudioContext | null>(null);
  const toneRef = useRef<PlayingTone | null>(null);
  const [volume, setVolume] = useState(0.3);
  const [speakerOutputs, setSpeakerOutputs] = useState<DeviceInventoryItem[]>([]);
  const [selectedOutputId, setSelectedOutputId] = useState("");
  const [canSelectOutput] = useState(
    () => typeof AudioContext !== "undefined" && "setSinkId" in AudioContext.prototype
  );

  const [playedChannels, setPlayedChannels] = useState<Set<string>>(new Set());
  const [playedFreqs, setPlayedFreqs] = useState<Set<number>>(new Set());
  const [validationMessage, setValidationMessage] = useState("");

  useEffect(() => {
    enumerateMediaDevices().then((devices) => {
      const outputs = devices.filter((device) => device.kind === "audiooutput");
      setSpeakerOutputs(outputs);
      setSelectedOutputId((current) => current || outputs[0]?.deviceId || "");
    });
  }, []);

  function getAudioCtx(): AudioContext {
    if (!audioCtxRef.current) {
      const AudioCtx = window.AudioContext || (window as unknown as { webkitAudioContext: typeof AudioContext }).webkitAudioContext;
      audioCtxRef.current = new AudioCtx();
    }
    const sinkContext = audioCtxRef.current as AudioContext & { setSinkId?: (sinkId: string) => Promise<void> };
    if (selectedOutputId && sinkContext.setSinkId) {
      sinkContext.setSinkId(selectedOutputId).catch(() => {});
    }
    if (audioCtxRef.current.state === "suspended") {
      audioCtxRef.current.resume();
    }
    return audioCtxRef.current;
  }

  function stopCurrent() {
    if (toneRef.current) {
      toneRef.current.stop();
      toneRef.current = null;
    }
    setPlaying(null);
  }

  function playChannel(ch: ToneChannel) {
    stopCurrent();
    const ctx = getAudioCtx();
    const id = `ch-${ch}`;
    setPlaying(id);
    setPlayedChannels((prev) => new Set([...prev, ch]));
    const tone = playTone(ctx, {
      frequency: 440,
      channel: ch,
      duration: 2200,
      volume,
    });
    toneRef.current = tone;
    setTimeout(() => {
      if (toneRef.current === tone) {
        setPlaying(null);
        toneRef.current = null;
      }
    }, 2300);
  }

  function playFreq(freq: number) {
    stopCurrent();
    const ctx = getAudioCtx();
    const id = `freq-${freq}`;
    setPlaying(id);
    setPlayedFreqs((prev) => new Set([...prev, freq]));
    const tone = playTone(ctx, {
      frequency: freq,
      channel: "both",
      duration: 2600,
      volume,
    });
    toneRef.current = tone;
    setTimeout(() => {
      if (toneRef.current === tone) {
        setPlaying(null);
        toneRef.current = null;
      }
    }, 2700);
  }

  function start() {
    setTestStatus("speaker", "testing");
    setStage("live");
    setTestPhase("channel");
    setPlayedChannels(new Set());
    setPlayedFreqs(new Set());
    setValidationMessage("");
  }

  useEffect(() => {
    const sinkContext = audioCtxRef.current as (AudioContext & { setSinkId?: (sinkId: string) => Promise<void> }) | null;
    if (!selectedOutputId || !sinkContext?.setSinkId) return;
    sinkContext.setSinkId(selectedOutputId).catch(() => {});
  }, [selectedOutputId]);

  function finish(r: "passed" | "failed" | "untested") {
    const channelSequenceComplete =
      playedChannels.has("left") && playedChannels.has("both") && playedChannels.has("right");
    const enoughFrequencies = playedFreqs.size >= 2;
    if (
      r === "passed" &&
      (!channelSequenceComplete || !enoughFrequencies)
    ) {
      setValidationMessage(
        lang === "vi"
          ? "Hãy phát đủ âm trái, giữa, phải và ít nhất 2 tần số trước khi đánh dấu đạt."
          : "Play the left, center, and right sounds plus at least 2 frequencies before marking this as passed."
      );
      return;
    }
    stopCurrent();
    const metrics = analyzeSpeakerSession({
      channelsHeard: r === "passed" ? Array.from(playedChannels) as ("left" | "right" | "both")[] : [],
      frequenciesHeard: r === "passed" ? Array.from(playedFreqs) : [],
      frequenciesTotal: FREQUENCY_TESTS.length,
      cleanSoundConfirmed: r === "passed",
      distortionReported: r === "failed",
      channelMappingConfirmed: r === "passed",
      volumePercent: Math.round(volume * 100),
      outputSelectionAvailable: canSelectOutput,
    });
    completeHardwareTest("speaker",
      r,
      metrics
    );
    router.push("/test/battery");
  }

  useEffect(() => {
    return () => {
      stopCurrent();
      if (audioCtxRef.current) {
        audioCtxRef.current.close();
        audioCtxRef.current = null;
      }
    };
  }, []);

  const channelTests: { ch: ToneChannel; nameVi: string; nameEn: string }[] = [
    { ch: "left", nameVi: "Loa trái", nameEn: "Left channel" },
    { ch: "both", nameVi: "Âm giữa", nameEn: "Center image" },
    { ch: "right", nameVi: "Loa phải", nameEn: "Right channel" },
  ];
  const channelSequenceComplete =
    playedChannels.has("left") && playedChannels.has("both") && playedChannels.has("right");
  const canPass =
    channelSequenceComplete &&
    playedFreqs.size >= 2;

  return (
    <div className="w-full">
      <HomeBreadcrumb
        items={[{ label: lang === "vi" ? "Bài kiểm tra" : "Tests", href: "/test" }]}
        current={lang === "vi" ? "Loa" : "Speaker"}
      />

      <PageHeader
        kicker={lang === "vi" ? "BÀI KIỂM TRA · ~2 phút" : "TEST · ~2 min"}
        title={lang === "vi" ? "Loa" : "Speaker"}
        subtitle={
          lang === "vi"
            ? "Nghe thử âm trái, giữa, phải và nhiều mốc tần số từ 60 Hz đến 16 kHz."
            : "Listen to left, center, and right audio plus selected tones from 60 Hz to 16 kHz."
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
                <Icon.Speaker size={20} />
              </div>
              <div className="min-w-0">
                <div className="text-body leading-relaxed text-foreground">
                  {lang === "vi"
                    ? "Bài kiểm tra gồm âm trái–giữa–phải dài hơn và dải tần từ bass đến treble."
                    : "This test uses longer left–center–right sounds and a frequency range from bass to treble."}
                </div>
                <div className="mt-3 flex flex-wrap gap-2">
                  <Badge tone="neutral" leftIcon={<Icon.Clock size={13} />}>
                    {lang === "vi" ? "~2 phút" : "~2 min"}
                  </Badge>
                  <Badge tone="neutral" leftIcon={<Icon.ShieldCheck size={13} />}>
                    {lang === "vi" ? "Riêng tư" : "Private"}
                  </Badge>
                </div>
                <div className="mt-4 max-w-md">
                  <div className="text-meta uppercase tracking-widest text-[#64748B] dark:text-zinc-500 font-semibold">
                    {lang === "vi" ? "Output âm thanh" : "Audio output"}
                  </div>
                  {canSelectOutput && speakerOutputs.length > 0 ? (
                    <select
                      value={selectedOutputId}
                      onChange={(event) => setSelectedOutputId(event.target.value)}
                      className="mt-1 h-12 w-full rounded-lg border border-border bg-white dark:bg-zinc-900 px-4 text-body text-foreground outline-none focus:ring-2 focus:ring-brand-600"
                    >
                      {speakerOutputs.map((output, index) => (
                        <option key={`${output.deviceId}-${index}`} value={output.deviceId}>
                          {output.label || `${lang === "vi" ? "Loa/output" : "Speaker output"} ${index + 1}`}
                        </option>
                      ))}
                    </select>
                  ) : (
                    <p className="mt-1 text-meta text-muted-foreground">
                      {lang === "vi"
                        ? "Trình duyệt này không cho LaptopTester Web chọn loa/output cụ thể; hãy chọn output trong hệ điều hành."
                        : "This browser does not let LaptopTester Web select a specific speaker output; choose it in the OS instead."}
                    </p>
                  )}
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
            {/* Phase tabs */}
            <div className="flex gap-2 mb-5">
              <button
                onClick={() => { stopCurrent(); setTestPhase("channel"); }}
                className={cn(
                  "min-h-11 rounded-lg px-4 py-2 text-meta font-semibold transition-colors cursor-pointer",
                  testPhase === "channel"
                    ? "bg-brand-600 text-[#052E16]"
                    : "bg-zinc-100 dark:bg-zinc-800 text-[#64748B] dark:text-zinc-400 hover:bg-zinc-200 dark:hover:bg-zinc-700"
                )}
              >
                {lang === "vi" ? "1. Trái · giữa · phải" : "1. Left · center · right"}
                {channelSequenceComplete && <span className="ml-1.5 text-caption">✓</span>}
              </button>
              <button
                onClick={() => { stopCurrent(); setTestPhase("frequency"); }}
                className={cn(
                  "min-h-11 rounded-lg px-4 py-2 text-meta font-semibold transition-colors cursor-pointer",
                  testPhase === "frequency"
                    ? "bg-brand-600 text-[#052E16]"
                    : "bg-zinc-100 dark:bg-zinc-800 text-[#64748B] dark:text-zinc-400 hover:bg-zinc-200 dark:hover:bg-zinc-700"
                )}
              >
                {lang === "vi" ? "2. Dải tần số" : "2. Frequency range"}
                {playedFreqs.size >= 2 && <span className="ml-1.5 text-caption">✓</span>}
              </button>
            </div>

            {/* Volume slider */}
            <div className="grid gap-3 lg:grid-cols-[minmax(0,1fr)_minmax(220px,320px)] lg:items-end mb-5">
              <div className="flex items-center gap-3 px-1">
                <Icon.Speaker size={14} className="text-[#94A3B8]" />
                <input
                  type="range"
                  min={0}
                  max={0.6}
                  step={0.05}
                  value={volume}
                  onChange={(e) => {
                    const v = parseFloat(e.target.value);
                    setVolume(v);
                    if (toneRef.current) toneRef.current.setVolume(v);
                  }}
                  className="h-2.5 flex-1 cursor-pointer accent-brand-600"
                />
                <span className="text-meta text-[#64748B] dark:text-zinc-500 tnum w-10 text-right">{Math.round(volume * 100)}%</span>
              </div>
              {canSelectOutput && speakerOutputs.length > 0 ? (
                <label className="block">
                  <span className="text-meta uppercase tracking-widest text-[#64748B] dark:text-zinc-500 font-semibold">
                    {lang === "vi" ? "Loa/output đang kiểm tra" : "Output under test"}
                  </span>
                  <select
                    value={selectedOutputId}
                    onChange={(event) => setSelectedOutputId(event.target.value)}
                    className="mt-1 h-12 w-full rounded-lg border border-border bg-white dark:bg-zinc-900 px-4 text-body text-foreground outline-none focus:ring-2 focus:ring-brand-600"
                  >
                    {speakerOutputs.map((output, index) => (
                      <option key={`${output.deviceId}-${index}`} value={output.deviceId}>
                        {output.label || `${lang === "vi" ? "Loa/output" : "Speaker output"} ${index + 1}`}
                      </option>
                    ))}
                  </select>
                </label>
              ) : (
                <div className="rounded-lg border border-border bg-muted/30 px-3 py-2 text-meta text-muted-foreground">
                  {lang === "vi" ? "Chọn loa cụ thể: không available trong browser này." : "Specific speaker selection is not available in this browser."}
                </div>
              )}
            </div>

            {testPhase === "channel" && (
              <>
                <h3 className="text-body uppercase tracking-widest text-[#64748B] dark:text-zinc-400 font-semibold mb-3">
                  {lang === "vi" ? "Phát thử theo kênh" : "Channel test"}
                </h3>
                <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
                  {channelTests.map((c) => {
                    const id = `ch-${c.ch}`;
                    const isPlaying = playing === id;
                    const played = playedChannels.has(c.ch);
                    return (
                      <div key={c.ch} className={cn(
                        "flex min-h-56 flex-col items-center justify-center gap-4 rounded-[12px] border bg-white p-6 shadow-sm transition-colors dark:bg-zinc-900/50",
                        played ? "border-[#22C55E]/40 bg-[#F0FDF4] dark:border-emerald-800/40 dark:bg-emerald-950/15" : "border-[#E2E8F0] dark:border-zinc-800"
                      )}>
                        <div
                          className={cn(
                            "w-14 h-14 rounded-full flex items-center justify-center transition-colors shadow-sm border dark:border-zinc-800",
                            isPlaying ? "bg-brand-600 text-[#052E16] border-transparent" : "bg-[#F8FAFC] text-[#1E293B] dark:bg-zinc-850 dark:text-zinc-100 dark:border-zinc-700"
                          )}
                        >
                          <Icon.Speaker size={26} />
                        </div>
                        <div className="text-center">
                          <div className="font-semibold text-[#0F172A] dark:text-zinc-200">{lang === "vi" ? c.nameVi : c.nameEn}</div>
                          <div className="text-meta text-[#64748B] dark:text-zinc-400 mt-0.5">440 Hz · 2.2s</div>
                        </div>
                        <Button
                          variant={isPlaying ? "primary" : "secondary"}
                          leftIcon={isPlaying ? <span className="w-2 h-2 rounded-full bg-white animate-pulse" /> : <Icon.Play size={14} />}
                          onClick={() => playChannel(c.ch)}
                          disabled={isPlaying}
                        >
                          {isPlaying ? (lang === "vi" ? "Đang phát..." : "Playing...") : (lang === "vi" ? "Phát" : "Play")}
                        </Button>
                      </div>
                    );
                  })}
                </div>
              </>
            )}

            {testPhase === "frequency" && (
              <>
                <h3 className="text-body uppercase tracking-widest text-[#64748B] dark:text-zinc-400 font-semibold mb-3">
                  {lang === "vi" ? "Quét dải tần số" : "Frequency sweep"}
                </h3>
                <div className="grid grid-cols-2 sm:grid-cols-3 gap-3">
                  {FREQUENCY_TESTS.map((ft) => {
                    const id = `freq-${ft.freq}`;
                    const isPlaying = playing === id;
                    const played = playedFreqs.has(ft.freq);
                    return (
                      <div
                        key={ft.freq}
                        className={cn(
                          "rounded-[12px] border bg-white dark:bg-zinc-900/50 p-4 text-left transition-all cursor-pointer shadow-sm",
                          isPlaying ? "border-brand-600 bg-brand-50 dark:bg-brand-600/12" : played ? "border-[#22C55E]/40 bg-[#F0FDF4] dark:border-emerald-800/40 dark:bg-emerald-950/15" : "border-[#E2E8F0] dark:border-zinc-800 hover:border-[#94A3B8]",
                          isPlaying && "ring-1 ring-brand-600"
                        )}
                      >
                        <div className="flex items-center justify-between">
                          <div className="text-body font-bold tnum text-[#0F172A] dark:text-zinc-100">{ft.label}</div>
                          {isPlaying ? (
                            <span className="w-2.5 h-2.5 rounded-full bg-brand-600 animate-pulse" />
                          ) : played ? (
                            <Icon.Check size={14} className="text-[#22C55E]" />
                          ) : null}
                        </div>
                        <div className="text-meta text-[#64748B] dark:text-zinc-400 mt-0.5">{lang === "vi" ? ft.descVi : ft.descEn}</div>
                        <div className="mt-3 flex flex-wrap gap-2">
                          <Button size="sm" variant={isPlaying ? "primary" : "secondary"} onClick={() => playFreq(ft.freq)} disabled={isPlaying}>
                            {isPlaying ? (lang === "vi" ? "Đang phát" : "Playing") : (lang === "vi" ? "Phát" : "Play")}
                          </Button>
                        </div>
                      </div>
                    );
                  })}
                </div>
                <p className="mt-4 text-body text-[#64748B] dark:text-zinc-400">
                  {lang === "vi"
                    ? "Thử từng tần số. 60 Hz là bass sâu (có thể khó nghe trên loa laptop nhỏ). 16 kHz chỉ nghe được nếu loa và thính giác tốt."
                    : "Try each frequency. 60 Hz is deep bass (may be inaudible on small laptop speakers). 16 kHz is only audible with good speakers and hearing."}
                </p>
              </>
            )}

            <div className="mt-8 pt-6 border-t border-[#E2E8F0] dark:border-zinc-800 flex flex-col sm:flex-row gap-3 sm:items-center sm:justify-end">
              <Button variant="outline" leftIcon={<Icon.X size={16} />} onClick={() => finish("failed")}>
                {lang === "vi" ? "Không, loa rè/hỏng" : "No, speakers broken"}
              </Button>
              <Button variant="outline" leftIcon={<Icon.ChevronRight size={16} />} onClick={() => finish("untested")}>
                {lang === "vi" ? "Bỏ qua bài này" : "Skip this test"}
              </Button>
              <Button variant="success" leftIcon={<Icon.Check size={16} />} onClick={() => finish("passed")} disabled={!canPass}>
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
    </div>
  );
}
