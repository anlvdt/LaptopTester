import type { KeyboardTestMetrics } from "@/lib/types/testMetrics";
import { KEYBOARD_THRESHOLDS } from "@/lib/diagnostics/autoScoring";

export interface KeyboardSession {
  downTimes: Map<string, number[]>;
  maxConcurrent: number;
  currentDown: Set<string>;
}

export function createKeyboardSession(): KeyboardSession {
  return { downTimes: new Map(), maxConcurrent: 0, currentDown: new Set() };
}

export function recordKeyDown(session: KeyboardSession, code: string, at = Date.now()): void {
  const list = session.downTimes.get(code) ?? [];
  list.push(at);
  session.downTimes.set(code, list);
  session.currentDown.add(code);
  session.maxConcurrent = Math.max(session.maxConcurrent, session.currentDown.size);
}

export function recordKeyUp(session: KeyboardSession, code: string): void {
  session.currentDown.delete(code);
}

/**
 * Drop all "currently held" keys — call on window blur / tab hide.
 * The OS (Win key, Cmd-Tab, Alt-Tab, browser shortcuts) can swallow the
 * keyup event entirely; without this, stuck keys inflate maxConcurrent for
 * the rest of the session and poison the ghosting heuristic.
 */
export function clearPressedKeys(session: KeyboardSession): void {
  session.currentDown.clear();
}

const CHATTER_WINDOW_MS = 450;
const CHATTER_MIN_PRESSES = 4;

export function finalizeKeyboardMetrics(
  session: KeyboardSession,
  visibleCodes: string[],
  heldKeyCodes: string[],
  reservedKeyCodes: string[] = []
): KeyboardTestMetrics {
  const tested = new Set<string>();
  for (const [code, times] of session.downTimes) {
    if (times.length > 0) tested.add(code);
  }
  for (const code of heldKeyCodes) tested.add(code);

  const reserved = new Set(reservedKeyCodes);
  const scorableCodes = visibleCodes.filter((code) => !reserved.has(code) || tested.has(code));
  const missingScorable = scorableCodes.filter((c) => !tested.has(c));
  const reservedUntested = visibleCodes.filter((code) => reserved.has(code) && !tested.has(code));
  const chatterKeyCodes: string[] = [];
  for (const [code, times] of session.downTimes) {
    if (times.length < CHATTER_MIN_PRESSES) continue;
    const sorted = [...times].sort((a, b) => a - b);
    for (let i = 0; i <= sorted.length - CHATTER_MIN_PRESSES; i += 1) {
      const windowStart = sorted[i];
      const windowEnd = sorted[i + CHATTER_MIN_PRESSES - 1];
      if (windowEnd - windowStart <= CHATTER_WINDOW_MS) {
        chatterKeyCodes.push(code);
        break;
      }
    }
  }

  const rawKeysTested = tested.size;
  const rawKeysTotal = visibleCodes.length;
  const keysTested = scorableCodes.filter((code) => tested.has(code)).length;
  const keysTotal = scorableCodes.length;

  return {
    coveragePercent: keysTotal > 0 ? Math.round((keysTested / keysTotal) * 100) : 0,
    keysTested,
    keysTotal,
    rawKeysTested,
    rawKeysTotal,
    reservedKeyCodes: reservedKeyCodes.filter((code) => visibleCodes.includes(code)),
    reservedUntestedKeyCodes: reservedUntested.slice(0, 12),
    heldKeyCodes,
    missingKeyCodes: missingScorable.slice(0, 12),
    chatterKeyCodes: chatterKeyCodes.slice(0, 8),
    maxConcurrentKeys: session.maxConcurrent,
    ghostingRisk: session.maxConcurrent >= KEYBOARD_THRESHOLDS.ghostingConcurrentKeys,
  };
}
