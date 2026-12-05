# Codex Workflow For Laptopia

Status: active  
Source: OpenAI Codex best practices, adapted for Laptopia  
Last reviewed: 2026-06-03

## 1. Prompt Shape

Every substantial task should be framed with:

- Goal: the outcome to ship.
- Context: relevant files, routes, screenshots, logs, or docs.
- Constraints: claim boundaries, architecture rules, safety requirements, and localization needs.
- Done when: tests, visual checks, or behavior that must pass before completion.

For example:

```text
Goal: fix quick speaker test so it cannot auto-pass.
Context: src/app/[locale]/test/quick/QuickTestClient.tsx and docs/diagnostics-protocol.md.
Constraints: speaker evidence is user-confirmed only; keep vi/en copy in sync.
Done when: build/lint pass and Browser shows confirm buttons disabled until tone playback.
```

## 2. Reasoning And Planning

Use low-friction execution for small, obvious edits. Use plan-first work for:

- changes touching multiple test modes;
- security or redirect logic;
- diagnostic scoring or evidence boundaries;
- production-readiness audits;
- domain, deployment, DNS, or external account actions.

For ambiguous tasks, ask Codex to interview the user or draft a plan before editing. Long work should track status with a checklist and end with explicit verification.

## 3. Durable Guidance

Keep repository-specific guidance in `AGENTS.md`. Keep specialized protocols in `docs/`.

Recommended docs:

- `docs/diagnostics-protocol.md`: diagnostic claim boundaries and evidence levels.
- `docs/codex-workflow.md`: how Codex should work in this repo.
- `docs/code-review.md`: review rubric for `/review` and PR checks.

When the same Codex mistake occurs twice, update the smallest durable guide that would have prevented it.

## 4. Verification Loop

Use the narrowest useful check while editing. Before completion, choose the right verification set:

- Copy-only or docs-only: `npm run lint` if source files changed; otherwise `git diff --check`.
- UI and flow: `npm run lint`, `npm run build`, targeted `npm run test:e2e:diagnostics -- -g "<case>"`, and Browser visual checks.
- Diagnostics scoring/report logic: `npm run test:diagnostics`; add targeted Playwright when the user-facing flow or evidence copy changes.
- API/security/redirects: `npm run lint`, `npm run build`, and `npm run test:security`.
- Broad production changes: `npm run verify` plus relevant `npm run test:e2e` coverage and Browser light/dark/mobile checks.

Always report checks that could not be run.

## 5. Browser Testing

Use the in-app Browser for local UI verification when frontend behavior changes.

Minimum visual coverage:

- affected route in the current locale;
- light and dark mode when colors or layout changed;
- mobile viewport when responsive layout changed;
- permission gates for camera and microphone if media flow changed;
- keyboard, speaker, and touchpad interaction states when diagnostic logic changed.

## 6. External Context

Use MCP or official sources for dynamic or externally owned facts. Examples:

- OpenAI/Codex guidance: official OpenAI developer docs.
- Web standards: W3C, WHATWG, MDN, RFCs, or ISO pages.
- Security practice: OWASP primary sources.
- Product comparisons: official product pages first, then clearly labeled third-party context.

Do not rely on model memory for current facts that can change.

## 7. Completion Report

Final responses should include:

- what changed;
- why it matters;
- exact checks run;
- notable limits or follow-up risk;
- commit/push details when requested.
