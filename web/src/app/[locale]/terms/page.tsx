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
    title: vi ? "Điều khoản sử dụng" : "Terms of Service",
    description: vi
      ? "Điều khoản sử dụng LaptopTester Web — công cụ sàng lọc laptop trên trình duyệt, không bảo hành tình trạng máy."
      : "LaptopTester Web Terms of Service — browser-based laptop screening tool, not a device-condition warranty.",
  };
}

export default async function TermsPage() {
  const t = await getTranslations("staticPages.terms");

  return (
    <StaticInfoPage
      title={t("title")}
      paragraphs={[t("p1"), t("p2"), t("p3"), t("p4"), t("p5"), t("p6")]}
    />
  );
}
