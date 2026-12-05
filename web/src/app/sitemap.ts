import type { MetadataRoute } from "next";

const SITE_URL = "https://app.laptoptester.io.vn";
const LAST_MODIFIED = new Date("2026-08-17T00:00:00.000Z");
const LOCALES = ["vi", "en"] as const;

const routes = [
  { path: "", priority: 1, changeFrequency: "weekly" },
  { path: "/test", priority: 0.9, changeFrequency: "weekly" },
  { path: "/test/quick", priority: 0.9, changeFrequency: "weekly" },
  { path: "/test/display", priority: 0.8, changeFrequency: "monthly" },
  { path: "/test/keyboard", priority: 0.8, changeFrequency: "monthly" },
  { path: "/test/touchpad", priority: 0.8, changeFrequency: "monthly" },
  { path: "/test/camera", priority: 0.8, changeFrequency: "monthly" },
  { path: "/test/microphone", priority: 0.8, changeFrequency: "monthly" },
  { path: "/test/speaker", priority: 0.8, changeFrequency: "monthly" },
  { path: "/test/battery", priority: 0.8, changeFrequency: "monthly" },
  { path: "/test/network", priority: 0.8, changeFrequency: "monthly" },
  { path: "/about", priority: 0.62, changeFrequency: "monthly" },
  { path: "/guide", priority: 0.7, changeFrequency: "monthly" },
  { path: "/privacy", priority: 0.45, changeFrequency: "yearly" },
  { path: "/terms", priority: 0.45, changeFrequency: "yearly" },
  { path: "/contact", priority: 0.35, changeFrequency: "yearly" },
] as const;

export default function sitemap(): MetadataRoute.Sitemap {
  return routes.flatMap((route) =>
    LOCALES.map((locale) => ({
      url: `${SITE_URL}/${locale}${route.path}`,
      lastModified: LAST_MODIFIED,
      changeFrequency: route.changeFrequency,
      priority: route.priority,
      alternates: {
        languages: Object.fromEntries(
          [
            ...LOCALES.map((alternateLocale) => [
              alternateLocale,
              `${SITE_URL}/${alternateLocale}${route.path}`,
            ]),
            ["x-default", `${SITE_URL}/vi${route.path}`],
          ],
        ),
      },
    })),
  );
}
