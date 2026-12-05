<!-- BEGIN:nextjs-agent-rules -->
# This is NOT the Next.js you know

This version has breaking changes — APIs, conventions, and file structure may all differ from your training data. Read the relevant guide in `node_modules/next/dist/docs/` before writing any code. Heed deprecation notices.
<!-- END:nextjs-agent-rules -->

# Laptopia Agent Guide

## Product Context

Laptopia is a Vietnamese-first browser-based laptop screening app. It helps buyers and sellers run guided checks for display, keyboard, touchpad, camera, microphone, speakers, battery, and network before a handover or purchase decision.

Laptopia is a screening tool, not a laboratory diagnostic suite. Keep language aligned with `docs/diagnostics-protocol.md`: use terms such as "observed", "estimated", "user confirmed", and "not available in browser" instead of certification or hardware-proof claims.

## Repository Layout

- `src/app/[locale]/`: localized App Router routes.
- `src/app/[locale]/test/`: quick and detailed hardware test pages.
- `src/lib/browser-tests/`: browser-observable measurement helpers.
- `src/lib/diagnostics/`: scoring and finish-test logic.
- `src/lib/store/`: persisted test session state.
- `src/i18n/messages/`: Vietnamese and English copy.
- `src/app/api/`: server-side API routes and guarded upstream calls.
- `docs/`: product protocols, Codex workflow, and review guidance.

## Commands

- `npm run lint`: run ESLint.
- `npm run build`: run the production build and TypeScript checks.
- `npm run test:diagnostics`: run scoring/report regression checks.
- `npm run test:e2e`: run Playwright browser regressions for diagnostics flows.
- `npm run test:e2e:diagnostics`: run the main Laptopia diagnostics Playwright spec.
- `npm run test:security`: run security regression checks.
- `npm run verify`: run lint, build, diagnostics, handover, navigation, security, and visual-regression checks.
- `npm run dev -- --hostname 127.0.0.1 --port 3000`: start local dev server for browser testing.

## Codex Workflow

Follow the Codex best-practice loop in `docs/codex-workflow.md`:

1. Clarify the goal, context, constraints, and definition of done.
2. For broad, risky, or ambiguous work, plan before editing.
3. Keep durable lessons in this file or a focused doc under `docs/`.
4. Run the smallest meaningful checks during iteration, then run `npm run verify` before completion when the change affects production behavior. For UI, test-flow, evidence, or pass-guard changes, also run the relevant `npm run test:e2e:diagnostics` subset or the full `npm run test:e2e`.
5. Use `docs/code-review.md` for `/review`, PR review, or commit review.

## Engineering Rules

- Prefer existing project patterns over new abstractions.
- Keep browser test claims within the evidence levels defined in `docs/diagnostics-protocol.md`.
- Do not infer unavailable hardware facts from browser APIs.
- Stop camera and microphone tracks after tests complete or routes change.
- Keep quick test behavior conservative: a user should not be able to mark sensitive tests as passed without interaction or explicit confirmation.
- Preserve Vietnamese and English parity when changing user-facing copy.

## Deploy (iNET)

Production host: **https://laptopia.io.vn** (iNET/cPanel Node standalone). Full runbook: `docs/inet-publish.md`.

- **Preferred path:** `npm run publish:inet` builds the standalone app, writes a ZIP under `deploy/releases/`, and prints paste-ready commands for **cPanel Terminal** (also saved as `*.commands.txt`). Use this when SSH is unavailable.
- **SSH is optional:** only if `INET_SSH_TARGET` (and optional `INET_SSH_PORT`, `INET_SSH_IDENTITY_FILE`) are set and the host accepts SSH. Then `npm run publish:inet -- --deploy` can upload and run remote steps.
- **Do not invent SSH** when the port is refused or keys are missing — stay on the ZIP + cPanel Terminal flow.
- **After deploy, verify:**
  ```bash
  curl -sS -o /dev/null -w "%{http_code}\n" https://laptopia.io.vn/vi
  curl -sS https://laptopia.io.vn/ads.txt
  curl -sS https://laptopia.io.vn/api/health
  # buildId must match: git rev-parse --short HEAD  (or <sha>-dirty)
  ```
  `publish:inet` sets `NEXT_PUBLIC_BUILD_ID` from git so `/api/health` pins the commit. Also smoke `/vi/tools/handover?role=buyer` (see runbook).

## Verification Expectations

For UI, UX, test-flow, scoring, copy, API, or security changes:

1. Run `npm run lint`.
2. Run `npm run build`.
3. Run `npm run test:security` when server routes or security headers change.
4. Use the in-app Browser for visual checks on the affected page in light and dark mode, including mobile width when layout changes.
5. Summarize what was verified and what was not verified in the final response.

## Review Expectations

Prioritize findings in this order:

1. Incorrect hardware claims or misleading evidence.
2. Security regressions, leaked secrets, SSRF/exfiltration, unsafe redirects, or missing rate limits.
3. Broken test flow, false pass/fail logic, media-track leaks, or inaccessible controls.
4. Localization mismatch between Vietnamese and English.
5. Maintainability issues that make future diagnostic logic hard to review.

If a repeated mistake happens twice, run a short retrospective and update this guide or the relevant doc.

<!-- gitnexus:start -->
# GitNexus — Code Intelligence

This project is indexed by GitNexus as **laptopia** (2366 symbols, 4898 relationships, 182 execution flows). Use the GitNexus MCP tools to understand code, assess impact, and navigate safely.

> Index stale? Run `node .gitnexus/run.cjs analyze` from the project root — it auto-selects an available runner. No `.gitnexus/run.cjs` yet? `npx gitnexus analyze` (npm 11 crash → `npm i -g gitnexus`; #1939).

## Always Do

- **MUST run impact analysis before editing any symbol.** Before modifying a function, class, or method, run `impact({target: "symbolName", direction: "upstream"})` and report the blast radius (direct callers, affected processes, risk level) to the user.
- **MUST run `detect_changes()` before committing** to verify your changes only affect expected symbols and execution flows. For regression review, compare against the default branch: `detect_changes({scope: "compare", base_ref: "main"})`.
- **MUST warn the user** if impact analysis returns HIGH or CRITICAL risk before proceeding with edits.
- When exploring unfamiliar code, use `query({search_query: "concept"})` to find execution flows instead of grepping. It returns process-grouped results ranked by relevance.
- When you need full context on a specific symbol — callers, callees, which execution flows it participates in — use `context({name: "symbolName"})`.
- For security review, `explain({target: "fileOrSymbol"})` lists taint findings (source→sink flows; needs `analyze --pdg`).

## Never Do

- NEVER edit a function, class, or method without first running `impact` on it.
- NEVER ignore HIGH or CRITICAL risk warnings from impact analysis.
- NEVER rename symbols with find-and-replace — use `rename` which understands the call graph.
- NEVER commit changes without running `detect_changes()` to check affected scope.

## Resources

| Resource | Use for |
|----------|---------|
| `gitnexus://repo/laptopia/context` | Codebase overview, check index freshness |
| `gitnexus://repo/laptopia/clusters` | All functional areas |
| `gitnexus://repo/laptopia/processes` | All execution flows |
| `gitnexus://repo/laptopia/process/{name}` | Step-by-step execution trace |

## CLI

| Task | Read this skill file |
|------|---------------------|
| Understand architecture / "How does X work?" | `.claude/skills/gitnexus/gitnexus-exploring/SKILL.md` |
| Blast radius / "What breaks if I change X?" | `.claude/skills/gitnexus/gitnexus-impact-analysis/SKILL.md` |
| Trace bugs / "Why is X failing?" | `.claude/skills/gitnexus/gitnexus-debugging/SKILL.md` |
| Rename / extract / split / refactor | `.claude/skills/gitnexus/gitnexus-refactoring/SKILL.md` |
| Tools, resources, schema reference | `.claude/skills/gitnexus/gitnexus-guide/SKILL.md` |
| Index, status, clean, wiki CLI commands | `.claude/skills/gitnexus/gitnexus-cli/SKILL.md` |

<!-- gitnexus:end -->
