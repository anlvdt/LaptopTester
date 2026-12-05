import assert from "node:assert/strict";
import { resolve } from "node:path";
import { pathToFileURL } from "node:url";

// Server-free regression checks for diagnostic evidence and report wording.
// These target pure modules so the most important screening invariants are
// covered without depending on camera/mic/browser hardware in CI.

const root = process.cwd();
const autoScoringPath = resolve(root, "src/lib/diagnostics/autoScoring.ts");
const reportSummaryPath = resolve(root, "src/lib/report/formatTestSummary.ts");
const reportCoveragePath = resolve(root, "src/lib/report/reportCoverage.ts");
const micMathPath = resolve(root, "src/lib/browser-tests/microphone/micMath.ts");

const {
  evaluateObjective,
  resolveReportStatus,
  scoreTouchpadQuick,
  scoreTouchpadDetailed,
  KEYBOARD_THRESHOLDS,
  TOUCHPAD_THRESHOLDS,
} = await import(pathToFileURL(autoScoringPath).href);
const { formatTestSummary } = await import(pathToFileURL(reportSummaryPath).href);
const { computeMicVoiceStats, isMicConfirmationReady } = await import(pathToFileURL(micMathPath).href);
const {
  countCompletedTests,
  hasSufficientReportCoverage,
} = await import(pathToFileURL(reportCoveragePath).href);

function assertVerdict(testId, metrics, expected, label) {
  const result = evaluateObjective(testId, metrics);
  assert.equal(result.verdict, expected, `${label}: expected ${expected}, got ${result.verdict}`);
  return result;
}

// 1. Stored "passed" rows must still surface objective warnings/failures in reports.
assert.equal(
  resolveReportStatus("passed", { verdict: "warn", reasonsVi: ["x"], reasonsEn: ["x"] }),
  "warn",
  "report status must preserve objective warning despite stored pass",
);
assert.equal(
  resolveReportStatus("passed", { verdict: "fail", reasonsVi: ["x"], reasonsEn: ["x"] }),
  "fail",
  "report status must preserve objective failure despite stored pass",
);
assert.equal(
  resolveReportStatus("failed", { verdict: "pass", reasonsVi: [], reasonsEn: [] }),
  "fail",
  "explicit user failure remains fail",
);

// 2. Quick display needs real visual inspection evidence, not just one click.
const weakQuickDisplay = assertVerdict(
  "display",
  {
    totalPatterns: 7,
    passed: 1,
    failed: 0,
    skipped: 6,
    failedPatternIds: [],
    inspectedPatternIds: ["quick-white"],
    inspectionMethod: "quick-fullscreen-patterns",
  },
  "warn",
  "weak quick display evidence",
);
assert.match(
  weakQuickDisplay.reasonsEn.join(" "),
  /Insufficient Quick Test display inspection evidence/,
  "weak quick display warning should explain missing evidence",
);
assertVerdict(
  "display",
  {
    totalPatterns: 7,
    passed: 3,
    failed: 0,
    skipped: 4,
    failedPatternIds: [],
    inspectedPatternIds: ["quick-white", "quick-black", "quick-gradient"],
    inspectionMethod: "quick-fullscreen-patterns",
  },
  "pass",
  "sufficient quick display evidence",
);
assertVerdict(
  "display",
  {
    totalPatterns: 9,
    passed: 3,
    failed: 0,
    skipped: 6,
    failedPatternIds: [],
    inspectedPatternIds: ["black", "white", "gradient"],
    inspectionMethod: "detailed-patterns",
  },
  "warn",
  "partial detailed display inspection",
);
assertVerdict(
  "display",
  {
    totalPatterns: 9,
    passed: 9,
    failed: 0,
    skipped: 0,
    failedPatternIds: [],
    inspectedPatternIds: ["black", "white", "red", "green", "blue", "gradient", "checker", "calibration", "moving"],
    inspectionMethod: "detailed-patterns",
  },
  "pass",
  "complete detailed display inspection",
);

// 3. Sensitive tests cannot look clean without explicit confirmation.
assertVerdict(
  "battery",
  {
    levelFraction: 0.78,
    charging: false,
    chargingTimeSec: null,
    dischargingTimeSec: null,
    apiSupported: true,
    statusObservedConfirmed: false,
  },
  "warn",
  "battery API state without user confirmation",
);
assertVerdict(
  "battery",
  {
    levelFraction: 0.05,
    charging: false,
    chargingTimeSec: null,
    dischargingTimeSec: null,
    apiSupported: true,
    statusObservedConfirmed: true,
  },
  "pass",
  "a low current charge level is not a battery hardware defect",
);
assertVerdict(
  "speaker",
  {
    channelsHeard: ["left", "right"],
    frequenciesHeard: [440, 880],
    frequenciesTotal: 2,
    channelMappingConfirmed: false,
    cleanSoundConfirmed: true,
    distortionReported: false,
  },
  "warn",
  "speaker without channel-placement confirmation",
);
assertVerdict(
  "microphone",
  {
    peakDbfs: -70,
    avgDbfs: -72,
    noiseFloorDbfs: -74,
    sampleRateHz: 48000,
    channels: 1,
    signalDetected: false,
    autoSuggestion: "fail",
  },
  "fail",
  "microphone with no sufficient signal",
);
assertVerdict(
  "microphone",
  {
    peakDbfs: -12,
    avgDbfs: -30,
    noiseFloorDbfs: -34,
    sampleRateHz: 48000,
    channels: 1,
    signalDetected: true,
    autoSuggestion: "warn",
    snrDb: 4,
    clippingEvents: 8,
  },
  "pass",
  "captured speech plus user confirmation must not become a soft microphone warning",
);
assertVerdict(
  "touchpad",
  {
    pointerTypes: ["mouse"],
    likelyTouchpad: false,
    builtInTouchpadConfirmed: false,
    coverageScore: 32,
    leftClicks: 1,
    rightClicks: 0,
    scrollPixels: 0,
    trailDistancePx: 160,
    cornersHit: 1,
  },
  "fail",
  "touchpad with low coverage",
);

// 4. Report summaries must stay evidence-safe and localized.
assert.match(
  formatTestSummary(
    "battery",
    "passed",
    {
      battery: {
        levelFraction: 0,
        charging: false,
        chargingTimeSec: null,
        dischargingTimeSec: null,
        apiSupported: false,
        manualOsCheckConfirmed: true,
        statusObservedConfirmed: true,
      },
    },
    "vi",
  ),
  /Battery API không khả dụng.*hệ điều hành/,
  "battery summary should preserve OS confirmation when browser API is unavailable",
);
assert.match(
  formatTestSummary(
    "touchpad",
    "passed",
    {
      touchpad: {
        pointerTypes: ["touch"],
        likelyTouchpad: true,
        builtInTouchpadConfirmed: true,
        coverageScore: 82,
        leftClicks: 2,
        rightClicks: 1,
        scrollPixels: 120,
        trailDistancePx: 900,
        cornersHit: 4,
      },
    },
    "en",
  ),
  /Pointer movement, clicks, or scrolling were recorded.*4 corners, scrolled 120px/,
  "English touchpad summary should not leak Vietnamese wording",
);
assert.doesNotMatch(
  formatTestSummary(
    "display",
    "passed",
    {
      display: {
        totalPatterns: 7,
        passed: 3,
        failed: 0,
        skipped: 4,
        failedPatternIds: [],
        inspectedPatternIds: ["quick-white", "quick-black", "quick-gradient"],
        inspectionMethod: "quick-fullscreen-patterns",
        pixelScans: [{ patternId: "white", suspiciousClusters: 2, suggestion: "warn" }],
      },
    },
    "en",
  ),
  /physical scan|certified|guaranteed/i,
  "display summary with canvas pixelScans must not imply physical-panel certification",
);

assertVerdict(
  "network",
  {
    online: true,
    httpLatencyMs: 320,
    pingJitterMs: 12,
    pingSampleCount: 6,
    downloadMbps: 18,
    downlinkMbps: null,
    rttMs: null,
    effectiveType: null,
    connectionType: null,
    quality: "poor",
  },
  "fail",
  "poor network quality with high HTTP latency",
);
assertVerdict(
  "network",
  {
    online: true,
    httpLatencyMs: null,
    downloadMbps: null,
    downlinkMbps: null,
    rttMs: null,
    effectiveType: null,
    connectionType: null,
    quality: "unknown",
  },
  "warn",
  "online state without completed network measurements",
);

// 5. HTTP delay variation must compare repeated requests to the same endpoint,
// not ordinary differences between several probe servers.
function median(values) {
  if (values.length === 0) return null;
  const sorted = [...values].sort((a, b) => a - b);
  const mid = Math.floor(sorted.length / 2);
  return sorted.length % 2 === 0
    ? Math.round((sorted[mid - 1] + sorted[mid]) / 2)
    : Math.round(sorted[mid]);
}
function estimateHttpDelayVariation(samplesByEndpoint) {
  const variations = samplesByEndpoint
    .map((samples) => {
      if (samples.length < 2) return null;
      const deltas = [];
      for (let i = 1; i < samples.length; i++) deltas.push(Math.abs(samples[i] - samples[i - 1]));
      return median(deltas);
    })
    .filter((value) => value !== null);
  return median(variations);
}
assert.equal(
  estimateHttpDelayVariation([[42], [190], [860]]),
  null,
  "single samples from different endpoints must not be presented as delay variation",
);
assert.equal(
  estimateHttpDelayVariation([[40, 48, 44], [160, 166, 162]]),
  6,
  "delay variation should be the median of within-endpoint variation",
);

// 5b. Camera instability: a fully frozen stream fails; slow-but-flowing
// frames in low light only warn (2026-08-16 algorithm fix).
assertVerdict(
  "camera",
  {
    width: 1280,
    height: 720,
    frameRate: 30,
    deviceLabel: "cam",
    facingMode: "user",
    measuredFps: 0,
    settingsFps: 30,
    framesSampled: 1,
    frameFrozen: true,
    streamStable: false,
    fpsMismatch: true,
  },
  "fail",
  "frozen camera stream must fail",
);
assertVerdict(
  "camera",
  {
    width: 1280,
    height: 720,
    frameRate: 30,
    deviceLabel: "cam",
    facingMode: "user",
    measuredFps: 3,
    settingsFps: 30,
    framesSampled: 6,
    frameFrozen: false,
    streamStable: false,
    fpsMismatch: true,
  },
  "warn",
  "low-FPS-but-flowing camera stream must only warn",
);

// 5c. Keyboard hold/chatter/ghosting heuristics stay informational. System
// shortcuts can swallow keyup, so they must not override a normal confirmation.
const baseKeyboard = {
  coveragePercent: 100,
  keysTested: 60,
  keysTotal: 60,
  heldKeyCodes: [],
  missingKeyCodes: [],
  chatterKeyCodes: [],
  maxConcurrentKeys: 6,
};
assertVerdict("keyboard", { ...baseKeyboard }, "pass", "6-key rollover chord must not flag ghosting");
assert.equal(
  evaluateObjective("keyboard", { ...baseKeyboard, maxConcurrentKeys: 9, ghostingRisk: true }).verdict,
  "pass",
  "ghosting heuristic must remain informational after normal confirmation",
);
assert.equal(
  evaluateObjective("keyboard", { ...baseKeyboard, coveragePercent: 40, keysTested: 24 }).verdict,
  "warn",
  "40% quick keyboard coverage must not pass",
);
assert.equal(KEYBOARD_THRESHOLDS.quickMinCoveragePercent, 60, "quick keyboard pass floor must stay at 60%");

// 5d. Quick speaker covers left, center, and right with two audible tones.
assertVerdict(
  "speaker",
  {
    channelsHeard: ["left", "both", "right"],
    frequenciesHeard: [440, 880],
    frequenciesTotal: 2,
    channelMappingConfirmed: true,
    cleanSoundConfirmed: true,
    distortionReported: false,
    stereoVerified: true,
  },
  "pass",
  "left-center-right Quick speaker sequence",
);

// 5e. Touchpad quick/detailed share the same scroll floor.
assert.equal(
  scoreTouchpadDetailed({
    cornersHit: 4,
    leftClicks: 1,
    rightClicks: 1,
    scrollPixels: TOUCHPAD_THRESHOLDS.scrollMinPx + 1,
    trailNormalized: 1,
  }),
  100,
  "detailed touchpad must credit scroll at the shared scrollMinPx floor",
);
assert.equal(
  scoreTouchpadQuick({
    cornersHit: 4,
    leftClicks: 1,
    rightClicks: 1,
    scrollPixels: TOUCHPAD_THRESHOLDS.scrollMinPx + 1,
  }),
  100,
  "quick touchpad must credit scroll at the shared scrollMinPx floor",
);

// 5f. Microphone voice math uses only post-baseline voice frames and only
// RMS-qualified frames for the average.
const micStats = computeMicVoiceStats({
  totalFrames: 160,
  baselineFrames: 120,
  speechVoiceFrames: 20,
  voiceRmsFrames: 10,
  voiceRmsSum: -300,
});
assert.equal(micStats.speakingFrames, 40, "speaking frames must exclude baseline frames");
assert.equal(micStats.speechVoiceRatio, 0.5, "speech activity must use post-baseline voice frames");
assert.equal(micStats.voiceAvgDb, -30, "voice RMS average must divide by RMS-qualified frames");
assert.equal(
  computeMicVoiceStats({
    totalFrames: 100,
    baselineFrames: 80,
    speechVoiceFrames: 30,
    voiceRmsFrames: 1,
    voiceRmsSum: -35,
  }).speechVoiceRatio,
  1,
  "voice activity ratio must never exceed 100%",
);
assert.equal(
  isMicConfirmationReady({
    sampleFrames: 120,
    durationSec: 2.2,
    speakingFrames: 0,
    voiceActivityRatio: 0,
    signalDetected: true,
    autoSuggestion: "pass",
  }),
  false,
  "a transient detected during the baseline must not unlock microphone pass",
);
assert.equal(
  isMicConfirmationReady({
    sampleFrames: 180,
    durationSec: 3.5,
    speakingFrames: 60,
    voiceActivityRatio: 25,
    signalDetected: true,
    autoSuggestion: "pass",
  }),
  true,
  "sustained post-baseline speech should unlock microphone pass",
);

// 5g. Missing metrics must warn, never pass (fail-closed default).
assert.equal(
  evaluateObjective("battery", undefined).verdict,
  "warn",
  "missing metrics must warn, not pass",
);

// 5e. Elevated latency alone must stay a warn (severity is structural).
const elevatedLatency = evaluateObjective("network", {
  online: true,
  httpLatencyMs: 130,
  pingJitterMs: 20,
  pingSampleCount: 9,
  downloadMbps: 40,
  downlinkMbps: null,
  rttMs: null,
  effectiveType: null,
  connectionType: null,
  quality: "fair",
});
assert.equal(elevatedLatency.verdict, "warn", "elevated latency alone must stay a warn");

// 6. An all-skipped session is empty data, not a sample report. Overall
// conclusions require enough completed checks to be meaningful.
const emptyStatuses = {
  display: "untested",
  keyboard: "untested",
  camera: "untested",
  microphone: "untested",
  speaker: "untested",
  touchpad: "untested",
  battery: "untested",
  network: "untested",
};
assert.equal(countCompletedTests(emptyStatuses), 0, "skipped/untested rows must not count as completed");
assert.equal(hasSufficientReportCoverage(emptyStatuses), false, "an empty session cannot have an overall conclusion");
const partialStatuses = { ...emptyStatuses, display: "passed", keyboard: "failed" };
assert.equal(hasSufficientReportCoverage(partialStatuses), false, "two checks are insufficient for an overall conclusion");
assert.equal(
  hasSufficientReportCoverage({ ...partialStatuses, battery: "passed" }),
  false,
  "three completed checks must not unlock an overall conclusion",
);
assert.equal(
  hasSufficientReportCoverage({
    display: "passed",
    keyboard: "passed",
    camera: "passed",
    microphone: "passed",
    speaker: "passed",
    touchpad: "passed",
    battery: "passed",
    network: "passed",
  }),
  true,
  "all eight completed checks unlock an overall conclusion",
);

console.log("Diagnostics regression checks passed (scoring + report summaries).");
