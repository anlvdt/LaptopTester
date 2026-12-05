"use client";

import { useEffect } from "react";
import { useParams } from "next/navigation";
import { Link } from "@/i18n/navigation";

const COPY = {
  vi: {
    badge: "Lỗi",
    title: "Đã xảy ra lỗi",
    body: "Không tải được trang này. Thử lại hoặc quay về trang chủ để tiếp tục kiểm tra laptop.",
    retry: "Thử lại",
    home: "Về trang chủ",
    test: "Mở kiểm tra",
    digest: "Mã tham chiếu",
  },
  en: {
    badge: "Error",
    title: "Something went wrong",
    body: "This page could not be loaded. Try again or go home to continue screening your laptop.",
    retry: "Try again",
    home: "Back home",
    test: "Open tests",
    digest: "Reference",
  },
} as const;

export default function LocaleError({
  error,
  reset,
}: {
  error: Error & { digest?: string };
  reset: () => void;
}) {
  const params = useParams();
  const locale = params?.locale === "en" ? "en" : "vi";
  const t = COPY[locale];

  useEffect(() => {
    console.error(error);
  }, [error]);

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
        {error.digest ? (
          <p className="mt-3 font-mono text-caption text-muted-foreground">
            {t.digest}: {error.digest}
          </p>
        ) : null}
        <div className="mt-6 flex flex-wrap gap-3">
          <button
            type="button"
            onClick={() => reset()}
            className="inline-flex min-h-11 items-center justify-center rounded-[8px] bg-[#16A34A] px-4 text-sm font-semibold text-[#052E16] transition-colors hover:bg-brand-500 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 focus-visible:ring-offset-2 dark:focus-visible:ring-offset-zinc-950 cursor-pointer"
          >
            {t.retry}
          </button>
          <Link
            href="/"
            className="inline-flex min-h-11 items-center justify-center rounded-[8px] border border-border bg-background px-4 text-sm font-semibold text-foreground transition-colors hover:bg-muted/50 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 focus-visible:ring-offset-2 dark:focus-visible:ring-offset-zinc-950"
          >
            {t.home}
          </Link>
          <Link
            href="/test"
            className="inline-flex min-h-11 items-center justify-center rounded-[8px] border border-transparent px-4 text-sm font-semibold text-muted-foreground transition-colors hover:border-border hover:bg-muted/40 hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 focus-visible:ring-offset-2 dark:focus-visible:ring-offset-zinc-950"
          >
            {t.test}
          </Link>
        </div>
      </div>
    </div>
  );
}
