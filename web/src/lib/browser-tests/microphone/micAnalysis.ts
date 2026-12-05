import type { MicrophoneTestMetrics } from "@/lib/types/testMetrics";

export interface MicSample {
  peakDbfs: number;
  avgDbfs: number;
  noiseFloorDbfs: number;
  sampleRateHz: number;
  channels: number;
}

/**
 * Heuristic pass/warn/fail from Web Audio dBFS (not calibrated SPL).
 * - signalDetected: user spoke loudly enough above noise floor
 * - clipping risk: peak near 0 dBFS
 */
export function analyzeMicrophoneSample(sample: MicSample): MicrophoneTestMetrics {
  const { peakDbfs, avgDbfs, noiseFloorDbfs, sampleRateHz, channels } = sample;

  // Absolute peak is enough to prove the mic received audio. Requiring
  // peak > floor+12 fails when the user talks during the 2s baseline
  // (floor rises to speech and the 12 dB gap never appears).
  const signalDetected =
    isFinite(peakDbfs) &&
    (peakDbfs > -45 || (isFinite(noiseFloorDbfs) && peakDbfs > noiseFloorDbfs + 8 && peakDbfs > -50));

  const clippingRisk = isFinite(peakDbfs) && peakDbfs > -3;
  const tooQuiet = !signalDetected && isFinite(peakDbfs) && peakDbfs < -50;
  const noisyEnvironment = isFinite(noiseFloorDbfs) && noiseFloorDbfs > -28;

  let autoSuggestion: MicrophoneTestMetrics["autoSuggestion"] = "pass";
  if (tooQuiet) autoSuggestion = "warn";
  else if (clippingRisk) autoSuggestion = "warn";
  else if (noisyEnvironment && !signalDetected) autoSuggestion = "warn";
  else if (!signalDetected) autoSuggestion = "fail";

  return {
    peakDbfs,
    avgDbfs,
    noiseFloorDbfs,
    sampleRateHz,
    channels,
    signalDetected,
    autoSuggestion,
  };
}
