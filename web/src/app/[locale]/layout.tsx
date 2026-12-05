import type { Metadata } from "next";
import { NextIntlClientProvider } from "next-intl";
import { getMessages } from "next-intl/server";
import { notFound } from "next/navigation";
import { routing } from "@/i18n/routing";
import Navbar from "@/components/layout/Navbar";
import Footer from "@/components/layout/Footer";
import MainThemeWrapper from "@/components/layout/MainThemeWrapper";
import ScrollToTop from "@/components/layout/ScrollToTop";
import { SkipToMain } from "@/components/layout/SkipToMain";
import OpenOnLaptopBanner from "@/components/shared/OpenOnLaptopBanner";
import { SetLangAttribute } from "./SetLangAttribute";

type Props = {
  children: React.ReactNode;
  params: Promise<{ locale: string }>;
};

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const { locale } = await params;
  const vi = locale !== "en";
  return {
    title: vi
      ? "LaptopTester Web — Sàng lọc laptop qua trình duyệt"
      : "LaptopTester Web — Browser-based laptop screening",
    description: vi
      ? "Sàng lọc màn hình, bàn phím, camera, micro, loa, pin và mạng ngay trên trình duyệt. Không cần cài đặt; giới hạn dữ liệu được nêu rõ."
      : "Browser-based screening for display, keyboard, camera, mic, speakers, battery, and network. No install required; browser limits are clearly labeled.",
    openGraph: {
      locale: vi ? "vi_VN" : "en_US",
      title: vi
        ? "LaptopTester Web — Sàng lọc laptop qua trình duyệt"
        : "LaptopTester Web — Browser-based laptop screening",
      description: vi
        ? "Sàng lọc màn hình, bàn phím, camera, micro, loa, touchpad, pin và mạng qua trình duyệt; giới hạn dữ liệu được nêu rõ."
        : "Browser-based screening for display, keyboard, camera, mic, speakers, touchpad, battery, and network, with clearly labeled browser limits.",
    },
    alternates: {
      canonical: `/${locale}`,
      languages: {
        vi: "/vi",
        en: "/en",
        "x-default": "/vi",
      },
    },
  };
}

export default async function LocaleLayout({ children, params }: Props) {
  const { locale } = await params;

  if (!routing.locales.includes(locale as "vi" | "en")) {
    notFound();
  }

  const messages = await getMessages();

  return (
    <NextIntlClientProvider messages={messages}>
      <SetLangAttribute locale={locale} />
      <SkipToMain />
      <ScrollToTop />
      <Navbar />
      <OpenOnLaptopBanner />
      <MainThemeWrapper>
        <div className="flex min-h-0 flex-1 flex-col">{children}</div>
        <Footer />
      </MainThemeWrapper>
    </NextIntlClientProvider>
  );
}
