/** Persisted objective readings from each hardware test (sessionStorage via testStore). */

import type { EvidenceLevel } from "@/lib/diagnostics/evidenceLevels";

export interface MetricEvidenceFields {
  evidenceLevels?: EvidenceLevel[];
}

export interface DisplayTestMetrics extends MetricEvidenceFields {
  totalPatterns: number;
  passed: number;
  failed: number;
  skipped: number;
  failedPatternIds: string[];
  inspectedPatternIds?: string[];
  inspectionMethod?: "quick-fullscreen-patterns" | "detailed-patterns";
  pixelScans?: Array<{
    patternId: string;
    suspiciousClusters: number;
    suggestion: "pass" | "warn";
  }>;
}

export interface KeyboardTestMetrics extends MetricEvidenceFields {
  coveragePercent: number;
  keysTested: number;
  keysTotal: number;
  rawKeysTested?: number;
  rawKeysTotal?: number;
  layoutProfile?: "compact" | "tenkeyless" | "full-size";
  optionalGroups?: string[];
  reservedKeyCodes?: string[];
  reservedUntestedKeyCodes?: string[];
  heldKeyCodes: string[];
  missingKeyCodes: string[];
  chatterKeyCodes?: string[];
  maxConcurrentKeys?: number;
  ghostingRisk?: boolean;
}

export interface CameraTestMetrics extends MetricEvidenceFields {
  width: number;
  height: number;
  frameRate: number;
  deviceLabel: string;
  facingMode: string;
  measuredFps?: number;
  settingsFps?: number;
  framesSampled?: number;
  frameSampleDurationMs?: number;
  frameSampleMethod?: "requestVideoFrameCallback" | "video-current-time";
  /** True when almost no frames arrived during the sample window — fail-worthy. */
  frameFrozen?: boolean;
  streamStable?: boolean;
  fpsMismatch?: boolean;
}

export interface MicrophoneTestMetrics extends MetricEvidenceFields {
  peakDbfs: number;
  avgDbfs: number;
  noiseFloorDbfs: number;
  sampleRateHz: number;
  channels: number;
  signalDetected: boolean;
  autoSuggestion: "pass" | "warn" | "fail";
  snrDb?: number;
  voiceActivityRatio?: number;
  clippingEvents?: number;
  sampleFrames?: number;
  baselineFrames?: number;
  speakingFrames?: number;
  durationSec?: number;
  baselineDurationSec?: number;
  speakingDurationSec?: number;
  calibratedFloorDbfs?: number;
}

export interface SpeakerTestMetrics extends MetricEvidenceFields {
  channelsHeard: ("left" | "right" | "both")[];
  frequenciesHeard: number[];
  frequenciesTotal: number;
  cleanSoundConfirmed?: boolean;
  distortionReported?: boolean;
  channelMappingConfirmed?: boolean;
  volumePercent?: number;
  outputSelectionAvailable?: boolean;
  freqCoveragePercent?: number;
  stereoVerified?: boolean;
  channelScore?: number;
}

export interface TouchpadTestMetrics extends MetricEvidenceFields {
  pointerTypes: string[];
  likelyTouchpad: boolean;
  builtInTouchpadConfirmed?: boolean;
  coverageScore?: number;
  testAreaWidthPx?: number;
  testAreaHeightPx?: number;
  leftClicks: number;
  rightClicks: number;
  scrollPixels: number;
  horizontalScrollPixels?: number;
  trailDistancePx: number;
  cornersHit: number;
  touchEvents?: number;
  mouseEvents?: number;
  penEvents?: number;
}

export interface BatteryTestMetrics extends MetricEvidenceFields {
  levelFraction: number;
  charging: boolean;
  chargingTimeSec: number | null;
  dischargingTimeSec: number | null;
  apiSupported: boolean;
  apiSource?: "battery-status-api" | "not-available";
  observedDurationSec?: number;
  sampleCount?: number;
  drainRatePercentPerHour?: number | null;
  levelDeltaPercent?: number;
  manualOsCheckConfirmed?: boolean;
  statusObservedConfirmed?: boolean;
}

export interface NetworkTestMetrics extends MetricEvidenceFields {
  online: boolean;
  httpLatencyMs: number | null;
  pingJitterMs?: number | null;
  pingSamples?: number[];
  pingSampleCount?: number;
  pingSamplesUsed?: number;
  pingSamplesPerEndpoint?: number;
  pingProbeUrls?: string[];
  downloadMbps: number | null;
  downloadSamplesMbps?: number[];
  downloadPayloadBytes?: number[];
  downloadEndpoint?: string;
  downlinkMbps: number | null;
  rttMs: number | null;
  effectiveType: string | null;
  connectionType: string | null;
  quality: "good" | "fair" | "poor" | "offline" | "unknown";
}

export interface TestMetricsMap {
  display?: DisplayTestMetrics;
  keyboard?: KeyboardTestMetrics;
  camera?: CameraTestMetrics;
  microphone?: MicrophoneTestMetrics;
  speaker?: SpeakerTestMetrics;
  touchpad?: TouchpadTestMetrics;
  battery?: BatteryTestMetrics;
  network?: NetworkTestMetrics;
}
