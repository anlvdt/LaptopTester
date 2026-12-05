# Laptopia Design Audit

Date: 2026-06-03  
Scope: Vietnamese UI, local dev build at `http://localhost:3000/vi`  
Destination: local folder `audits/laptopia-design-audit-2026-06-03/`  
Evidence basis: screenshots captured during this audit run plus DOM/source inspection where a captured screen was blocked by runtime error.

## Executive Summary

Laptopia has a strong product direction: it looks polished, explains the browser-based screening boundary clearly, and the dedicated hardware-test pages feel more trustworthy than a typical consumer diagnostic site. The biggest issue is not visual polish; it is flow reliability. The primary "Kiểm tra nhanh" route crashes on load in this audit run, which blocks the main conversion and testing path.

Once users enter detailed tests, the app generally gives clear step context, useful side navigation, and conservative copy around browser limits. The design system is coherent, but it leans heavily into a dark premium dashboard style. For a handover/purchase checklist, some screens would benefit from a calmer, more operational hierarchy: clearer current step, fewer decorative surfaces, stronger status labels, and more visible evidence boundaries.

## Step Health

| Step | Screen | Screenshot | Health |
| --- | --- | --- | --- |
| 1 | Home desktop | `21-home-viewport.png` | Good visual clarity; CTA is clear, but theme state persisted to dark and the page feels more premium/landing-like than task-workflow focused. |
| 2 | Test hub | `22-test-hub-viewport.png` | Good. Clear diagnostic boundary and direct access to all tests. |
| 3 | Quick Test | `23-quick-test-viewport.png` | Blocked. Runtime error prevents the main guided flow from loading. |
| 4 | Display test | `24-display-viewport.png` | Good. Strong task framing and progress, though side progress competes with the active test. |
| 5 | Keyboard test | `25-keyboard-viewport.png` | Good. Physical keyboard layout is understandable; horizontal/viewport fit should be watched on smaller laptops. |
| 6 | Touchpad test | `26-touchpad-viewport.png` | Good. Dedicated interaction area supports the task; evidence limits should stay visible near completion. |
| 7 | Camera permission | `27-camera-viewport.png` | Mostly good. Permission copy is careful; modal blur hides too much context. |
| 8 | Microphone permission | `28-microphone-viewport.png` | Mostly good. Same permission pattern as camera; safe but visually heavy. |
| 9 | Speaker test | `29-speaker-viewport.png` | Good. Dedicated controls support user confirmation. |
| 10 | Battery test | `30-battery-viewport.png` | Good. Browser support limitations are part of the right product model. |
| 11 | Network test | `31-network-viewport.png` | Good. Uses HTTP latency/estimate language in the title and metadata. |
| 12 | Sample report | `32-report-viewport.png` | Strong. Report integrity disclaimer is visible and aligned with the protocol. |
| 13 | Software tool | `33-software-viewport.png` | Good. Strong anti-piracy framing; the page is information-dense but appropriate. |
| 14 | Advisor tool | `34-advisor-viewport.png` | Fair to good. Helpful tool direction, but secondary to the core screening flow. |
| 15 | Settings/data sources | `35-settings-viewport.png` | Good. Builds trust by explaining local/public data sources. |
| 16 | Mobile home | `36-home-mobile-viewport.png` | Fair. CTA remains visible, but header density is high. |
| 17 | Mobile menu | `37-mobile-menu-viewport.png` | Fair. Menu is readable, but background blur and header controls make the state feel visually cramped. |

## Findings

### P0: Quick Test Main Flow Crashes

Evidence: `23-quick-test-viewport.png` shows a Next.js runtime error: "Maximum update depth exceeded." The overlay points to `src/lib/store/testStore.ts` line 59, `resetAll`. Source inspection shows `QuickTestClient` calls `resetAll()` and then `setSessionType("quick")` inside an effect that depends on `sessionType`, `setSessionType`, and `resetAll`.

Impact: the primary CTA on the home page and navbar leads to a broken experience. This undermines the whole "2-3 minute quick screening" promise and prevents users from reaching the report through the intended guided path.

Recommendation: fix the quick-session initialization so reset and session-type update are stable and one-time. After fixing, retest `/vi/test/quick` from a fresh session and from an existing detailed-session state.

### P1: Primary Journey Over-Indexes On Marketing Polish

Evidence: `21-home-viewport.png` and `22-test-hub-viewport.png`.

The home page is visually polished and the CTA is obvious, but the first viewport behaves like a premium landing page. Laptopia's strongest value is a guided checklist for a buyer/seller handover, so the design should prioritize "what will be checked, how long, what evidence level" above visual atmosphere.

Recommendation: keep the brand polish, but move a compact "8 checks, browser-only evidence, report generated" strip closer to the first CTA. Treat it like an operational tool summary rather than a marketing proof section.

### P1: Permission Modals Are Safe But Too Context-Blocking

Evidence: `27-camera-viewport.png`, `28-microphone-viewport.png`.

The permission copy is good: it explains local processing and asks before browser permission. The modal blur, however, makes the underlying step nearly unreadable. For camera/micro, users benefit from seeing which test they are in, what will happen next, and how to back out.

Recommendation: reduce background blur opacity or add the step name/progress directly inside the modal. Keep the "Huy" escape visible and ensure focus order starts at the modal title, then explanatory copy, then action buttons.

### P1: Status Semantics Need More Visual Separation

Evidence: `24-display-viewport.png`, `25-keyboard-viewport.png`, `32-report-viewport.png`.

The app uses green/orange/red status indicators, but some screens also use green for active navigation, current step, safe action, and pass state. This can blur the difference between "currently selected", "safe to click", "observed pass", and "completed".

Recommendation: reserve green for success/confirmed outcomes where possible. Use neutral blue/outline for active navigation or current-step state, and keep warnings amber with text labels, not color alone.

### P2: Detailed Test Layout Is Strong But Dense

Evidence: `24-display-viewport.png`, `25-keyboard-viewport.png`.

The side assistant and test canvas create a serious workflow feel. On desktop it works. Still, the left panel, top breadcrumbs, progress badge, and large test surface compete for attention. The user has to parse multiple progress systems at once.

Recommendation: choose one dominant progress model per test: either sidebar checklist or in-test stepper. Keep the other minimized until needed.

### P2: Mobile Header And Menu Feel Crowded

Evidence: `36-home-mobile-viewport.png`, `37-mobile-menu-viewport.png`.

The mobile menu is functional and readable. The persistent "Bắt đầu kiểm tra nhanh" CTA in the header is useful, but the header has logo, theme, CTA, and close/menu controls in a tight row. In the open menu state, the blurred page behind the menu is visually noisy.

Recommendation: shorten the mobile CTA label after scroll or in menu-open state, for example "Bắt đầu". Reduce background blur strength and avoid capturing too much detail behind the drawer.

### P2: Report Page Is Trustworthy, But Export Actions Compete With Verdict

Evidence: `32-report-viewport.png`.

The report does the right thing by showing the integrity disclaimer in the first viewport. The export stack on the right is useful, but JSON/PDF/print buttons visually compete with the verdict and the recommended next action.

Recommendation: group export as secondary utility controls. Keep "Bắt đầu kiểm tra máy thật" or next-step recommendations as the dominant action.

## Strengths

- The diagnostic boundary is visible in the test hub and report. Copy uses screening-oriented language, not lab-certification language.
- Dedicated test pages have a coherent workflow layout: side navigation, current test title, progress, and test surface.
- The software and data-source pages explain trust and privacy well, especially the anti-piracy and no-API-key framing.
- Dark mode is visually consistent and high polish.
- Mobile menu controls are reachable and the language/theme settings are easy to find.

## Accessibility Risks From Screenshot Review

- Color is doing too much status work. Add visible labels for active, pass, warn, fail, skipped, and untested states.
- Permission modals likely need focus-trap and keyboard-order verification; screenshots alone cannot prove this.
- The keyboard test may overflow or become hard to scan on smaller laptops or zoomed text.
- Mobile header text may become tight with larger system fonts or longer English labels.
- Full accessibility compliance was not tested. This audit did not run a screen reader, automated contrast checks, keyboard-only traversal, or browser permission flows after granting access.

## Evidence Notes

The initial full-page screenshots (`01-` through `20-`) were retained for context, but some full-page captures show stitching artifacts caused by sticky headers and long-page screenshot capture. The main audit findings above rely on the stable viewport captures (`21-` through `37-`) plus the visible runtime error in `23-quick-test-viewport.png`.

## Recommended Next Actions

1. Fix the Quick Test crash and retest the main CTA path from home to report.
2. Re-audit Quick Test after it renders, especially the sensitive pass/skip interactions for keyboard, camera, microphone, speaker, and network.
3. Tighten status semantics so active navigation, safe action, and confirmed pass use different treatments.
4. Reduce permission-modal blur and preserve more step context.
5. Run a focused mobile pass at 390px, 430px, and 768px with larger text settings.

## Fix Pass - 2026-06-03

The first implementation pass addressed the issues above that could be fixed directly in the current codebase without a larger redesign:

- Quick Test crash fixed: `/vi/test/quick` now renders the step 1 display check instead of the Next.js runtime error. The session initialization effect is guarded so reset/setup only runs once on mount.
- Detailed test session reset guarded with the same pattern to avoid the same reset loop risk when switching into detailed tests.
- Permission modal context improved: camera and microphone modals now include the test context label and use a lighter overlay so the user keeps more route context.
- Status semantics improved: detailed-test sidebar active state now uses a blue/neutral treatment, leaving green for pass/success states.
- Mobile header improved: the persistent CTA uses the short mobile label "Bắt đầu" while keeping the full label on larger screens; the mobile drawer overlay no longer applies the heavy blur.
- Report actions regrouped: "Phần mềm khuyên dùng" is the primary recommendation action, while JSON/PDF/print exports are grouped as secondary utilities.
- Home first viewport improved: a compact operational strip now summarizes the 8 checks, browser-evidence boundary, and report outcome directly under the primary CTAs.
- Detailed test density reduced: the sidebar progress card is now a quieter session overview, while per-test step controls remain dominant inside each test.

Verification after the fix pass:

- `npm run lint` completed with no errors. Existing warnings remain in unrelated files.
- `npm run build` completed successfully.
- Browser verification confirmed `/vi/test/quick`, `/vi/test/display`, `/vi/test/camera`, and `/vi/report?sample=true` render without runtime errors.
- Browser snapshot confirmed the camera permission dialog includes "Bài kiểm tra camera".
- Mobile viewport check confirmed the header CTA renders as "Bắt đầu".
- Browser verification confirmed the home operational strip appears on `/vi`.
- Responsive overflow checks at 390px, 430px, and 768px found no horizontal overflow on `/vi` or `/vi/test/keyboard`.
