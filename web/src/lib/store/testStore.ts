import { create } from "zustand";
import { persist, createJSONStorage } from "zustand/middleware";
import type { TestMetricsMap } from "@/lib/types/testMetrics";
import type { ObjectiveEvaluation } from "@/lib/diagnostics/autoScoring";
import { buildFinishResult } from "@/lib/diagnostics/finishTest";
import { getEvidenceLevelsForTest } from "@/lib/diagnostics/evidenceLevels";
import { playDiagnosticSound } from "@/lib/utils/diagnosticSound";

export type HardwareTest =
  | "display"
  | "keyboard"
  | "camera"
  | "microphone"
  | "speaker"
  | "touchpad"
  | "battery"
  | "network";
export type TestKey = HardwareTest;
export type TestStatus = "untested" | "testing" | "passed" | "failed";

type SessionBlob = {
  statuses: Record<HardwareTest, TestStatus>;
  metrics: TestMetricsMap;
  objectives: Partial<Record<HardwareTest, ObjectiveEvaluation>>;
};

interface TestState {
  sessionType: "quick" | "detailed" | null;
  sessions: {
    quick: SessionBlob;
    detailed: SessionBlob;
  };
  statuses: Record<HardwareTest, TestStatus>;
  metrics: TestMetricsMap;
  objectives: Partial<Record<HardwareTest, ObjectiveEvaluation>>;
  setSessionType: (type: "quick" | "detailed" | null) => void;
  setTestStatus: (key: HardwareTest, status: TestStatus) => void;
  setTestMetrics: (key: HardwareTest, data: TestMetricsMap[HardwareTest]) => void;
  setObjective: (key: HardwareTest, evaluation: ObjectiveEvaluation) => void;
  completeHardwareTest: (
    testId: HardwareTest,
    userVerdict: "passed" | "failed" | "untested",
    metrics?: TestMetricsMap[HardwareTest]
  ) => ReturnType<typeof buildFinishResult>;
  resetAll: () => void;
}

const initialStatuses = (): Record<HardwareTest, TestStatus> => ({
  display: "untested",
  keyboard: "untested",
  camera: "untested",
  microphone: "untested",
  speaker: "untested",
  touchpad: "untested",
  battery: "untested",
  network: "untested",
});

const emptySession = (): SessionBlob => ({
  statuses: initialStatuses(),
  metrics: {},
  objectives: {},
});

function migrateNetworkMetrics(metrics: TestMetricsMap): TestMetricsMap {
  const network = metrics.network;
  if (!network) return metrics;
  const legacy = network as TestMetricsMap["network"] & { pingMs?: number | null };
  if (legacy.pingMs !== undefined && legacy.httpLatencyMs === undefined) {
    return {
      ...metrics,
      network: {
        ...network,
        httpLatencyMs: legacy.pingMs,
      },
    };
  }
  return metrics;
}

function migrateSessionBlob(blob: SessionBlob | undefined): SessionBlob {
  if (!blob) return emptySession();
  return {
    statuses: { ...initialStatuses(), ...blob.statuses },
    metrics: migrateNetworkMetrics(blob.metrics ?? {}),
    objectives: blob.objectives ?? {},
  };
}

function syncActiveSession(state: TestState): TestState["sessions"] {
  if (!state.sessionType) return state.sessions;
  return {
    ...state.sessions,
    [state.sessionType]: {
      statuses: state.statuses,
      metrics: state.metrics,
      objectives: state.objectives,
    },
  };
}

function applySession(state: TestState, blob: SessionBlob): Pick<TestState, "statuses" | "metrics" | "objectives"> {
  const migrated = migrateSessionBlob(blob);
  return {
    statuses: migrated.statuses,
    metrics: migrated.metrics,
    objectives: migrated.objectives,
  };
}

export const useTestStore = create<TestState>()(
  persist(
    (set) => ({
      sessionType: null,
      sessions: {
        quick: emptySession(),
        detailed: emptySession(),
      },
      ...applySession({ sessionType: null, sessions: { quick: emptySession(), detailed: emptySession() } } as TestState, emptySession()),
      setSessionType: (sessionType) =>
        set((state) => {
          const sessions = syncActiveSession(state);
          if (!sessionType) {
            return { sessionType: null, sessions };
          }
          return {
            sessionType,
            sessions,
            ...applySession(state, sessions[sessionType]),
          };
        }),
      setTestStatus: (key, status) => {
        if (status === "passed" || status === "failed") {
          playDiagnosticSound(status);
        }
        set((state) => {
          const next: TestState = {
            ...state,
            statuses: { ...state.statuses, [key]: status },
          };
          return { ...next, sessions: syncActiveSession(next) };
        });
      },
      setTestMetrics: (key, data) =>
        set((state) => {
          const next: TestState = {
            ...state,
            metrics: { ...state.metrics, [key]: data } as TestMetricsMap,
          };
          return { ...next, sessions: syncActiveSession(next) };
        }),
      setObjective: (key, evaluation) =>
        set((state) => {
          const next: TestState = {
            ...state,
            objectives: { ...state.objectives, [key]: evaluation },
          };
          return { ...next, sessions: syncActiveSession(next) };
        }),
      completeHardwareTest: (testId, userVerdict, metrics) => {
        const result = buildFinishResult(testId, userVerdict, metrics);
        const enrichedMetrics = metrics
          ? ({
              ...metrics,
              evidenceLevels: getEvidenceLevelsForTest(testId),
            } as TestMetricsMap[HardwareTest])
          : undefined;
        if (result.status === "passed" || result.status === "failed") {
          playDiagnosticSound(result.status);
        }
        set((state) => {
          const next: TestState = {
            ...state,
            statuses: { ...state.statuses, [testId]: result.status },
            metrics: enrichedMetrics
              ? ({ ...state.metrics, [testId]: enrichedMetrics } as TestMetricsMap)
              : state.metrics,
            objectives: { ...state.objectives, [testId]: result.objective },
          };
          return { ...next, sessions: syncActiveSession(next) };
        });
        return result;
      },
      resetAll: () =>
        set((state) => {
          const cleared = emptySession();
          const sessions =
            state.sessionType === "quick" || state.sessionType === "detailed"
              ? { ...state.sessions, [state.sessionType]: cleared }
              : state.sessions;
          return {
            sessions,
            statuses: cleared.statuses,
            metrics: cleared.metrics,
            objectives: cleared.objectives,
          };
        }),
    }),
    {
      name: "laptopia-test-storage",
      storage: createJSONStorage(() => sessionStorage),
      version: 5,
      migrate: (persisted) => {
        const p = persisted as Partial<TestState> & {
          statuses?: Record<string, TestStatus>;
          metrics?: TestMetricsMap;
          objectives?: Partial<Record<HardwareTest, ObjectiveEvaluation>>;
          sessions?: { quick?: SessionBlob; detailed?: SessionBlob };
        };

        if (p.sessions?.quick || p.sessions?.detailed) {
          return {
            sessionType: p.sessionType ?? null,
            sessions: {
              quick: migrateSessionBlob(p.sessions.quick),
              detailed: migrateSessionBlob(p.sessions.detailed),
            },
            ...applySession(
              { sessionType: p.sessionType ?? null } as TestState,
              migrateSessionBlob(
                p.sessionType === "quick"
                  ? p.sessions.quick
                  : p.sessionType === "detailed"
                    ? p.sessions.detailed
                    : p.sessions.detailed ?? p.sessions.quick
              )
            ),
          };
        }

        const legacyDetailed = migrateSessionBlob({
          statuses: { ...initialStatuses(), ...(p.statuses ?? {}) } as Record<HardwareTest, TestStatus>,
          metrics: migrateNetworkMetrics(p.metrics ?? {}),
          objectives: p.objectives ?? {},
        });

        return {
          sessionType: p.sessionType ?? null,
          sessions: {
            quick: emptySession(),
            detailed: legacyDetailed,
          },
          ...applySession({ sessionType: p.sessionType ?? null } as TestState, legacyDetailed),
        };
      },
    }
  )
);
