# Laptopia Browser Diagnostics Protocol

Status: draft v0.1  
Scope: browser-based laptop screening, not laboratory certification  
Last reviewed: 2026-06-02

## 1. Product Claim Boundary

Laptopia is a browser-based screening tool. It can help a user exercise common
hardware paths, record browser-observable signals, and produce a transparent
session report. It must not claim ISO certification, laboratory calibration, or
proof that a component is defect-free.

Standards such as ISO/IEC 17025 apply to competent testing and calibration
laboratories. Laptopia has no calibrated instruments, controlled environment,
traceable measurement chain, or accredited laboratory process. Its report must
therefore use terms such as "screening result", "observed", "user confirmed",
"estimated", and "not available in browser".

## 2. Evidence Levels

Every reported finding must use one evidence level:

| Level | Label | Meaning | Allowed report language |
| --- | --- | --- | --- |
| E0 | unavailable | The browser cannot observe the property. | "Not available in browser" |
| E1 | user-observed | The user confirms a visible, audible, or tactile outcome. | "User confirmed" |
| E2 | browser-observed | A standard Web API exposes a value or event. | "Observed by browser API" |
| E3 | browser-estimated | Laptopia derives a heuristic from browser events or timed transfers. | "Estimated; not a lab measurement" |
| E4 | external-verified | Evidence comes from an OS report or calibrated external tool supplied by the user. | "Externally verified" |

An E1-E3 result is a screening result. It must not be rendered as a calibrated
measurement or a certification statement.

## 3. Reference Standards And Specifications

### Quality and laboratory boundaries

- ISO/IEC 25010:2023: product quality model for ICT products and software.
- ISO/IEC 17025:2017: competence, impartiality, and consistent operation of
  testing and calibration laboratories.

### Display

- ISO 9241-302:2008: terminology for electronic visual displays.
- ISO 9241-303:2011: image-quality requirements and guidance for electronic
  visual displays.
- ISO 9241-305:2008: optical laboratory test and expert-observation methods.
- ISO 9241-307:2008: analysis and compliance test methods for electronic visual
  displays.

### Physical input devices

- ISO 9241-400:2007: ergonomic principles and requirements for physical input
  devices, including keyboards and trackpads.
- ISO/TS 9241-411:2012: laboratory evaluation methods for physical input
  devices.
- ISO 9241-420:2011: selection of physical input devices.
- ISO 9241-960:2017: gesture-interaction framework and guidance.

### Web platform specifications

- W3C UI Events and UI Events KeyboardEvent code Values: `KeyboardEvent.code`
  identifies the physical key position independently of locale where supported.
- W3C Pointer Events: pointer input is hardware-agnostic; `WheelEvent` deltas may
  originate from a mouse wheel or touchpad. A browser cannot reliably prove that
  the user used the built-in touchpad.
- W3C Media Capture and Streams: media track settings expose values such as
  width, height, frame rate, sample rate, and channel count. A reported camera
  frame-rate setting is not necessarily the achieved frame rate.
- W3C Battery Status API: exposes charging state, charging time, discharging
  time, and level where the browser supports it. It does not expose battery
  health, cycle count, or design capacity.
- WHATWG Fullscreen API: native fullscreen requires user activation. Display
  screening should request fullscreen from an explicit user action and retain a
  page-overlay fallback if the request is denied.

### Network measurement references

- RFC 6349: framework for TCP throughput testing.
- RFC 3393: IP packet delay variation metric. Avoid presenting a browser HTTP
  timing heuristic as standards-compliant one-way packet delay variation.

## 4. Test Protocol Matrix

| Test | Browser protocol | Evidence | Result boundary |
| --- | --- | --- | --- |
| Display | Request native fullscreen from a user action. Cycle black, white, RGB, gray, gradient, calibration, checkerboard, and moving patterns. User marks defects. | E1 | Canvas analysis validates the generated pattern only. It cannot inspect physical pixels without an external camera or instrument. |
| Keyboard | Render a physical-layout map. Capture `KeyboardEvent.code`, keydown, keyup, repeat suppression, held duration, and concurrent keys. Allow layout/numpad selection. | E2 for events; E3 for chatter/ghosting hints | A missing event can indicate an untested key or an issue. It is not proof of a switch defect without repeating the protocol and ruling out OS/browser shortcuts. |
| Touchpad | Ask user to trace edges/corners, click, right-click, scroll, and optionally perform gestures. Record pointer and wheel events. | E2 for events; E1 for built-in touchpad confirmation | Pointer Events are hardware-agnostic. Never claim that the browser proved the built-in touchpad was used. |
| Camera | Ask permission, show preview, read track settings, count delivered frames over a timed window, and ask user about image quality. | E2 for settings and delivered frames; E1 for image quality | No claim about optical calibration, color accuracy, or sensor health. |
| Microphone | Ask permission, capture a short quiet baseline and speaking interval, report digital dBFS, clipping frames, and an SNR estimate. | E2/E3 | dBFS is not calibrated SPL. Do not claim acoustic sensitivity, frequency response, or microphone health certification. |
| Speaker | Generate channel-separated tones and a documented set of frequencies at a user-controlled safe volume. Ask the user to confirm audibility, channel mapping, and distortion. | E1 | The browser cannot measure speaker SPL, distortion, or frequency response without a calibrated microphone and controlled setup. |
| Battery | Read Battery Status API when available. Display level, charge state, and time estimates. Offer OS instructions for health details. | E2 for exposed fields; E0 for health/cycles/design capacity | Do not infer battery health from a short browser session. Drain rate is an observation, not capacity measurement. |
| Network | Label browser timed requests as HTTP latency and download throughput estimates. Record endpoint, payload sizes, sample count, median, and variation heuristic. | E3 | Do not label HTTP latency as ICMP ping, RFC 3393 packet-delay variation, or RFC 6349-compliant throughput testing. |

## 5. Minimum UX Requirements

### Common

1. Every test must show its evidence level and limitations before completion.
2. The report must separate user confirmation from browser-observed metrics.
3. Unknown and unsupported states must render as `N/A`, not `PASS`.
4. Quick Test is a screening workflow. Dedicated tests are the detailed flow.
5. Any native fullscreen request must follow an explicit user action.
6. Results must retain raw readings needed to explain the conclusion.

### Display

1. Native fullscreen is the default inspection mode after the user starts.
2. The close action and `Escape` must both exit fullscreen and synchronize UI.
3. The report must not call generated-canvas uniformity a physical pixel scan.

### Keyboard

1. Use `KeyboardEvent.code`, not typed character labels, for physical positions.
2. Show keydown and keyup states separately.
3. Suppress `event.repeat` when counting presses.
4. Display per-key press counts so repeated input is visible.
5. Prevent browser navigation while the capture surface is active.
6. Treat browser- or OS-reserved shortcuts as potentially untestable.

### Touchpad

1. Name the result "pointer/touchpad screening".
2. Ask the user to confirm whether the built-in touchpad is being used.
3. Report pointer type and wheel-event observations without inferring device
   identity.

### Camera and microphone

1. Explain permission scope before requesting media access.
2. Stop media tracks after completion or leaving the test.
3. Keep optical and acoustic quality judgements explicitly user-observed.

### Speaker

1. Start at low volume and require the user to opt in before tone generation.
2. Avoid medical or hearing-test claims.
3. Keep tones within a documented, conservative screening set.

### Battery

1. Explain browser support variance.
2. Never show battery health, cycle count, or design capacity unless imported
   from an external OS report and labeled E4.

### Network

1. Label endpoint and payload-size choices.
2. Separate browser HTTP timing from Network Information API hints.
3. Use median and sample counts; avoid a single-sample conclusion.

## 6. Implementation Backlog

### P0: integrity corrections

- Remove physical-pixel implications from display canvas analysis and reports.
- Rename touchpad auto-detection to pointer observation and require user
  confirmation for the built-in touchpad.
- Rename network `ping` and `jitter` UI fields to HTTP latency and HTTP delay
  variation estimate.
- Add evidence-level labels to stored metrics and report rows.

### P1: protocol consistency

- Share keyboard capture logic between Quick Test and the dedicated keyboard
  test.
- Add explicit reserved-key handling and layout selection.
- Store sample counts, durations, endpoints, and payload sizes for network tests.
- Split microphone capture into quiet-baseline and speaking phases.
- Add media-track cleanup assertions.

### P2: external verification

- Add an optional OS-report import path for battery health and cycle count.
- Add an optional external-tool checklist for calibrated display, acoustic, and
  network testing.
- Version every protocol so reports remain explainable after future changes.

## 7. Source Links

- https://www.iso.org/standard/78176.html
- https://www.iso.org/standard/66912.html
- https://www.iso.org/standard/40097.html
- https://www.iso.org/standard/57992.html
- https://www.iso.org/standard/40100.html
- https://www.iso.org/standard/38896.html
- https://www.iso.org/standard/54106.html
- https://www.iso.org/standard/52938.html
- https://www.iso.org/standard/62535.html
- https://www.w3.org/TR/uievents/
- https://www.w3.org/TR/uievents-code/
- https://www.w3.org/TR/pointerevents/
- https://www.w3.org/TR/mediacapture-streams/
- https://www.w3.org/TR/battery-status/
- https://fullscreen.spec.whatwg.org/
- https://www.rfc-editor.org/rfc/rfc6349
- https://www.rfc-editor.org/rfc/rfc3393
