import type { HardwareTest, TestStatus } from "@/lib/store/testStore";

export const MINIMUM_TESTS_FOR_OVERALL_CONCLUSION = 8;

export function countCompletedTests(statuses: Record<HardwareTest, TestStatus>): number {
  return Object.values(statuses).filter(
    (status) => status === "passed" || status === "failed"
  ).length;
}

export function hasSufficientReportCoverage(statuses: Record<HardwareTest, TestStatus>): boolean {
  return countCompletedTests(statuses) >= MINIMUM_TESTS_FOR_OVERALL_CONCLUSION;
}
