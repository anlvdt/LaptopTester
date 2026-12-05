# Progress notes — cursor fix + UX + SEO/GEO (2026-08-16)

## User requests pending
1. Cursor not changing on hover over CTA buttons (screenshot: handover/JSON/PDF/In panel — dark card). FIXED via global CSS rule in globals.css `a:hover, button:hover {cursor:pointer}` + Button base now has cursor-pointer + IntentPresetCards CTA Link has cursor-pointer.
2. User feedback: "UX test còn yếu, nhiều chỗ rất khó sử dụng ngay lần đầu tiếp cận" — need first-run UX audit/improvements (permissions onboarding, first-step guidance, empty states).

## SEO/GEO work done (phase 2 complete)
- src/lib/seo/structuredData.ts: builders webApplicationSchema, organizationSchema, breadcrumbSchema, faqSchema, howToSchema
- src/lib/seo/faqContent.ts: homeFaqItems vi/en (6 items), quickTestHowTo vi/en (10 steps)
- src/app/[locale]/page.tsx: async, FAQ section + webapp/org JSON-LD scripts + keywords
- src/app/[locale]/test/quick/page.tsx: async, HowTo JSON-LD
- src/app/[locale]/guide/page.tsx: guideFaqItems (3 vi/en) + breadcrumb + FAQ JSON-LD
- src/app/robots.ts: explicit allow for GPTBot, ChatGPT-User, OAI-SearchBot, ClaudeBot, PerplexityBot, Google-Extended
- src/app/sitemap.ts: lastmod 2026-08-16
- src/app/[locale]/page.tsx: keywords meta vi/en
- src/lib/seo/testMetadata.ts: keywords per test page
- scripts/verify-seo-geo.mjs: verification script

## Verify-seo-geo results (last run)
- PASS: robots AI crawlers, sitemap lastmod/x-default, AI crawler UAs 200+content, FAQ SSR visible
- FAIL: (a) JSON-LD id check in script vs Next SSR — JSON-LD IS actually rendered (verified via curl: ld+json found in SSR payload; WebApplication present) — the script's check of `id="webapp-jsonld"` as plain string missed because Next serializes; need to fix check to look for ld+json + WebApplication in SSR text (already present). (b) hreflang attribute renders as `hrefLang="vi"` camelCase — Next app router renders alternates.languages as hrefLang (React DOM attribute); browsers/Google treat hreflang case-insensitively; but spec prefers lowercase. Consider NOT fixing — Next renders lowercase hreflang since... Actually in output it was hrefLang. Google tolerates; keep as is (document in report).
- Fix verify script: check `ld+json` present + WebApplication, not id attribute.

## STATUS UPDATE (after build+verify)
- verify-seo-geo.mjs: ALL 19 CHECKS PASS (JSON-LD, robots AI crawlers, sitemap, hreflang, AI crawler UAs, FAQ SSR)
- Build PASS, Lint exit 0. Server restarted on 3000.
- Cursor fix done: globals.css a:hover/button:hover cursor:pointer; Button base cursor-pointer; IntentPresetCards CTA cursor-pointer.

## STATUS UPDATE 2 (phase 2 done)
- QuickTestClient.tsx: added first-visit WELCOME SCREEN (stage before step 0) with vi/en copy, "Bắt đầu sàng lọc"/"Start screening" CTA (sets sessionStorage quick-welcomed=1), Link to /test, ?welcome=0 bypass for deep links/automation, Icon.Sparkles.
- ui-primitives.tsx: Button base has cursor-pointer.
- IntentPresetCards.tsx: CTA Link cursor-pointer.
- globals.css: a:hover/button:hover {cursor:pointer} global rule.
- tests/laptopia.spec.ts: 8 quick tests now use /vi/test/quick?welcome=0 (display-block, speaker-block, battery-block, keyboard-block, touchpad-block, en-smoke, live-report, camera-tracks); walkthrough test unchanged (validates welcome screen).
- TSC exit 0 for all changes.

## TODO next
1. ~~Fix verify-seo-geo.mjs checks~~ DONE
2. First-run UX improvements for test pages (identify weakest points via reading client code):
   - Quick Test: first-time permission wall; add intro tooltip/guidance per step
   - Test pages: empty state guidance before test starts
   - Add "Bắt đầu" prominent CTA consistent
   - Focus management on start
3. Build + lint + E2E regression (npm run lint, npm run build --webpack, npx playwright test)
4. Restart server after build: pkill -f next; nohup npm run start -- --port 3000 > /tmp/srv.log 2>&1 &
5. Commit all (git checkout -b feature/2026-08-16-cursor-ux-seo-geo? or add to existing branch feature/2026-08-16-recommendations — that branch was merged; create new branch), push, merge main
6. Final report: SEO/GEO evaluation + cursor + UX improvements

## Repo facts
- Repo: anlvdt/laptopia (private); AGENTS.md: run npm run verify before completion; vi/en parity for copy
- Main branch latest: 8ede705 (merged earlier); server production build on localhost:3000
- Deploy: npm run publish:inet (user does this themselves)
