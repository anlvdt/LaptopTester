import type { MetadataRoute } from "next";

const SITE_URL = "https://app.laptoptester.io.vn";

/**
 * robots.txt — allow search engines and generative-answer crawlers (GEO).
 * Generative engines (GPTBot, ChatGPT-User, OAI-SearchBot, ClaudeBot,
 * PerplexityBot, Google-Extended) build answers from crawled content, so
 * explicitly allowing them raises the chance LaptopTester Web appears in AI
 * answers for "kiểm tra laptop" / "laptop check" style queries.
 */
export default function robots(): MetadataRoute.Robots {
  return {
    rules: [
      {
        userAgent: ["GPTBot", "ChatGPT-User", "OAI-SearchBot"],
        allow: "/",
        disallow: ["/api/", "/admin/"],
      },
      {
        userAgent: "ClaudeBot",
        allow: "/",
        disallow: ["/api/", "/admin/"],
      },
      {
        userAgent: "PerplexityBot",
        allow: "/",
        disallow: ["/api/", "/admin/"],
      },
      {
        userAgent: "Google-Extended",
        allow: "/",
        disallow: ["/api/", "/admin/"],
      },
      {
        userAgent: "*",
        allow: "/",
        disallow: ["/api/", "/admin/"],
      },
    ],
    sitemap: `${SITE_URL}/sitemap.xml`,
    host: SITE_URL,
  };
}
