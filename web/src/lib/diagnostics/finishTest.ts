import type { HardwareTest, TestStatus } from "@/lib/store/testStore";
import type { TestMetricsMap } from "@/lib/types/testMetrics";
import { evaluateObjective, resolveStoredStatus, type ObjectiveEvaluation } from "./autoScoring";

export interface FinishTestResult {
  status: TestStatus;
  objective: ObjectiveEvaluation;
}

export function buildFinishResult(
  testId: HardwareTest,
  userVerdict: "passed" | "failed" | "untested",
  metrics?: TestMetricsMap[HardwareTest]
): FinishTestResult {
  const objective = evaluateObjective(testId, metrics);
  const status = resolveStoredStatus(userVerdict);
  return { status, objective };
}
