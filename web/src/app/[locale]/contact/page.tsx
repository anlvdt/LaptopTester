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
    title: vi ? "Liên hệ" : "Contact",
    description: vi ? "Liên hệ đội ngũ LaptopTester Web." : "Contact the LaptopTester Web team.",
  };
}

export default async function ContactPage() {
  const t = await getTranslations("staticPages.contact");

  return (
    <StaticInfoPage
      title={t("title")}
      paragraphs={[t("p1"), t("p2")]}
    />
  );
}
