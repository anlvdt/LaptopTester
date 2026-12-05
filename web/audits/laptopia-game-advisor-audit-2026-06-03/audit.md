# Laptopia Game Compatibility And Advisor Audit

Date: 2026-06-03  
Scope: `/vi/tools/game-compat`, `/vi/tools/advisor`, `src/lib/data/gameRequirements.ts`  
Product frame: Laptopia is a browser-based screening tool. Game FPS and advisor output must remain estimated guidance, not benchmark, certification, or absolute valuation.

## Executive Summary

The game compatibility tool had the right high-level disclaimer, but the interaction still leaned too strongly on automatic browser detection. Browser GPU/RAM detection is often incomplete, especially for Safari/Firefox, generic WebGL renderers, macOS, and laptop GPUs with power-limit differences. The biggest product risk was that users could read "Expected FPS" and "Compatibility score" as stronger evidence than Laptopia can observe.

The advisor was already local and rule-based, which is aligned with the product promise. Its weak spot was gaming advice: it could mention gaming needs, but did not explicitly route game/FPS questions back to the compatibility tool or remind users to correct browser-detected specs.

This pass tightened the evidence language, added manual correction controls, added confidence labels, improved platform handling, broadened GPU recognition, and made advisor answers about game/FPS/GPU point back to the game tool.

## Findings

### P1: FPS Labels Were Too Confident

Evidence: `src/app/[locale]/tools/game-compat/page.tsx` showed "FPS dự kiến / Expected FPS" and "Khả năng tương thích / Compatibility score".

Impact: Users could over-trust the result as a benchmark-like claim, even though the model uses a relative GPU score from a browser-exposed renderer string plus optional RAM.

Fix: The UI now says "FPS ước lượng / Estimated FPS" and "Điểm ước lượng / Estimate score". The result also shows a confidence label.

### P1: Users Could Not Correct Browser-Detected Specs

Evidence: The original tool used `detectSpecs()` output directly for GPU, RAM, and OS comparison.

Impact: A generic or missing WebGL renderer led to `N/A`, while an incomplete RAM reading could produce weak advice without a recovery path.

Fix: Added editable GPU, RAM, and OS controls. The tool seeds them from browser detection when available, but users can correct them before reading the result.

### P1: macOS Platform Gate Was Too Narrow

Evidence: The estimate previously used `isApple: specs.brand === "Apple"` to block non-macOS game builds.

Impact: Platform support could be misrepresented if brand detection failed or if a macOS browser did not expose a recognizable Apple brand signal.

Fix: The estimate now accepts `isMacOs` and the UI derives it from the OS/platform selector. Titles without official macOS support are marked unsupported on macOS.

### P2: GPU Recognition Missed Common Modern Families

Evidence: `gpuPerformanceScore()` covered common NVIDIA GTX/RTX, AMD RX, Apple Silicon, Intel Iris/UHD, and generic Radeon/Vega patterns.

Impact: Intel Arc and newer AMD integrated GPU strings could be classified as unknown or too generic.

Fix: Added coarse recognition for RTX 50-series, Intel Arc dedicated/integrated strings, and Radeon 660M/680M/740M/760M/780M/880M/890M families. Unknown renderers still stay unknown.

### P2: Advisor Gaming Advice Was Under-Routed

Evidence: `buildLocalAdvice()` had purpose-based gaming copy, but no topic branch for direct game/FPS/GPU questions.

Impact: Users asking about FPS might receive general buying advice instead of being guided to the compatibility workflow and its evidence limits.

Fix: Added a gaming-topic branch that detects game/FPS/GPU questions and tells users to use Game Compatibility, correct GPU/RAM if the browser is incomplete, and treat FPS as screening data.

### P2: Game Selection Needed Better State Semantics

Evidence: Game list buttons changed visual style, but did not expose selected state semantically.

Impact: Assistive technology and automated verification had weaker evidence of which game was selected.

Fix: Added `aria-pressed` to game buttons.

## Implemented Changes

- `src/lib/data/gameRequirements.ts`
  - Added `GameEstimateConfidence`.
  - Added `confidence` to all estimate return paths.
  - Replaced `isApple` with `isMacOs` for platform gating.
  - Added Intel Arc, Radeon 700M/800M, and RTX 50-series recognition.

- `src/app/[locale]/tools/game-compat/page.tsx`
  - Added manual GPU/RAM/OS correction controls.
  - Recomputed estimates from corrected inputs.
  - Renamed result labels to estimated language.
  - Added confidence display.
  - Added `aria-pressed` to game selection buttons.

- `src/app/[locale]/tools/advisor/page.tsx`
  - Added a game/FPS/GPU advice branch.
  - Preserved local rule-based operation and no-API-key framing.

## Verification Evidence

Commands run after implementation:

- `npm run lint`: passed.
- `npm run build`: passed with Next.js 16.2.6 and TypeScript checks.

Runtime checks:

- Production/standalone page check with Playwright outside sandbox:
  - Opened `/vi/tools/game-compat`.
  - Entered `RTX 4060 Laptop GPU`, `16`, and `Windows`.
  - Selected `Cyberpunk 2077`.
  - Confirmed the DOM contains:
    - `HIỆU CHỈNH CẤU HÌNH`
    - `FPS ƯỚC LƯỢNG`
    - `Độ tin cậy`
    - `Trung bình, cần benchmark thực tế`
  - Captured screenshot at `/tmp/laptopia-game-windows-desktop.png`.

- Advisor chat check with Playwright outside sandbox:
  - Opened `/vi/tools/advisor`.
  - Sent `Máy này chơi game FPS ổn không?`
  - Confirmed the answer includes `Game/GPU`.
  - Captured screenshot at `/tmp/laptopia-advisor-game-after.png`.

Environment note: The in-app Browser surface returned `ERR_BLOCKED_BY_CLIENT` for local URLs in this run, so visual verification used local Playwright instead.

## Residual Risks

- The FPS model is still a coarse heuristic. It does not account for laptop TGP, driver version, thermal throttling, exact CPU, VRAM, game patch, background load, or resolution scaling.
- Steam requirements are metadata, not a guaranteed live performance source.
- Manual GPU input improves recoverability but depends on users knowing the GPU model.
- The confidence score is intentionally conservative. It should not be read as statistical confidence.
- The advisor remains a lightweight rule engine. It is useful for screening prompts, but cannot replace comparable listing review, OS-level battery health tools, or real game benchmarks.

## Recommended Next Work

1. Add unit tests for `gpuPerformanceScore()` and `estimateGamePerformance()` with representative strings: RTX 4060 Laptop GPU, Intel Arc A750, Radeon 780M, Apple M3, generic ANGLE, and unknown renderer.
2. Add a small "how to find your GPU model" hint near the manual GPU field.
3. Consider a low/medium/high confidence tooltip explaining why browser detection is weak.
4. Add an optional settings preset for resolution target, for example 720p, 1080p, and 1440p, while keeping the claim as estimated.
5. Keep a curated, manually reviewed game requirement snapshot; do not scrape or infer requirements without attribution and source reliability notes.
