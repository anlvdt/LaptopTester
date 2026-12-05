import { getTranslations } from "next-intl/server";
import { breadcrumbSchema } from "@/lib/seo/structuredData";

/** Breadcrumb structured data for a detailed test page (SEO/GEO). */
export default async function TestPageJsonLd({
  locale,
  testKey,
}: {
  locale: string;
  testKey: string;
}) {
  const lang = locale === "en" ? "en" : "vi";
  const t = await getTranslations({ locale, namespace: "tests" });
  const homeName = lang === "vi" ? "Trang chủ" : "Home";
  const data = breadcrumbSchema(lang, [
    { name: homeName, path: "" },
    { name: t("title"), path: "/test" },
    { name: t(`${testKey}.name`), path: `/test/${testKey}` },
  ]);
  return (
    <script
      type="application/ld+json"
      dangerouslySetInnerHTML={{ __html: JSON.stringify(data) }}
    />
  );
}
