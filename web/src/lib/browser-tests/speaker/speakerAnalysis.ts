import type { SpeakerTestMetrics } from "@/lib/types/testMetrics";
import { FREQUENCY_TESTS } from "./toneGenerator";

export function analyzeSpeakerSession(metrics: SpeakerTestMetrics): SpeakerTestMetrics {
  const hasLeft = metrics.channelsHeard.includes("left");
  const hasRight = metrics.channelsHeard.includes("right");
  const hasBoth = metrics.channelsHeard.includes("both");
  const channelScore =
    (hasLeft ? 1 : 0) + (hasRight ? 1 : 0) + (hasBoth ? 0.5 : 0);

  const freqCoveragePercent =
    metrics.frequenciesTotal > 0
      ? Math.round((metrics.frequenciesHeard.length / metrics.frequenciesTotal) * 100)
      : 0;

  const stereoVerified = hasLeft && hasRight;
  const cleanSoundConfirmed = metrics.cleanSoundConfirmed ?? false;
  const channelMappingConfirmed = metrics.channelMappingConfirmed ?? false;

  return {
    ...metrics,
    frequenciesTotal: metrics.frequenciesTotal || FREQUENCY_TESTS.length,
    cleanSoundConfirmed,
    channelMappingConfirmed,
    freqCoveragePercent,
    stereoVerified,
    channelScore: Math.round(channelScore * 10) / 10,
  };
}
