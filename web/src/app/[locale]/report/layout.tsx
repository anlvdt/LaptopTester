import type { Metadata } from "next";

export async function generateMetadata({
  params,
}: {
  params: Promise<{ locale: string }>;
}): Promise<Metadata> {
  const { locale } = await params;
  const vi = locale !== "en";
  const lang = vi ? "vi" : "en";
  const title = vi ? "Báo cáo kiểm tra laptop" : "Laptop screening report";
  const description = vi
    ? "Báo cáo phiên sàng lọc laptop với điểm tổng, kết quả từng bài kiểm tra, giới hạn trình duyệt và gợi ý tiếp theo."
    : "Laptop screening session report with overall score, per-test results, browser limits, and next-step suggestions.";
  return {
    title,
    description,
    alternates: {
      canonical: `/${lang}/report`,
      languages: { vi: "/vi/report", en: "/en/report" },
    },
    openGraph: {
      title,
      description,
      url: `https://app.laptoptester.io.vn/${lang}/report`,
      type: "website",
      siteName: "LaptopTester Web",
    },
    // Session reports are private per-user data — keep them out of the index.
    robots: { index: false, follow: true },
  };
}

export default function ReportLayout({ children }: { children: React.ReactNode }) {
  return children;
}
