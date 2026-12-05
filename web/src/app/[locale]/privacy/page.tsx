import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import StaticInfoPage from "@/components/shared/StaticInfoPage";

export async function generateMetadata({
  params,
}: {
  params: Promise<{ locale: string }>;
}): Promise<Metadata> {
  const { locale } = await params;
  const vi = locale !== "en";
  return {
    title: vi ? "Quyền riêng tư" : "Privacy",
    description: vi
      ? "Chính sách quyền riêng tư của LaptopTester Web — xử lý cục bộ và các ngoại lệ request mạng được ghi rõ."
      : "LaptopTester Web privacy policy — local processing and clearly documented network request exceptions.",
  };
}

export default async function PrivacyPage() {
  const t = await getTranslations("staticPages.privacy");

  return (
    <StaticInfoPage
      title={t("title")}
      paragraphs={[t("p1"), t("p2"), t("p3"), t("p4"), t("p5"), t("p6")]}
    />
  );
}
