import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";

const SITE_URL = "https://app.laptoptester.io.vn";

/** Build localized metadata for a hardware test page from the `testMeta` namespace. */
export async function buildTestMetadata(
  locale: string,
  key: string
): Promise<Metadata> {
  const t = await getTranslations({ locale, namespace: "testMeta" });
  const lang = locale === "en" ? "en" : "vi";
  const title = t(`${key}.title`);
  const description = t(`${key}.description`);
  return {
    title,
    description,
    keywords: [
      ...([
        "display",
        "keyboard",
        "touchpad",
        "camera",
        "microphone",
        "speaker",
        "battery",
        "network",
      ].includes(key)
        ? key === "touchpad"
          ? ["touchpad test", "kiểm tra touchpad", "kiểm tra bàn rê", "trackpad test"]
          : [
              `${key} test`,
              `${key.replace("microphone", "mic").replace("display", "screen").replace("speaker", "speakers")} check`,
              "laptop test",
              "used laptop check",
            ]
        : []),
    ],
    alternates: {
      canonical: `/${lang}/test/${key}`,
      languages: { vi: `/vi/test/${key}`, en: `/en/test/${key}` },
    },
    openGraph: {
      title,
      description,
      url: `${SITE_URL}/${lang}/test/${key}`,
      type: "website",
      siteName: "LaptopTester Web",
    },
  };
}
