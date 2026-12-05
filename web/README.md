# LaptopTester Web (`web/`)

**Vietnamese-first browser-based laptop screening** (`https://app.laptoptester.io.vn`) — part of the unified open-source **[LaptopTester](https://github.com/anlvdt/LaptopTester)** repository. Run guided checks for display, keyboard, touchpad, camera, microphone, speakers, battery, and network before a purchase or personal check — no install, no ads, and no tracking.

## Disclaimer

Laptopia is a **screening** tool, not a laboratory diagnostic suite. Results are browser-observable or user-confirmed only. The product does **not** certify hardware health, prove specs, or replace professional inspection. Prefer language such as “observed,” “estimated,” “user confirmed,” and “not available in browser.” See `docs/diagnostics-protocol.md`.

## Stack

- Next.js 16 (App Router), React 19, TypeScript
- next-intl (`vi` default, `en`)
- Tailwind CSS 4 + design tokens in `src/app/globals.css`
- Playwright + Node regression scripts

## Local development

```bash
npm install
npm run dev
# optional: npm run dev -- --hostname 127.0.0.1 --port 3000
```

Open [http://localhost:3000](http://localhost:3000) (default locale routes under `/vi`).

## Verify

Before shipping production behavior:

```bash
npm run verify
```

Runs lint, build, and diagnostics / software / security / affiliate (and related) regressions. For UI and test-flow changes, also run:

```bash
npm run test:e2e:diagnostics
# or
npm run test:e2e
```

## Deploy (iNET / cPanel)

Preferred path when SSH is unavailable:

```bash
npm run publish:inet
```

This builds a standalone package ZIP under `deploy/releases/` and prints (and saves) cPanel Terminal commands to upload, backup, extract, and restart. Full runbook: **`docs/inet-publish.md`**.

Optional SSH auto-deploy only if `INET_SSH_*` env is configured and the host accepts SSH — do not invent credentials or force SSH when the port is refused.

After deploy, smoke-check:

```bash
curl -I https://laptopia.io.vn/vi
# when /api/health exists:
# curl -I https://laptopia.io.vn/api/health
```

## Agent / contributor guide

See **`AGENTS.md`** for product context, engineering rules, deploy checklist, verification expectations, and review priorities.

Design system notes: **`design.md`**.

## License

Released under the [PolyForm Noncommercial License 1.0.0](../LICENSE).
