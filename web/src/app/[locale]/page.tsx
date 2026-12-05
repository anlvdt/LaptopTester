import type { Metadata } from "next";
import Script from "next/script";
import HeroSection from "@/components/shared/HeroSection";
import TestsGrid from "@/components/shared/TestsGrid";
import FaqSection from "@/components/shared/FaqSection";
import { homeFaqItems } from "@/lib/seo/faqContent";
import {
  webApplicationSchema,
  organizationSchema,
  faqSchema,
} from "@/lib/seo/structuredData";

export async function generateMetadata({
  params,
}: {
  params: Promise<{ locale: string }>;
}): Promise<Metadata> {
  const { locale } = await params;
  const vi = locale !== "en";
  return {
    title: vi
      ? "LaptopTester Web — Sàng lọc laptop qua trình duyệt"
      : "LaptopTester Web — Browser-based laptop screening",
    description: vi
      ? "Sàng lọc màn hình, bàn phím, camera, micro, loa, touchpad, pin và mạng qua trình duyệt. Không cần cài đặt; giới hạn dữ liệu được nêu rõ."
      : "Browser-based screening for display, keyboard, camera, mic, speakers, touchpad, battery, and network. No install required; browser limits are clearly labeled.",
    keywords: vi
      ? [
          "kiểm tra laptop",
          "kiểm tra laptop cũ",
          "test laptop",
          "kiểm tra màn hình",
          "kiểm tra bàn phím",
          "kiểm tra webcam",
          "điểm chết màn hình",
          "kiểm tra pin laptop",
          "LaptopTester",
        ]
      : [
          "laptop test",
          "used laptop check",
          "dead pixel test",
          "keyboard test",
          "screen test",
          "webcam check",
          "laptop battery check",
          "LaptopTester",
        ],
  };
}

export default async function HomePage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  const lang = locale === "en" ? "en" : "vi";
  return (
    <main className="overflow-hidden pb-12">
      {/* Layer 1: browser screening is the primary journey. */}
      <HeroSection />
      <TestsGrid />
      <FaqSection locale={lang} />
      <Script
        id="webapp-jsonld"
        type="application/ld+json"
        dangerouslySetInnerHTML={{ __html: JSON.stringify(webApplicationSchema()) }}
      />
      <Script
        id="org-jsonld"
        type="application/ld+json"
        dangerouslySetInnerHTML={{ __html: JSON.stringify(organizationSchema()) }}
      />
      <Script
        id="faq-jsonld"
        type="application/ld+json"
        dangerouslySetInnerHTML={{ __html: JSON.stringify(faqSchema(homeFaqItems[lang])) }}
      />
    </main>
  );
}
