/**
 * Session<T, E> — permission-gated state with optional richer error type.
 * Default E = string for simple cases.
 *
 *   Session<MediaStream>                — error is string
 *   Session<CameraReady, CameraError>   — error has {title, hint}
 */

export type Session<T, E = string> =
  | { readonly phase: "idle" }
  | { readonly phase: "asking" }
  | { readonly phase: "denied"; readonly reason: string }
  | { readonly phase: "error";  readonly error: E }
  | { readonly phase: "ready";  readonly data: T };

export const Session = {
  idle:   <T, E = string>(): Session<T, E>                  => ({ phase: "idle" }),
  asking: <T, E = string>(): Session<T, E>                  => ({ phase: "asking" }),
  denied: <T, E = string>(reason: string): Session<T, E>    => ({ phase: "denied", reason }),
  error:  <T, E = string>(error: E): Session<T, E>          => ({ phase: "error", error }),
  ready:  <T, E = string>(data: T): Session<T, E>           => ({ phase: "ready", data }),
};

export const isReady  = <T, E>(s: Session<T, E>): s is { phase: "ready";  data: T }      => s.phase === "ready";
export const isDenied = <T, E>(s: Session<T, E>): s is { phase: "denied"; reason: string } => s.phase === "denied";
