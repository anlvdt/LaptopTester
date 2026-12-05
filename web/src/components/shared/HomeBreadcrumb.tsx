"use client";

import Link from "next/link";
import { useLocale } from "next-intl";
import { ChevronRight, Home } from "lucide-react";
import { cn } from "@/components/shared/ui-primitives";

interface HomeBreadcrumbProps {
  current: string;
  items?: Array<{
    label: string;
    href: string;
  }>;
  className?: string;
}

export function HomeBreadcrumb({ current, items = [], className }: HomeBreadcrumbProps) {
  const locale = useLocale();
  const lang = locale === "en" ? "en" : "vi";
  const localizedHref = (href: string) => {
    if (/^https?:\/\//.test(href)) return href;
    const normalized = href.startsWith("/") ? href : `/${href}`;
    if (normalized === `/${locale}` || normalized.startsWith(`/${locale}/`)) {
      return normalized;
    }
    return `/${locale}${normalized === "/" ? "" : normalized}`;
  };

  return (
    <nav
      aria-label={lang === "vi" ? "Điều hướng trang" : "Page navigation"}
      className={cn(
        "mb-5 flex min-h-10 items-center gap-1 text-meta text-muted-foreground",
        className,
      )}
    >
      <Link
        href={`/${locale}`}
        className="inline-flex min-h-10 items-center gap-1.5 rounded-md px-2 font-medium transition-colors hover:bg-muted hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 focus-visible:ring-offset-2"
      >
        <Home className="h-3.5 w-3.5" aria-hidden="true" />
        <span>{lang === "vi" ? "Trang chủ" : "Home"}</span>
      </Link>
      {items.map((item) => (
        <span key={`${item.href}-${item.label}`} className="contents">
          <ChevronRight className="h-3.5 w-3.5 shrink-0 text-border" aria-hidden="true" />
          <Link
            href={localizedHref(item.href)}
            className="inline-flex min-h-10 min-w-0 items-center rounded-md px-2 font-medium transition-colors hover:bg-muted hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 focus-visible:ring-offset-2"
          >
            <span className="truncate">{item.label}</span>
          </Link>
        </span>
      ))}
      <ChevronRight className="h-3.5 w-3.5 shrink-0 text-border" aria-hidden="true" />
      <span className="min-w-0 truncate px-1 font-medium text-foreground">
        {current}
      </span>
    </nav>
  );
}
