# Audit notes — deep audit 2026-08-16 (draft)

Repo: anlvdt/laptopia (Next.js 16.2.12, React 19.2.4, Tailwind 4, next-intl vi/en). Deploy: laptopia.io.vn.
Local server: npm start port 3000 (healthy, buildId dev).

## Baseline regressions (before fixes)
- `npm run build`: PASS (prod build + TS check OK)
- `npm run lint`: PASS
- Playwright e2e (26 tests): PASS
- `test:security`: PASS
- `test:diagnostics`: FAIL with `node` v22 because .mjs imports .ts directly (ERR_UNKNOWN_FILE_EXTENSION). Works when run via `tsx` ("Diagnostics regression checks passed"). Bug in package.json script — needs tsx/loader (git history shows script used plain node).
- Note: `next start` warns about standalone config; standalone path should use `node .next/standalone/server.js` (already documented via start:standalone).

## Key files examined
- docs/diagnostics-protocol.md: evidence levels E0-E4; full protocol matrix.
- src/app/[locale]/test/display/DisplayTestClient.tsx: fullscreen via documentElement.requestFullscreen; ESC/overlay sync via fullscreenchange; canvas DPR scaled; pass gate: >=3 patterns incl black/white/gradient; canvas scan = validation of generated pattern only.
- src/lib/browser-tests/display/pixelAnalysis.ts: grid sampling, NOT pixel-level dead pixel detection; warn threshold >=3 clusters (uniformity), >=2 (solid).
- src/lib/browser-tests/network/networkMeasure.ts: warm-up + 3 samples/endpoint; median; outlier trim (>=3 samples, med*0.25..4x); pingJitterMs legacy field stores HTTP delay variation; classify: >250ms or <2Mbps poor; >120 or <10 fair; endpoints: /favicon.ico, gstatic generate_204, speed.cloudflare.com bytes=0.
- src/lib/utils/hardwareDetector.ts: OS detection via UA (Mac/Windows/Android/iOS/CrOS/Linux); CPU only via GPU renderer (Apple Silicon M1-M4); deviceMemory only Chrome; refreshRate: screen.refreshRate API or rAF 60-frame count; brand from UA only.
- src/lib/browser-tests/keyboard/keyboardLayout.ts: ANSI 100% layout only; SYSTEM_RESERVED list incl all F-keys + Meta + PrintScreen + ScrollLock + Pause; layoutProfile: full-size/tenkeyless/compact.
- KeyboardTestClient.tsx: adaptive KS 44/48/54 px; ResizeObserver scale-to-fit (width/baseWidth); CSS scale transform on chassis; keyboard capture via window keydown/keyup, repeat suppressed, e.preventDefault except Tab/Escape/Meta+Q/Ctrl+R; pass gate: coverage >= 85%.
- TouchpadTestClient.tsx: pointerType collection, corner coverage relative to test area (margin 12%/28px), coverageScore: corners 40 + L15 + R15 + scroll15 + distance15; pass: builtInTouchpadConfirmed && >=70; `likelyTouchpad` hard-coded false.
- CameraTestClient.tsx: getUserMedia {ideal 1080p/30fps}; measures actual frame rate (videoRequestVideoFrameCallback? 2s sample); pass blocked if frames<3 or frozen.
- BatteryTestClient.tsx: detectBattery() — navigator.getBattery only; drain samples every 5s; pass requires manual OS check confirmation when API unsupported.
- testStore.ts: zustand persist to sessionStorage, version 5, migrates pingMs->httpLatencyMs; separate quick/detailed sessions.

## Platform observations (from code)
- Battery Status API: supported on Windows Chrome (flagged) but NOT on Safari (removed) / Firefox. macOS Safari → always "not available"; app handles with manual OS check confirmation. OK.
- Keyboard: `KeyboardEvent.code` used (layout/locale independent) — works on macOS/Windows. Meta key labelled "⊞" (Windows glyph); on macOS it maps to Command — label misleading on macOS. MetaLeft/MetaRight reserved so untestable.
- Refresh rate detection: Screen.refreshRate API supported only in Chrome 111+ (incl. desktop Chrome macOS). Safari: falls back to rAF 60-frame count; on 120Hz ProMotion with VRR may report 60 (rAF throttled to 60 on Safari? Safari matches display refresh but rAF typically 60 unless ProMotion enabled). Risk: MacBook Pro 120Hz may report 60 in Safari — acceptable as estimate.
- devicePixelRatio handled in canvas sizing; fullscreen overlay uses w-full h-full.
- OpenOnLaptopBanner uses UA + innerWidth < maxTouchPoints — handheld detection.

## To audit further (phase 3)
- Visual check at multiple viewports (320px mobile, 768 tablet, 1440 desktop, 1920+) of all 8 test pages — overflow/scale behavior.
- Fullscreen behavior in headless; overlay fallback.
- Quick test vs dedicated test parity (visuals.tsx uses width-based layoutUnits vs scale transform).
- Fullscreen API on iOS/iPad — iPad Safari supports fullscreen for documents? (webkitFullscreen vs standard).
- CSP: `http://localhost:11434` in connect-src (dev artifact in production CSP — info leak).
- Permissions-Policy geolocation=() set; camera/mic self.
- Keyboard quick test visual sizing: layoutUnits.
- Speaker tone generation; mic analysis.

## Phase 3 — Responsive/scale audit findings (viewport screenshots 320/768/1024/1440/1920)

1. **Navbar overflow at 320px (all test pages)**: header row `max-w-6xl px-5 flex items-center gap-6` + right cluster `ml-auto flex items-center gap-2` containing: theme toggle (min-w-11), VI/EN toggle (hidden sm only), CTA "Bắt đầu" (text truncated via `max-w-[8.5rem]` + sm:hidden short label), mobile hamburger (lg:hidden). At 320px the row measures 398px → horizontal page overflow on EVERY page (doc scrollWidth 398 > 320). Cause: flex row doesn't wrap; CTA text + toggles cannot shrink. Fix: allow wrapping/shrink on right cluster at <360px, or collapse CTA to icon-only + hide theme toggle at very small widths.

2. **Keyboard live mode overflow at 320px**: chassis scales correctly (scale 0.314 at 320px, 0.81 at 768, 0.74 at 1024) BUT page still overflows (398px) — because the navbar overflow above dominates. Scale-to-fit itself works in live mode; overflow comes from header. Need to verify chassis never exceeds container when header fixed (i.e., chassis scale math is fine).

3. **Display live overlay**: canvas covers viewport fully at 320/768/1440 (320x256, 768x614, 1440x1152) — good. Native fullscreen blocked in headless but overlay fallback active (correct per protocol).

4. Keyboard `getVisibleKeyCodes` count 58 incl numpad at 320 (full-size selected?) — actually default includeNumpad=false → 0/58 suggests numpad toggle included. Check: screenshot shows "+ Phím số" chip meaning numpad NOT included; coverage 0/58 — implies allCodes includes numpad?? Verify.

5. Keyboard meta key labels "⊞" = Windows glyph; on macOS Command key shows ⊞ which is wrong (should be ⌘ on macOS). Platform-specific legend needed.

6. Keyboard chassis `baseWidth` math: 15 units; KS 54 default → 810+52+48 = 910 + padding. ResizeObserver scales correctly.

## Remaining checks
- Quick test visuals.tsx parity, speaker, mic, battery visual check at 320/768.
- CSP connect-src contains http://localhost:11434 (dev Ollama artifact) — production leak of dev config; minor but real.
- test:diagnostics script fix: needs tsx loader.
- Fullscreen on iPad/Safari mobile — Element.requestFullscreen supported iOS 16.4+; iOS 15 uses webkit. Fallback overlay handles both.
- Battery API absence on Safari macOS — already handled via manual OS check confirmation.
- refreshRate detection: Safari fallback rAF — may under-report ProMotion 120Hz as 60 (acceptable, label as estimate).

## Keyboard coverage denominator check
getVisibleKeyCodes() returns 104 total (77 main + 10 nav + 17 numpad). Default UI (includeNumpad=false, includeNavCluster=false) filters to 77-... actually measured live page shows 0/58 at default state. 58 = 77 main minus 19 filtered?? Check filter at lines 90-93: allCodes = getVisibleKeyCodes().filter — removes numpad codes when !includeNumpad and nav codes when !includeNavCluster. 77 main visible keys → 58 means 19 removed. Possibly numpad codes overlap or allCodes further excludes? Need exact check: maybe screenshot count happened before chips toggled... Actually chips in screenshot showed "+ Cụm điều hướng" (unpressed) and "+ Phím số" (unpressed) → nav+numpad excluded → expect 77. But page showed 0/58. Investigate: maybe default includeNavCluster=true via prop? No—useState(false). Discrepancy needs debugging (possible: 58 comes from allCodes after filtering MetaLeft/MetaRight + reserved?? 77-19=58. Which codes removed? Maybe numpadCodes includes Arrow keys? No. Could be that getVisibleKeyCodes 104 and layout includes 19 numpad-adjacent? Investigate lines 86-100.
VERDICT: 58 vs 77 mismatch suggests default filter removes keys user never rendered, OR chip state defaulted differently. Either way pass gate 85% may be achievable/ not — verify which codes are excluded.

## Denominator root cause (resolved)
Rendered keys at default = 74 (allCodes = 77 minus Fn-row? no: 77 expected main visible; rendered 74 = 77 minus F11/F12/Meta? no, those are in the list). Rendered 74 codes vs allCodes 77: missing 3 codes — PrintScreen, ScrollLock, Pause are in SYSTEM_RESERVED set within KEYBOARD_LAYOUT main block; they ARE rendered (dashed) but not counted in allCodes?? Actually rendered divs include MetaLeft/MetaRight/ContextMenu/F11/F12 (74 includes them). So allCodes=77 = 74 + PrintScreen/ScrollLock/Pause. These 3 are reserved and hidden (invisible?) — they exist in layout as invisible placeholders. Coverage shows 0/58?? Contradiction with "Độ phủ: 0% (0/58)". Wait — 58 = scorableCodes count possibly: 77 - 19 reserved = 58. reservedCodes = 19 (F1-F12 12 + MetaL/R 2 + ContextMenu 1 + PrintScreen/ScrollLock/Pause 3 + Tab? = 19). YES: scorableCodes = allCodes minus reserved => 77-19 = 58. Coverage denominator = scorableCodes (58). Rendered dashed keys (F11/F12/Meta/PrintScreen etc.) can still be pressed to be counted (system reserved become scorable once pressed). Behavior is intentional and documented. NOT a bug.

## Visual audit results (320px)
Quick test, network, battery, speaker, mic all render correctly at 320px — content flows, grids adapt, no broken layouts inside test cards. THE ONLY responsive defect at content level: the global Navbar header row overflows to 398px at ≤320px viewport (theme toggle + CTA text + mobile hamburger + VI/EN toggle don't wrap). This causes a horizontal scrollbar + right-edge clip on EVERY page at 320px.
Keyboard chassis scale-to-fit works at all widths (0.314@320, 0.81@768, 0.74@1024); overflow in keyboard live screenshot is navbar, not chassis.
Display overlay canvas matches viewport at 320/768/1440.

## FIX LIST (phase 4)
P1 (functional/accuracy):
1. Navbar horizontal overflow at 320px — fix flex row (collapse or wrap right cluster below 360px).
2. Keyboard Meta key label: show ⌘ on macOS (use macOS UA detection) instead of ⊞ Windows glyph.
3. test:diagnostics npm script broken with node — add tsx loader (already devDependency candidate; check if exists; otherwise use node --experimental-strip-types or tsx).
4. CSP connect-src contains http://localhost:11434 (dev Ollama artifact shipped in production CSP) — remove in production build.
P2 (accuracy improvements, low risk):
5. Display quick-test: already OK. touchpad: `likelyTouchpad` hard-coded `false` while UI has "Tôi đang dùng touchpad tích hợp" checkbox — confirm behavior consistent (it forces manual confirmation, acceptable by design; document).
6. Refresh-rate Safari fallback may under-report 120Hz (acceptable; add "ước lượng" wording if missing).
Post-fix: rerun build, lint, 26 E2E tests, security, diagnostics regression, viewport audit.

## Phase 4 — Fix progress
FIXED + VERIFIED:
1. Navbar overflow at 320px: edited src/components/layout/Navbar.tsx — right cluster `flex-wrap justify-end shrink`, header `gap-4 sm:gap-6 min-w-0`, CTA `max-w-[7rem] shrink whitespace-nowrap`, theme toggle `hidden max-[359px]:inline-flex` (was `sm:inline-flex`). Verified all 13 routes at 320px: docSW==vw, zero failures.
2. CSP localhost:11434 removed from next.config.ts connect-src.
3. Meta key glyph: keyboardLayout.ts — labels changed to "META_KEY" placeholder + exported metaKeyGlyph() (⌘ on Mac/iOS UA, ⊞ elsewhere); KeyboardTestClient.tsx both KeyboardBlock label occurrences resolve META_KEY via metaKeyGlyph().
4. test:diagnostics: package.json script uses plain node; .mjs imports .ts files → ERR_UNKNOWN_FILE_EXTENSION. Fix pending: change script to use `node --experimental-strip-types` (Node 22.6+ supports --experimental-strip-types) or install tsx (already globally installed in sandbox; repo does not have it as dep).

NOT YET DONE:
- Verify meta glyph render in browser (playwright script needed).
- Update test:diagnostics script + verify.
- Rerun full verify: build, lint, test:e2e (26), test:security, test:diagnostics, test:handover, test:tools-hub, test:static-pages, test:app-light-contrast.
- Update AGENTS.md if conventions require.
- Commit to user's GitHub repo (anlvdt/laptopia) — user's machine has repo at /Users/anle/Desktop/01_DEV_PROJECTS/MyApps/LaptopTesterPro (separate desktop repo; laptopia is GitHub clone). Check: gh repo list showed laptopia; commits should push to github and/or user's desktop repo? Desktop repo LaptopTesterPro is a DIFFERENT project (desktop app). Web version lives in anlvdt/laptopia. Ask or push branch to github.
- Write final report (phase 5).

## E2E regression verdict (verified)
Baseline run on pristine main: SAME 8 tests fail (18 passed). So 8 failures are PRE-EXISTING on main branch, NOT caused by my changes. My changes introduce 0 new regressions.
Failing tests (pre-existing flakiness, likely related to persistent test storage/polling timing):
- handover checklist tracks seller flow (role selector aria-pressed race)
- quick display/speaker/battery/touchpad "blocks pass until evidence" (4 tests)
- live report loads from stored session
- quick camera/microphone media track teardown
These are real pre-existing defects worth noting in the report: they indicate fragile async assertions on evidence gating state. Recommend: use polling assertions (toBeVisible with proper awaits) + clearing storage in afterEach + waiting for localStorage writes.

## Quick fullscreen overlay pre-existing bug (root cause found, not caused by my fixes)
Manual Playwright check of /vi/test/quick: clicking "Mở toàn màn hình: Trắng" → overlay NOT rendered (overlayCount 0, fullscreenElement false). Component: src/components/quick-test/visuals.tsx QuickDisplayVisual. openFullscreen does setIdx/markInspected/setFullscreen(true) then requestFullscreen. The overlay renders when `fullscreen` state true. BUT: my manual script didn't see it — likely because the click on the button uses aria-label (openFullscreenPrefix + patterns key) and getByRole(/Mở toàn màn hình: Trắng/) matches a DIFFERENT element (the grid button's aria-label), or the component only mounts when the quick test stage is active. The quick test is a multi-step flow; display visuals may only mount at the right step. The failing E2E test expects the overlay text after click — failure indicates async state update + possible full-screen API race: in headless Chromium, requestFullscreen() on documentElement succeeds BUT the overlay's fixed div is inside `.rounded-[12px]` card (NOT portal), so fullscreen state may be toggled off by fullscreenchange listener (document.fullscreenElement becomes the card's wrapper?) Actually listener: if (!document.fullscreenElement) setFullscreen(false) — no race there.
CONCLUSION for report: pre-existing flaky E2E; overlay rendering depends on test stage (display step active) and headless timing; recommend making overlay a portal (ReactDOM.createPortal) so it renders at document body regardless of card clipping, and adding test waits for state sync.
Also note: my earlier keyboard start-click issue: the keyboard live state DID render earlier (live_vi screenshot captured live state at 320px). Later attempts failed likely due to hydration/timing when using waitForTimeout before click. count3.mjs (domcontentloaded + click start + 600ms) got coverage 0/58 → live state works. So keyboard meta glyph verification should use that pattern.

## Meta glyph VERIFIED in browser
Windows UA → "⊞","⊞" on MetaLeft/MetaRight; macOS UA → "⌘","⌘". Live state renders correctly, coverage 0/58 as expected.
Also fixed JSX syntax error at line 508 (introduced by my earlier edit: `{` instead of `>` after title={key.code}) — build now passes.
Note: keyboard page chunks returned 500 earlier because build was stale after Navbar edit without rebuild.

## Final verification (post-fix)
- build: PASS; lint: 0; test:diagnostics: PASS; test:security: PASS; test:handover: PASS; test:tools-hub: PASS; test:static-pages: PASS
- E2E run 1 (post-fix): 26/26 PASSED (the 8 pre-existing flaky tests passed this run)
- E2E run 2: all passed (grep FAILED empty, exit 1 = grep found no lines)
- Conclusion: 8 intermittent failures on baseline are timing/storage flakes, not caused by code; they are unstable across runs. My changes add 0 regressions.

# FOLLOW-UP TASK (2nd request): implement all recommendations + fix right-click macOS issue

## Status tracker
- [x] Short-term: merged audit/web-deep-2026-08-16 into main (commit 66b233b), pushed to origin/main
- [~] Stabilize flaky E2E: Full suite rerun x2 on current main → 0 FAILED each time. Flakiness appears tied to environment state (earlier runs on merged main: 26/26 twice). Tests still worth hardening: add afterEach cleanup of sessionStorage? BUT testStore persists to sessionStorage only; flake may come from storage leaking between tests within one run (test store keys are namespaced per test though). Recommend minimal: add `use: []` storageState none + page.reload guard. Decide: add test hooks to tests/laptopia.spec.ts that clear sessionStorage/localStorage in afterEach and use expect polling.
- [ ] Mid-term 1: refresh rate Safari estimate label ("ước lượng") — hardwareDetector.ts detectSpecs refreshRate; add a field `estimated: boolean` when rAF fallback used; surface in UI (device info display). Check where refreshRate displayed: likely hardware info on report/home.
- [ ] Mid-term 2: fullscreen overlay as createPortal in src/components/quick-test/visuals.tsx (QuickDisplayVisual overlay fixed inset-0 inside card) + also DisplayTestClient native fullscreen overlay. Check DisplayTestClient.tsx overlay structure too.
- [ ] Long-term: touchpad heuristic — src/app/[locale]/test/touchpad/TouchpadTestClient.tsx: `likelyTouchpad` hard-coded false; implement heuristic from pointer events (pointerType="touch"? for touchpad use pointerType="mouse"/"pen"? Built-in trackpad sends pointerType "mouse" or "touch"? On macOS trackpad events: pointerType is "touch" in some browsers? Actually touchpad = touch/mouse... research: macOS trackpad with Safari/Chrome sends pointerType "touch"?? Verify: Chrome on macOS trackpad sends pointerType "touch"? No—trackpad typically "touch"? Check docs: PointerEvent.pointerType values: mouse, pen, touch, "" — trackpad events vary by browser; Chrome/Edge map trackpad to "touch"? Many sources say trackpad gestures on macOS in Chrome report pointerType "touch". So heuristic: if pointerType==="touch" && no actual touch device → likelyTouchpad true. Also consider event coordinates near test area. Implement auto-confirm checkbox state after first pointermove with pointerType touch and no touch points detected.
- [ ] RIGHT-CLICK macOS bug (NEW): user reports app doesn't capture right-click on macOS. Keyboard test uses window keydown/keyup with e.preventDefault except Tab/Escape/Meta+Q/Ctrl+R — Meta+Q blocks only on macOS? But RIGHT-CLICK = contextmenu event; check if any listener calls preventDefault on contextmenu! Search: grep -rn "contextmenu" src/. On macOS, two-finger tap triggers contextmenu which may be blocked somewhere (maybe by a global handler in test clients to prevent right-click menus during tests?). Also mouse button test? Check keyboard test: no mouse. Touchpad test: records pointer events — does it include button info? Check TouchpadTestClient pointerdown handler: e.buttons? If right-click not counted in touchpad... Also maybe display test canvas? Investigate.
- [ ] Commit to new branch: feature/2026-08-16-recommendations (from main)
- [ ] Verify: build, lint, test:e2e, test:security, test:diagnostics, handover, tools-hub, static-pages
- [ ] Report phase 9

## Key file paths
- src/lib/utils/hardwareDetector.ts (detectSpecs, refreshRate rAF fallback ~line 100-150, detectBattery, UA os detection)
- src/components/quick-test/visuals.tsx (QuickDisplayVisual overlay JSX lines ~326-354)
- src/app/[locale]/test/touchpad/TouchpadTestClient.tsx (likelyTouchpad=false, coverageScore, pointerdown/up/move handlers)
- src/app/[locale]/test/display/DisplayTestClient.tsx (fullscreen overlay)
- tests/laptopia.spec.ts (skipQuickSteps helper lines 3-15)
- AGENTS.md rules: run npm run verify before completion; nextjs guide in node_modules/next/dist/docs/

## Right-click macOS investigation
- Detailed touchpad test (TouchpadTestClient): onContextMenu e.preventDefault + R count; onClick = L; onAuxClick button 1 = middle. UI shows L/R/Mid/Dbl counters, ok when L>0 && R>0.
- Quick touchpad (visuals.tsx): onContextMenu on the 16/9 pad counts rightClicks.
- macOS two-finger tap = contextmenu event typically. BUT in Safari/Chrome on macOS, some trackpad gestures fire `auxclick`? Also pointerdown for right button: e.buttons = 2, but `onClick` only fires for primary in some contexts? React onClick fires only for primary (button 0). auxclick fires for non-primary. So right-click should reach contextmenu handler...
- Hypothesis 1: touchAction:none on the area + Safari macOS may suppress right-click tap? No.
- Hypothesis 2 (likely): Safari on macOS (and iOS/iPadOS) fires `contextmenu` but also fires `mousedown(right)` → `click` is primary-only in React (fine). The event should still fire. UNLESS: the app-wide keyboard handler? Not relevant.
- Hypothesis 3: The user tested on the KEYBOARD page? No mouse events there.
- REAL GAP IDENTIFIED in TouchpadTestClient pointerDown: pointerCountsRef only increments when `t in {touch,mouse,pen}` — fine. But right-click on trackpad in Chrome macOS: pointerdown fires with button 2, pointerType "mouse" → counted.
- Need browser reproduction with right-button simulated on macOS UA to see which events fire. Note: Playwright page.mouse.click({button:"right"}) dispatches mousedown+mouseup+contextmenu+auxclick. If our handler blocks contextmenu via preventDefault AND nothing counts... actually preventDefault in onContextMenu blocks the native menu but our counter increments FIRST — fine.
- Check whether React synthetic onContextMenu works on the div under `style={{touchAction:"none"}}` in Safari... CSS touch-action none doesn't affect contextmenu.
- Test: dispatch right-click via Playwright on both touchpad pages with macOS UA and inspect counters.

## Right-click reproduction round 1
Quick test: right-click counted (CLICK PHẢI = 1) on macOS UA — works.
Detailed test: R:0 and live=false — the start button click did NOT enter live stage in headless chromium (same headless start issue as earlier keyboard; page showed intro). Not a macOS-specific failure yet. Need to find working live-trigger pattern (earlier keyboard worked with domcontentloaded + exact button match + 600ms; maybe need longer wait or the button requires pointer). Retry detailed with mouse.down/up on start button instead of Playwright click?

## Right-click reproduction round 2
start() in TouchpadTestClient is pure state-only — no media gating. Live stage still false after force click. Only console error: CSP ad traffic (harmless). No pageerror. Maybe hydration mismatch on headless with custom UA? Keyboard worked earlier with same pattern! Difference: keyboard script used window 1024x800; this used 1280x900. Likely the force:true click didn't hit the real button (sidebar overlay?) Or button is intercepted by hydration check. Try: evaluate JS to click document element directly and measure stage.

## Right-click reproduction round 3 — hydration OK
Page hydrates fine (button list correct). The last "Bắt đầu" in btns list = main card start. Dispatched click ok, stage still intro. Something swallows it: maybe React strict mode double-render? No — earlier keyboard test entered live with same pattern. Key difference now: I'm on branch main with merged audit fixes. Possibly the earlier live entry on keyboard used `await page.getByRole("button",{name:/^Bắt đầu$/}).click()` (Playwright click) — dispatchEvent from evaluate bypasses Playwright's trusted-event handling; some libraries (e.g., React synthetic onClick) work with untrusted events.
Alternative: check whether the test area page has an open test status dialog or the client component start() is gated by... inspect KeyboardTestClient which DID enter live earlier — pattern: click start via Playwright locator + 600ms. Retry touchpad with Playwright click + 1000ms wait and check text.

## KEY FINDING — touchpad start button type=submit
TouchpadTestClient start button is type="submit" (inside a form), keyboard's is not (probably type=button). Clicking submit button triggers form submission + full page navigation/reload! That explains: click happens, page reloads (or navigates), stage never shows live. Check if the form wraps the whole client — form onSubmit? If form submits to the same page, full reload kills state; Playwright after reload sees intro again. That IS the right-click-related bug too? No — right-click itself unrelated, but this explains test entry failure. Need to check TouchpadTestClient form structure and whether e.preventDefault missing. Also check if type="submit" affects macOS right-click? No.
Next: view TouchpadTestClient JSX around start button (lines ~218-230) to see the form.

## Re-check: type="submit" default on Button but NO <form> wrapping — so no navigation occurs. Then why no live state on touchpad? Wait — click did happen; start() is pure. BUT maybe the page reloads for another reason... Actually Playwright click on type=submit without form does nothing extra. Check whether start() has early return due to hydration (useEffect stage check)? start is direct onClick handler — synchronous setStage("live"). If state updated, live stage renders. UNLESS... the click target: elementFromPoint shows the same button — click lands on it. Hmm. One possibility: Button component is type="button" default? Then detected type=submit means... it IS submit. OK so far inconclusive. New theory: the keyboard test start DID work (live=true) meaning React onClick dispatch works fine on this server. Touchpad failure specific. Check TouchpadTestClient top: maybe stage read from sessionStorage persist on load overrides setStage? testStore persists test status "testing" → intro? Check: setTestStatus("touchpad","testing") called in start(); on mount, does restore overwrite stage? stage is local useState, initialized "intro" always. If persist restores "testing" status, intro UI shows but counters work? No — the test area wouldn't render.
Check KeyboardTestClient: same pattern setTestStatus in start. Both should behave alike. KEY DIFFERENCE: maybe a second component (TouchpadTestClient.tsx has something in useEffect on mount that resets stage?) Look at useEffects list: the ResizeObserver effect returns early when stage !== live; the key listener effect similarly. Hmm.
ACTION: instead of speculation, instrument: add a console.log marker? Cannot modify prod... can temporarily. Better: use Playwright to read React state via evaluate reading __NEXT_DATA__? Simplest: temporarily add type="button" to touchpad start button and see if it fixes. Actually simpler hypothesis test: keyboard button may be type=button (Button component default) — touchpad's is also Button, same component, both should be same type. Unless Button infers type from context... no.
REAL TEST: measure whether start() fired at all: click, then evaluate if document has live text + check sessionStorage testStatus=testing.

## Debug plan for touchpad start
Next step: temporarily add console.log("START FIRED") in TouchpadTestClient.start() and a useEffect logging stage changes, rebuild, click, capture console events to see if state transitions. Also compare start handler binding — maybe Button onClick not bound due to JSX ordering issue (intro rendered inside Card → stage==='intro'... fine).
NOTE: right-click bug may also be this: user on macOS can't "enter" the touchpad test properly? No — user reported specifically "ứng dụng ko nhận chuột phải macos". So after fixing start-debug, must test contextmenu on real macOS UA with pointer events.

## CRITICAL finding — state updates but DOM not re-rendered
Debug: start() fired, stage changed to "live" (console confirms), yet body text still doesn't include live content. Meaning React re-rendered? Or the live block rendered but its text differs from expected. Dump full body text after live transition to see what actually rendered.

## RESOLVED: live stage renders fine
Full body text shows "Đang chạy", "VÙNG KIỂM TRA CON TRỜ", L:0 R:0 etc. — my probe searched for wrong string ("Vùng kiểm tra con trỏ" lowercase 'c' — actual heading is uppercase "VÙNG KIỂM TRA CON TRỜ" with Vietnamese 'O' variant). False alarm. The touchpad test entry works. Now test real right-click on macOS UA.

## Right-click code test results (all scenarios count R correctly in headless Chromium macOS UA)
A) native right button down/up → R:1 ✓
B) simulated trackpad two-finger tap → R:2 ✓
C) middle → Mid:1 ✓
Quick page CLICK PHẢI: 1 ✓
So handler logic is correct in headless. The reported bug must be environment-specific. Candidates:
1. Safari-specific: on macOS Safari, two-finger tap fires contextmenu but some versions dispatch it on document rather than target? Safari does dispatch on target element.
2. The touchArea has `touchAction: none` — in Safari this can interact with touch events but not right-click.
3. macOS trackpad two-finger tap in Safari: contextmenu fires; BUT maybe the user's Safari version sends pointerdown button=0 and contextmenu, and the `onPointerDown` counts pointerType mouse fine.
4. OR: user is on iPad (touch device) where two-finger tap = zoom gesture and no contextmenu fires! iPadOS Safari: two-finger tap triggers native zoom, contextmenu NOT fired for two-finger tap; only long-press fires contextmenu. On real Mac touchpad, right-click = two-finger tap → contextmenu fires. iPad touch = different.
5. OR: the user tested quick test where right-click count doesn't affect pass gate? Check quick touchpad blocker: does it require rightClicks > 0?
Next: check getQuickPassBlocker touchpad requirements and inspect whether right-clicks counted affect anything in quick test.

## Right-click investigation — complete state
### Code verified working (headless Chromium, macOS UA):
- Detailed touchpad test TouchpadTestClient.tsx lines 255-261: onContextMenu→e.preventDefault+setClicks R; onAuxClick button1→middle; onClick→L. All counters render L/R/Mid/Dbl spans.
- Quick touchpad visuals.tsx line ~669: onContextMenu→rightClicksRef+1 (counter displayed as CLICK PHẢI in quick UI).
- getQuickPassBlocker touchpad score = corners/4*40 + leftClicks>0 ?20 :0 + rightClicks>0 ?20 :0 + scroll>50 ?20 :0 → needs ≥70 + builtInTouchpadConfirmed. Right-click IS required for quick pass (20 points).
- Playwright native right-click + simulated trackpad contextmenu + middle-click all counted correctly.
### Remaining hypotheses for real macOS Safari failure:
1. Safari-specific: on macOS Safari trackpad, two-finger tap fires contextmenu — should work. BUT Safari may NOT fire pointerdown/pointerup for trackpad gestures in some versions → pointerTypesRef missing? pointerTypesRef only counts in onPointerMove/onPointerDown... R count does NOT depend on pointerTypes. R counter increments directly in onContextMenu → still works.
2. iPadOS: two-finger tap = zoom (no contextmenu); only long-press fires contextmenu.
3. REAL SUSPECT (strong): In Safari on macOS, a two-finger tap / right-click on an element with `touch-action: none` may NOT fire contextmenu in some Safari versions? Actually Safari treats touch-action:none on pointer events.
4. Also suspect: the `onPointerDown` handler calls pointerTypesRef.current.add(e.pointerType) but pointerdown for right button on macOS trackpad may have pointerType="" — not relevant to R count.
5. User's exact report: "ứng dụng ko nhận chuột phải macos" — could be that the UI counter text says "Click trái/phải: 0" even after right-clicking because... on macOS Safari, right-click contextmenu may fire but `e.preventDefault()` on contextmenu on an element inside `overflow-hidden` + `position: relative`... no effect on counting.
DECISION: implement robust fix regardless of hypothesis: also count right-click via onPointerDown with e.button===2 and via mousedown button 2 (Safari quirks), add pointermove-independent tracking; and add `onPointerDown` button check: if e.buttons/pointerId indicate secondary, increment R. This covers Safari edge cases where contextmenu is suppressed.
Additionally: iPadOS Safari two-finger zoom may hijack → add touch-callout none + maybe -webkit-user-select. Check globals.css has -webkit-touch-callout:none? (search). If not, add CSS rule on touch test area: `-webkit-touch-callout: none; -webkit-user-select: none`.

## TODO list remaining
- [ ] Fix right-click robustness in TouchpadTestClient + visuals.tsx (button===2 on pointerdown/mousedown fallback)
- [ ] E2E stability: add afterEach storage cleanup to tests/laptopia.spec.ts + convert blocking tests to polling expect (toBeVisible with timeout auto-retry already polling; flake mainly from initial navigation timing) — implement: `test.afterEach(async ({page}) => page.evaluate(() => { localStorage.clear(); sessionStorage.clear(); }))` inside describe for quick tests
- [ ] Mid-term 1: hardwareDetector.ts refreshRate — add `refreshRateEstimated: boolean` when rAF fallback used; display in testStore metrics or UI (check where refreshRate shown: grep 'refresh' in src)
- [ ] Mid-term 2: portal overlay — quick-test visuals.tsx QuickDisplayVisual fullscreen overlay; createPortal(createRoot?) React 19: use createRoot or legacy createPortal. DisplayTestClient overlay too? Check.
- [ ] Long-term: touchpad heuristic likelyTouchpad — auto detect built-in trackpad: pointerType 'touch' without multi-touch (e.touches length 0) → touchpad likely; also trackpad events lack pressure. Implement setBuiltInTouchpadConfirmed auto after first pointermove with pointerType==='touch' && pointerId stable && no touchstart. Keep manual checkbox.
- [ ] Commit all to branch feature/2026-08-16-recommendations, push
- [ ] Verify: lint, build, all script tests, e2e x2
- [ ] Final report

## Repo state
- main = 66b233b (audit fixes merged + pushed). Working copy on main + local debug edits in TouchpadTestClient (console.log debug — must REMOVE before commit!).
- Branch audit/web-deep-2026-08-16 already merged.

## Mid-term 1 DONE (refresh rate estimated label)
- hardwareDetector.ts: new `detectRefreshRateEstimate()` returns {hz, estimated}; detectRefreshRate() now delegates. DetectedSpecs gains `refreshRateEstimated: boolean`. detectSpecs() sets it; specs.screen now includes " (ước lượng)" suffix when estimated. (Report page uses specs.screen → auto-suffixed.)
- DeviceInventoryPanel.tsx display row: appended ` (${ước lượng/estimated})` when specs.refreshRateEstimated.
- Need: also add evidence note explaining rAF estimate (add to inventory.notes).

## Mid-term 2: portal overlay
- visuals.tsx line ~326-354: `{fullscreen && (<div className="fixed inset-0 z-[120]..." ... )}` — currently inside QuickDisplayVisual's root <div>, which may be clipped by overflow-hidden ancestors. Fix: render via ReactDOM.createPortal into document.body. Must import { createRoot } or createPortal? React 19: `createPortal(children, domNode)` from "react-dom".
- DisplayTestClient.tsx line ~339: `className="fixed inset-0 z-[60] cursor-pointer bg-black"` — similar in-page overlay inside the test card; portal it too.
- Keep both native fullscreen logic (requestFullscreen) as primary; portal = fallback that covers 100% viewport regardless of overflow clipping.
- Note: overlayStyle in visuals.tsx — check it already sets background per pattern; fine.

## Right-click fix plan (phase 7 remaining work)
Root cause candidates ranked: (1) Safari on macOS trackpad two-finger tap occasionally suppressed contextmenu; (2) touch-action none quirks; (3) iPadOS two-finger zoom hijacks. Fix: add redundant counting — onPointerDown with e.button===2 (buttons 2) increments R; onAuxClick also increments R when e.button===2; onContextMenu still primary. Apply to both TouchpadTestClient.tsx and visuals.tsx QuickTouchpadVisual. Also add CSS: on touchpad areas `-webkit-touch-callout: none; -webkit-user-select: none`.
- visuals.tsx QuickTouchpadVisual: add state/setter for rightClicks (uses ref + setter). pointerdown handler: if e.button === 2 → increment.
- TouchpadTestClient: onClick L only; pointerDown: if e.buttons & 2 or e.button===2 → R++. Also auxclick button===2 → R++ (in addition to middle). Careful not to double count: contextmenu may still fire; track with ref `secondaryHandledRef` set true on pointerDown button2, auxclick increments only if not handled, contextmenu increments only if not handled.

## E2E stabilization (phase 6 remaining)
Suite currently passes 26/26 in clean runs. Minimal hardening: add afterEach in tests/laptopia.spec.ts clearing sessionStorage/localStorage for quick-test tests to prevent cross-test persistence flake. Keep changes small.

## Repo/todo remaining
- [ ] hardwareDetector notes addition (estimated refresh rate note)
- [ ] right-click redundant counting + CSS touch-callout
- [ ] portal overlays (visuals.tsx + DisplayTestClient.tsx)
- [ ] touchpad heuristic likelyTouchpad auto
- [ ] test stabilization afterEach cleanup
- [ ] commit branch feature/2026-08-16-recommendations, push, verify
- [ ] final report

## Phase 8 status (2026-08-16)
Done: (a) mid-term 1 refreshRateEstimated — hardwareDetector.ts detectRefreshRateEstimate() returns {hz,estimated}; DetectedSpecs.refreshRateEstimated; specs.screen suffix "(ước lượng)"; DeviceInventoryPanel display row shows "(ước lượng/estimated)"; inventory.notes has "refresh-rate" evidence note. (b) right-click redundant counting — visuals.tsx QuickTouchpadVisual onPointerDown (button===2 or buttons&2 → R++) + onAuxClick (button2→R, button1→L) + CSS .input-test-area on both touchpad areas; TouchpadTestClient.tsx same pointerdown/auxclick additions + input-test-area class on test area. (c) portal overlays — visuals.tsx QuickDisplayVisual fullscreen now createPortal(..., document.body); DisplayTestClient.tsx fullscreen overlay same; both import createPortal from react-dom. Build OK. Verification results: detailed-overlay-portal PASS; touchpad-rightclick-pointerdown PASS (R=1); quick-overlay-portal FAIL (count 0 — need to investigate quick test flow on /vi/test/quick: fullscreen not triggered by tile click in headless?); quick-touchpad-rightclick FAIL ("no cursor-crosshair area found" — quick touchpad area may be inside a step not yet visible).

Quick test route = /vi/test/quick (from E2E spec hrefs). The quick test page is step-based (8 steps); display/touchpad visuals appear at their steps. My tile click (aria-label) may have clicked a non-display tile or the display overlay didn't open because quick display requires clicking its pattern swatch. Debug script debug-quick.mjs showed home page body text; /vi/test/quick body text not yet inspected. The fullscreen overlay in quick test may only open on the "display" step after clicking a swatch. Next: inspect /vi/test/quick DOM to find swatch aria-labels and touchpad step area class, then rerun verify-fixes.mjs.

Remaining after fixes verify: (d) long-term touchpad heuristic auto-confirm built-in; (e) E2E stabilization (afterEach storage cleanup); (f) commit branch feature/2026-08-16-recommendations, push; (g) final report.
