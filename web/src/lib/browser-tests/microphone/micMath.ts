export function computeMicVoiceStats(input: {
  totalFrames: number;
  baselineFrames: number;
  speechVoiceFrames: number;
  voiceRmsFrames: number;
  voiceRmsSum: number;
}): {
  speakingFrames: number;
  speechVoiceRatio: number;
  voiceAvgDb: number;
} {
  const speakingFrames = Math.max(0, input.totalFrames - input.baselineFrames);
  const speechVoiceRatio = speakingFrames > 0
    ? Math.min(1, Math.max(0, input.speechVoiceFrames / speakingFrames))
    : 0;
  const voiceAvgDb = input.voiceRmsFrames > 0
    ? input.voiceRmsSum / input.voiceRmsFrames
    : -Infinity;

  return { speakingFrames, speechVoiceRatio, voiceAvgDb };
}

export function isMicConfirmationReady(metrics: {
  sampleFrames?: number;
  durationSec?: number;
  speakingFrames?: number;
  voiceActivityRatio?: number;
  signalDetected: boolean;
  autoSuggestion: "pass" | "warn" | "fail";
} | undefined): boolean {
  if (!metrics) return false;
  if ((metrics.sampleFrames ?? 0) < 24) return false;
  if ((metrics.durationSec ?? 0) < 3) return false;
  if ((metrics.speakingFrames ?? 0) < 12) return false;
  if ((metrics.voiceActivityRatio ?? 0) < 5) return false;
  return metrics.signalDetected && metrics.autoSuggestion !== "fail";
}
