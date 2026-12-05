/**
 * Semantic entry point for objective-evaluation thresholds.
 *
 * The canonical constants live in autoScoring.ts so Node-based regression
 * scripts can execute that module directly (runtime imports of other TS
 * modules don't resolve outside the bundler). This file re-exports them for
 * UI consumers that prefer the thresholds-named import.
 */
export {
  NETWORK_THRESHOLDS,
  KEYBOARD_THRESHOLDS,
  TOUCHPAD_THRESHOLDS,
  SPEAKER_THRESHOLDS,
  CAMERA_THRESHOLDS,
  MICROPHONE_THRESHOLDS,
  REPORT_PENALTIES,
  scoreTouchpadQuick,
  scoreTouchpadDetailed,
  touchpadQuickConfirmReady,
} from "@/lib/diagnostics/autoScoring";
