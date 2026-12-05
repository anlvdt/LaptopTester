import type { HardwareTest } from "@/lib/store/testStore";

/** Evidence levels per diagnostics-protocol.md */
export type EvidenceLevel = "E0" | "E1" | "E2" | "E3" | "E4";

export function getEvidenceLevelsForTest(testId: HardwareTest): EvidenceLevel[] {
  switch (testId) {
    case "display":
      return ["E1"];
    case "keyboard":
      return ["E2", "E3"];
    case "touchpad":
      return ["E2", "E1"];
    case "camera":
      return ["E2", "E1"];
    case "microphone":
      return ["E2", "E3"];
    case "speaker":
      return ["E1"];
    case "battery":
      return ["E2", "E0"];
    case "network":
      return ["E3"];
    default:
      return ["E1"];
  }
}
