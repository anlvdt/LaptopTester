import type { Metadata } from "next";
import Script from "next/script";
import QuickTestClient from "./QuickTestClient";
import { howToSchema } from "@/lib/seo/structuredData";
import { quickTestHowTo } from "@/lib/seo/faqContent";

export async function generateMetadata({
  params,
}: {
  params: Promise<{ locale: string }>;
}): Promise<Metadata> {
  const { locale } = await params;
  const vi = locale !== "en";
  return {
    title: vi
      ? "Sàng lọc laptop 2-3 phút qua trình duyệt"
      : "Quick Test in 2-3 minutes — Laptop screening",
    description: vi
      ? "Sàng lọc nhanh 8 hạng mục laptop mà trình duyệt có thể kiểm tra trong khoảng 2-3 phút: màn hình, bàn phím, touchpad, camera, micro, loa, pin và mạng."
      : "Run an 8-step browser-based laptop screening in about 2-3 minutes: display, keyboard, touchpad, camera, mic, speakers, battery, network, and report.",
  };
}

export default async function QuickTestPage({
  params,
  searchParams,
}: {
  params: Promise<{ locale: string }>;
  searchParams: Promise<{ welcome?: string }>;
}) {
  const { locale } = await params;
  const { welcome } = await searchParams;
  const howTo = quickTestHowTo[locale === "en" ? "en" : "vi"];
  return (
    <>
      <QuickTestClient skipWelcome={welcome === "0"} />
      <Script
        id="quick-howto-jsonld"
        type="application/ld+json"
        dangerouslySetInnerHTML={{
          __html: JSON.stringify(howToSchema(locale === "en" ? "en" : "vi", howTo.name, howTo.description, howTo.steps)),
        }}
      />
    </>
  );
}
