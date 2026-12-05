export interface KeyDef {
  code: string;         // KeyboardEvent.code
  label: string;        // Display label
  labelAlt?: string;    // Shift label
  width?: number;       // Relative width multiplier (default 1)
  height?: number;      // Relative height multiplier (default 1) — for tall numpad keys
  invisible?: boolean;  // Placeholder slot (renders empty, not tracked)
}

export type KeyRow = KeyDef[];

// Main QWERTY block — 100% ANSI
export const KEYBOARD_LAYOUT: KeyRow[] = [
  // Row 0: Function row
  [
    { code: "Escape", label: "Esc" },
    { code: "F1", label: "F1" },
    { code: "F2", label: "F2" },
    { code: "F3", label: "F3" },
    { code: "F4", label: "F4" },
    { code: "F5", label: "F5" },
    { code: "F6", label: "F6" },
    { code: "F7", label: "F7" },
    { code: "F8", label: "F8" },
    { code: "F9", label: "F9" },
    { code: "F10", label: "F10" },
    { code: "F11", label: "F11" },
    { code: "F12", label: "F12" },
  ],
  // Row 1: Number row
  [
    { code: "Backquote", label: "`", labelAlt: "~" },
    { code: "Digit1", label: "1", labelAlt: "!" },
    { code: "Digit2", label: "2", labelAlt: "@" },
    { code: "Digit3", label: "3", labelAlt: "#" },
    { code: "Digit4", label: "4", labelAlt: "$" },
    { code: "Digit5", label: "5", labelAlt: "%" },
    { code: "Digit6", label: "6", labelAlt: "^" },
    { code: "Digit7", label: "7", labelAlt: "&" },
    { code: "Digit8", label: "8", labelAlt: "*" },
    { code: "Digit9", label: "9", labelAlt: "(" },
    { code: "Digit0", label: "0", labelAlt: ")" },
    { code: "Minus", label: "-", labelAlt: "_" },
    { code: "Equal", label: "=", labelAlt: "+" },
    { code: "Backspace", label: "⌫", width: 2 },
  ],
  // Row 2: QWERTY
  [
    { code: "Tab", label: "Tab", width: 1.5 },
    { code: "KeyQ", label: "Q" },
    { code: "KeyW", label: "W" },
    { code: "KeyE", label: "E" },
    { code: "KeyR", label: "R" },
    { code: "KeyT", label: "T" },
    { code: "KeyY", label: "Y" },
    { code: "KeyU", label: "U" },
    { code: "KeyI", label: "I" },
    { code: "KeyO", label: "O" },
    { code: "KeyP", label: "P" },
    { code: "BracketLeft", label: "[", labelAlt: "{" },
    { code: "BracketRight", label: "]", labelAlt: "}" },
    { code: "Backslash", label: "\\", labelAlt: "|", width: 1.5 },
  ],
  // Row 3: ASDF
  [
    { code: "CapsLock", label: "Caps", width: 1.75 },
    { code: "KeyA", label: "A" },
    { code: "KeyS", label: "S" },
    { code: "KeyD", label: "D" },
    { code: "KeyF", label: "F" },
    { code: "KeyG", label: "G" },
    { code: "KeyH", label: "H" },
    { code: "KeyJ", label: "J" },
    { code: "KeyK", label: "K" },
    { code: "KeyL", label: "L" },
    { code: "Semicolon", label: ";", labelAlt: ":" },
    { code: "Quote", label: "'", labelAlt: "\"" },
    { code: "Enter", label: "Enter", width: 2.25 },
  ],
  // Row 4: ZXCV
  [
    { code: "ShiftLeft", label: "Shift", width: 2.25 },
    { code: "KeyZ", label: "Z" },
    { code: "KeyX", label: "X" },
    { code: "KeyC", label: "C" },
    { code: "KeyV", label: "V" },
    { code: "KeyB", label: "B" },
    { code: "KeyN", label: "N" },
    { code: "KeyM", label: "M" },
    { code: "Comma", label: ",", labelAlt: "<" },
    { code: "Period", label: ".", labelAlt: ">" },
    { code: "Slash", label: "/", labelAlt: "?" },
    { code: "ShiftRight", label: "Shift", width: 2.75 },
  ],
  // Row 5: Space row
  [
    { code: "ControlLeft", label: "Ctrl", width: 1.25 },
    { code: "MetaLeft", label: "META_KEY", width: 1.25 },
    { code: "AltLeft", label: "Alt", width: 1.25 },
    { code: "Space", label: "Space", width: 6.25 },
    { code: "AltRight", label: "Alt", width: 1.25 },
    { code: "MetaRight", label: "META_KEY", width: 1.25 },
    { code: "ContextMenu", label: "☰", width: 1.25 },
    { code: "ControlRight", label: "Ctrl", width: 1.25 },
  ],
];

// Navigation cluster (between main block and numpad)
export const NAV_CLUSTER: KeyRow[] = [
  // Row 0: PrtSc / ScrLk / Pause
  [
    { code: "PrintScreen", label: "PrtSc" },
    { code: "ScrollLock", label: "ScrLk" },
    { code: "Pause", label: "Pause" },
  ],
  // Row 1: Insert / Home / PageUp
  [
    { code: "Insert", label: "Ins" },
    { code: "Home", label: "Home" },
    { code: "PageUp", label: "PgUp" },
  ],
  // Row 2: Delete / End / PageDown
  [
    { code: "Delete", label: "Del" },
    { code: "End", label: "End" },
    { code: "PageDown", label: "PgDn" },
  ],
  // Row 3: empty
  [
    { code: "_nav_blank_3a", label: "", invisible: true },
    { code: "_nav_blank_3b", label: "", invisible: true },
    { code: "_nav_blank_3c", label: "", invisible: true },
  ],
  // Row 4: Up arrow
  [
    { code: "_nav_blank_4a", label: "", invisible: true },
    { code: "ArrowUp", label: "↑" },
    { code: "_nav_blank_4b", label: "", invisible: true },
  ],
  // Row 5: Left / Down / Right
  [
    { code: "ArrowLeft", label: "←" },
    { code: "ArrowDown", label: "↓" },
    { code: "ArrowRight", label: "→" },
  ],
];

// Numpad block
export const NUMPAD: KeyRow[] = [
  // Row 0: empty (above NumLock)
  [
    { code: "_pad_blank_0a", label: "", invisible: true },
    { code: "_pad_blank_0b", label: "", invisible: true },
    { code: "_pad_blank_0c", label: "", invisible: true },
    { code: "_pad_blank_0d", label: "", invisible: true },
  ],
  // Row 1: NumLock / / * -
  [
    { code: "NumLock", label: "Num" },
    { code: "NumpadDivide", label: "/" },
    { code: "NumpadMultiply", label: "*" },
    { code: "NumpadSubtract", label: "−" },
  ],
  // Row 2: 7 8 9 +
  [
    { code: "Numpad7", label: "7" },
    { code: "Numpad8", label: "8" },
    { code: "Numpad9", label: "9" },
    { code: "NumpadAdd", label: "+" },
  ],
  // Row 3: 4 5 6 +(spans)
  [
    { code: "Numpad4", label: "4" },
    { code: "Numpad5", label: "5" },
    { code: "Numpad6", label: "6" },
    { code: "_pad_addspan", label: "", invisible: true }, // placeholder; NumpadAdd renders above
  ],
  // Row 4: 1 2 3 Enter
  [
    { code: "Numpad1", label: "1" },
    { code: "Numpad2", label: "2" },
    { code: "Numpad3", label: "3" },
    { code: "NumpadEnter", label: "Enter" },
  ],
  // Row 5: 0(wide) . Enter(spans)
  [
    { code: "Numpad0", label: "0", width: 2 },
    { code: "NumpadDecimal", label: "." },
    { code: "_pad_enterspan", label: "", invisible: true },
  ],
];

export type KeyState = "untested" | "pressed" | "released" | "held";

export const SYSTEM_RESERVED_KEY_CODES = [
  "Escape",
  "F1",
  "F2",
  "F3",
  "F4",
  "F5",
  "F6",
  "F7",
  "F8",
  "F9",
  "F10",
  "F11",
  "F12",
  "MetaLeft",
  "MetaRight",
  "ContextMenu",
  "PrintScreen",
  "ScrollLock",
  "Pause",
] as const;

const SYSTEM_RESERVED_KEY_SET = new Set<string>(SYSTEM_RESERVED_KEY_CODES);

export function isSystemReservedKeyCode(code: string): boolean {
  return SYSTEM_RESERVED_KEY_SET.has(code);
}

/** Platform-aware glyph for the Meta (Windows/Command) key. Returns "⌘" on macOS, "⊞" elsewhere. */
export function metaKeyGlyph(): string {
  if (typeof navigator === "undefined") return "⊞";
  const ua = navigator.userAgent;
  if (/iPhone|iPad|iPod|Macintosh|Mac OS X/i.test(ua)) return "⌘";
  return "⊞";
}

/** Keys rendered in the dedicated test UI. Includes numpad; callers can filter it out for compact laptops. */
export function getVisibleKeyCodes(): string[] {
  const visible = [...KEYBOARD_LAYOUT.flat(), ...NAV_CLUSTER.flat(), ...NUMPAD.flat()];
  return visible.filter((k) => !k.invisible).map((k) => k.code);
}

export function getNumpadKeyCodes(): string[] {
  return NUMPAD.flat().filter((k) => !k.invisible).map((k) => k.code);
}

// Keys common to practically every laptop keyboard. Quick and detailed
// coverage is based on this set; function, navigation, numpad, punctuation,
// and secondary modifier keys remain visible and are still recorded, but are
// optional because layouts and OS-level key interception vary by model.
const REQUIRED_LAPTOP_KEY_CODES = new Set([
  ...Array.from({ length: 10 }, (_, index) => `Digit${index}`),
  ...Array.from({ length: 26 }, (_, index) => `Key${String.fromCharCode(65 + index)}`),
  "Tab",
  "ShiftLeft",
  "Enter",
  "Space",
  "Backspace",
]);

export function getRequiredLaptopKeyCodes(visibleCodes: string[]): string[] {
  return visibleCodes.filter((code) => REQUIRED_LAPTOP_KEY_CODES.has(code));
}
