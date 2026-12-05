import { getLocale } from "next-intl/server";
import { Link } from "@/i18n/navigation";

const COPY = {
  vi: {
    badge: "404",
    title: "Không tìm thấy trang",
    body: "Đường dẫn này không tồn tại hoặc đã được di chuyển. Quay về trang chủ hoặc mở phần kiểm tra laptop.",
    home: "Về trang chủ",
    test: "Mở kiểm tra",
  },
  en: {
    badge: "404",
    title: "Page not found",
    body: "This path does not exist or has moved. Go home or open the laptop test hub.",
    home: "Back home",
    test: "Open tests",
  },
} as const;

export default async function LocaleNotFound() {
  const locale = (await getLocale()) === "en" ? "en" : "vi";
  const t = COPY[locale];

  return (
    <div className="mx-auto max-w-3xl px-5 sm:px-8 py-12">
      <div className="rounded-[8px] border border-border bg-card p-6 sm:p-8">
        <span className="inline-flex items-center rounded-full border border-[#16A34A]/35 bg-[#16A34A]/10 px-2.5 py-1 text-meta font-semibold text-[#16A34A]">
          {t.badge}
        </span>
        <h1 className="mt-4 text-page font-bold tracking-tight text-[#0F172A] dark:text-zinc-100">
          {t.title}
        </h1>
        <p className="mt-3 text-body leading-relaxed text-[#64748B] dark:text-zinc-400">
          {t.body}
        </p>
        <div className="mt-6 flex flex-wrap gap-3">
          <Link
            href="/"
            className="inline-flex min-h-11 items-center justify-center rounded-[8px] bg-[#16A34A] px-4 text-sm font-semibold text-[#052E16] transition-colors hover:bg-brand-500 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 focus-visible:ring-offset-2 dark:focus-visible:ring-offset-zinc-950"
          >
            {t.home}
          </Link>
          <Link
            href="/test"
            className="inline-flex min-h-11 items-center justify-center rounded-[8px] border border-border bg-background px-4 text-sm font-semibold text-foreground transition-colors hover:bg-muted/50 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 focus-visible:ring-offset-2 dark:focus-visible:ring-offset-zinc-950"
          >
            {t.test}
          </Link>
        </div>
      </div>
    </div>
  );
}
