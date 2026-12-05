import type { MicrophoneTestMetrics } from "@/lib/types/testMetrics";
import { analyzeMicrophoneSample, type MicSample } from "./micAnalysis";
import { computeMicVoiceStats, isMicConfirmationReady } from "./micMath";

export interface MicAccumulator {
  startedAtMs: number;
  baselineFrames: number;
  peakDb: number;
  rmsSum: number;
  rmsCount: number;
  calibrationSamples: number[];
  noiseSamples: number[];
  voiceFrames: number;
  speechVoiceFrames: number;
  voiceRmsFrames: number;
  voiceRmsSum: number;
  clipFrames: number;
  totalFrames: number;
  /** Cached noise floor (dBFS) + the frame index it was last recomputed at. */
  cachedFloor: number;
  floorComputedAt: number;
}

/** Chrome/Safari often start AudioContext as suspended after async getUserMedia. */
export async function resumeAudioContext(ctx: AudioContext): Promise<void> {
  if (ctx.state === "suspended") {
    try {
      await ctx.resume();
    } catch {
      /* user gesture may have expired — analyser will stay silent */
    }
  }
}

export function createMicAccumulator(): MicAccumulator {
  return {
    startedAtMs: Date.now(),
    baselineFrames: 0,
    peakDb: -Infinity,
    rmsSum: 0,
    rmsCount: 0,
    calibrationSamples: [],
    noiseSamples: [],
    voiceFrames: 0,
    speechVoiceFrames: 0,
    voiceRmsFrames: 0,
    voiceRmsSum: 0,
    clipFrames: 0,
    totalFrames: 0,
    cachedFloor: -Infinity,
    floorComputedAt: -Infinity,
  };
}

/** 10th-percentile of the rolling RMS window — a cheap noise-floor proxy. */
function percentileFloor(samples: number[]): number {
  if (samples.length === 0) return -Infinity;
  const sorted = [...samples].sort((a, b) => a - b);
  return sorted.length > 8 ? sorted[Math.floor(sorted.length * 0.1)] : sorted[0];
}

const FLOOR_REFRESH_FRAMES = 10;

/** Call each animation frame with current dBFS readings */
export function pushMicFrame(acc: MicAccumulator, rmsDb: number, peakDb: number, calibrating = false): void {
  if (!isFinite(rmsDb)) return;
  if (acc.totalFrames === 0) acc.startedAtMs = Date.now();
  acc.totalFrames++;
  acc.rmsSum += rmsDb;
  acc.rmsCount++;
  if (isFinite(peakDb) && peakDb > acc.peakDb) acc.peakDb = peakDb;

  if (calibrating) {
    acc.baselineFrames++;
    acc.calibrationSamples.push(rmsDb);
    if (acc.calibrationSamples.length > 180) acc.calibrationSamples.shift();
  }

  const noiseSource = acc.calibrationSamples.length >= 12 ? acc.calibrationSamples : acc.noiseSamples;
  acc.noiseSamples.push(rmsDb);
  if (acc.noiseSamples.length > 120) acc.noiseSamples.shift();

  // Sorting every frame (~60 fps) was wasteful; the floor moves slowly, so
  // recompute it at most every FLOOR_REFRESH_FRAMES frames and cache it.
  if (
    !isFinite(acc.cachedFloor) ||
    acc.totalFrames - acc.floorComputedAt >= FLOOR_REFRESH_FRAMES
  ) {
    acc.cachedFloor = percentileFloor(noiseSource);
    acc.floorComputedAt = acc.totalFrames;
  }
  const floor = isFinite(acc.cachedFloor) ? acc.cachedFloor : rmsDb;

  // Count speech in the baseline window too — people usually talk as soon as
  // the meter appears, before the 2s calibration ends. Peak catches plosives
  // that RMS at laptop distance often misses.
  const rmsVoice = rmsDb > floor + 6 && rmsDb > -50;
  const peakVoice = isFinite(peakDb) && (peakDb > -45 || (peakDb > floor + 8 && peakDb > -50));
  if (rmsVoice || peakVoice) {
    acc.voiceFrames++;
    if (!calibrating) acc.speechVoiceFrames++;
    if (rmsVoice) {
      acc.voiceRmsFrames++;
      acc.voiceRmsSum += rmsDb;
    }
  }
  if (isFinite(peakDb) && peakDb > -2) acc.clipFrames++;
}

export function finalizeMicSession(
  acc: MicAccumulator,
  sampleRateHz: number,
  channels: number
): MicrophoneTestMetrics {
  const avgDb =
    acc.rmsCount > 0 ? Math.round((acc.rmsSum / acc.rmsCount) * 10) / 10 : -Infinity;
  const floorSamples = acc.calibrationSamples.length >= 12 ? acc.calibrationSamples : acc.noiseSamples;
  const sorted = [...floorSamples].sort((a, b) => a - b);
  const noiseFloorDb =
    sorted.length > 0
      ? Math.round(sorted[Math.floor(sorted.length * 0.15)] * 10) / 10
      : -Infinity;

  const sample: MicSample = {
    peakDbfs: isFinite(acc.peakDb) ? Math.round(acc.peakDb * 10) / 10 : -Infinity,
    avgDbfs: avgDb,
    noiseFloorDbfs: noiseFloorDb,
    sampleRateHz,
    channels,
  };

  const base = analyzeMicrophoneSample(sample);
  const { speakingFrames, speechVoiceRatio, voiceAvgDb } = computeMicVoiceStats(acc);
  const heardSpeech =
    acc.voiceFrames >= 8 ||
    base.signalDetected ||
    (isFinite(acc.peakDb) && acc.peakDb > -45);
  const durationSec = Math.round(((Date.now() - acc.startedAtMs) / 1000) * 10) / 10;
  const baselineDurationSec =
    acc.totalFrames > 0 ? Math.round((durationSec * (acc.baselineFrames / acc.totalFrames)) * 10) / 10 : 0;
  const speakingDurationSec = Math.max(0, Math.round((durationSec - baselineDurationSec) * 10) / 10);

  // RMS-based SNR: average level of voice frames minus the noise floor.
  // Previously this was peak-minus-floor, which overstates SNR because a
  // single transient peak isn't representative of sustained signal level.
  const snrDb =
    isFinite(voiceAvgDb) && isFinite(noiseFloorDb)
      ? Math.round((voiceAvgDb - noiseFloorDb) * 10) / 10
      : isFinite(base.peakDbfs) && isFinite(noiseFloorDb)
      ? Math.round((base.peakDbfs - noiseFloorDb) * 10) / 10
      : 0;

  let autoSuggestion = base.autoSuggestion;
  if (!heardSpeech) {
    // Still waiting for speech — fail keeps the confirm control dim, but this
    // must not fire after a short pause if the user already spoke.
    autoSuggestion = "fail";
  } else if (speechVoiceRatio < 0.05 && acc.speechVoiceFrames < 15 && speakingFrames > 120) {
    autoSuggestion = "fail";
  } else if (acc.clipFrames > 5) autoSuggestion = "warn";
  else if (snrDb < 10 && heardSpeech) autoSuggestion = "warn";

  return {
    ...base,
    signalDetected: heardSpeech,
    autoSuggestion,
    snrDb,
    voiceActivityRatio: Math.round(speechVoiceRatio * 100),
    clippingEvents: acc.clipFrames,
    sampleFrames: acc.totalFrames,
    baselineFrames: acc.baselineFrames,
    speakingFrames,
    durationSec,
    baselineDurationSec,
    speakingDurationSec,
    calibratedFloorDbfs: noiseFloorDb,
  };
}

/** True when the browser has heard enough audio to let the user confirm. */
export function micConfirmReady(m: MicrophoneTestMetrics | undefined): boolean {
  return isMicConfirmationReady(m);
}
