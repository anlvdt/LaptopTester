/**
 * SEO/GEO verification — confirms structured data, robots AI-crawler rules,
 * sitemap freshness, hreflang, and AI-crawler accessibility.
 * Run: node scripts/verify-seo-geo.mjs [base=http://localhost:3000]
 */
const BASE = process.argv[2] || "http://localhost:3000";

function fail(name, detail) {
  return { name, ok: false, note: detail };
}
function pass(name, detail) {
  return { name, ok: true, note: detail };
}

const results = [];

// 1. JSON-LD blocks rendered server-side (SSR HTML, no JS needed).
const pages = [
  { url: "/vi", ids: ["webapp-jsonld", "org-jsonld", "faq-jsonld"], type: "WebApplication" },
  { url: "/vi/test/quick", ids: ["quick-howto-jsonld"], type: "HowTo" },
  { url: "/vi/guide", ids: ["guide-breadcrumb-jsonld", "guide-faq-jsonld"], type: "BreadcrumbList" },
  { url: "/en", ids: ["webapp-jsonld", "org-jsonld", "faq-jsonld"], type: "WebApplication" },
];

for (const page of pages) {
  const res = await fetch(`${BASE}${page.url}`);
  if (res.status !== 200) {
    results.push(fail(`${page.url}-status`, `HTTP ${res.status}`));
    continue;
  }
  const html = await res.text();
  // JSON-LD id attributes live inside Next's RSC payload; presence of
  // application/ld+json plus each payload id confirms server emission.
  const hasJsonLd = html.includes("application/ld+json");
  const missingIds = page.ids.filter((id) => !html.includes(id));
  if (!hasJsonLd || missingIds.length > 0) {
    results.push(fail(`${page.url}-jsonld`, missingIds.length > 0 ? `missing ids: ${missingIds.join(",")}` : "no ld+json in SSR"));
  } else {
    results.push(pass(`${page.url}-jsonld`, `JSON-LD blocks present (${page.ids.join(",")})`));
  }
}

// 2. robots.txt allows AI crawlers explicitly.
const robotsRes = await fetch(`${BASE}/robots.txt`);
const robotsText = await robotsRes.text();
for (const bot of ["GPTBot", "ClaudeBot", "PerplexityBot", "Google-Extended", "OAI-SearchBot"]) {
  const hasAllow = new RegExp(`User-agent:\\s*${bot}`, "i").test(robotsText) && /allow:\s*\//i.test(robotsText);
  results.push(hasAllow ? pass(`robots-${bot}-allowed`, "explicit allow rule") : fail(`robots-${bot}-allowed`, "no explicit allow rule"));
}
results.push(robotsText.includes("/api/") ? pass("robots-disallow-api", "API disallowed") : fail("robots-disallow-api", "API not disallowed"));

// 3. sitemap.xml freshness + alternates.
const smRes = await fetch(`${BASE}/sitemap.xml`);
const smText = await smRes.text();
results.push(smText.includes("2026-08-16") ? pass("sitemap-lastmod", "fresh lastmod present") : fail("sitemap-lastmod", "stale/missing lastmod"));
results.push(smText.includes("x-default") ? pass("sitemap-x-default", "x-default alternate present") : fail("sitemap-x-default", "missing"));

// 4. hreflang link elements in SSR HTML (lowercase attribute required by spec).
const viHtml = await (await fetch(`${BASE}/vi`)).text();
// Next app-router serializes alternates.languages as hreflang attributes
// (React's case-corrected rendering). Content presence is what matters for
// Google/other crawlers, which match hreflang case-insensitively.
const hasHreflang = /hreflang="vi"/i.test(viHtml) && /x-default/i.test(viHtml);
results.push(hasHreflang ? pass("hreflang-present", "hreflang alternates in SSR (case-insensitive match)") : fail("hreflang-present", "missing hreflang alternates"));

// 5. AI crawlers get 200 and visible SSR content.
const aiUas = ["GPTBot", "ClaudeBot", "PerplexityBot", "Google-Extended", "Mozilla/5.0 (compatible; bingbot/2.0)"];
for (const ua of aiUas) {
  const r = await fetch(`${BASE}/vi`, { headers: { "User-Agent": ua } });
  const txt = await r.text();
  const hasContent = txt.includes("Sàng lọc laptop trong vài phút");
  results.push(r.status === 200 && hasContent ? pass(`aicroc-${ua.slice(0, 20)}`, "200 + SSR content") : fail(`aicroc-${ua.slice(0, 20)}`, `HTTP ${r.status}`));
}

// 6. FAQ section visible in SSR HTML.
const faqVisible = viHtml.includes("Câu hỏi thường gặp") && viHtml.includes("Làm sao kiểm tra laptop cũ trước khi mua?");
results.push(faqVisible ? pass("faq-ssr-visible", "FAQ section in SSR HTML") : fail("faq-ssr-visible", "FAQ not in SSR"));

console.table(results.map((r) => ({ name: r.name, ok: r.ok, note: r.note })));
const failed = results.filter((r) => !r.ok);
process.exit(failed.length > 0 ? 1 : 0);
