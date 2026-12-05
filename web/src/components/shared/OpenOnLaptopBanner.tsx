"use client";

import { useCallback, useEffect, useState } from "react";
import { useLocale } from "next-intl";
import { usePathname } from "@/i18n/navigation";
import { Check, Copy, Laptop, X } from "lucide-react";
import { cn } from "@/components/shared/ui-primitives";

const DISMISS_KEY = "laptopia-dismiss-open-on-laptop-v1";

/** Routes where opening on the sold laptop matters most. */
function isScreeningPath(pathname: string | null): boolean {
  if (!pathname) return true;
  const p = pathname.replace(/^\/(vi|en)(?=\/|$)/, "") || "/";
  if (p === "/" || p === "") return true;
  return (
    p.startsWith("/test") ||
    p.startsWith("/report") ||
    p.startsWith("/guide")
  );
}

function detectHandheld(): boolean {
  if (typeof navigator === "undefined" || typeof window === "undefined") return false;
  const ua = navigator.userAgent || "";
  const mobileUa =
    /Android.*Mobile|iPhone|iPod|webOS|BlackBerry|IEMobile|Opera Mini|Mobile.*Firefox|Windows Phone/i.test(
      ua,
    ) ||
    (/Android/i.test(ua) && /Mobile/i.test(ua)) ||
    (/iPad|Tablet/i.test(ua) && window.innerWidth < 1024);
  const narrowTouch =
    window.innerWidth < 640 &&
    (navigator.maxTouchPoints > 0 || /Mobi/i.test(ua));
  return mobileUa || narrowTouch;
}

function isDismissed(): boolean {
  try {
    return localStorage.getItem(DISMISS_KEY) === "1";
  } catch {
    return false;
  }
}

interface OpenOnLaptopBannerProps {
  className?: string;
  /** Force show (tests) */
  forceShow?: boolean;
}

export default function OpenOnLaptopBanner({ className, forceShow = false }: OpenOnLaptopBannerProps) {
  const locale = useLocale();
  const lang = locale === "en" ? "en" : "vi";
  const pathname = usePathname();
  const [visible, setVisible] = useState(false);
  const [copied, setCopied] = useState(false);

  useEffect(() => {
    // Defer to avoid set-state-in-effect lint / hydration mismatch (UA + localStorage are client-only).
    const timer = window.setTimeout(() => {
      if (forceShow) {
        setVisible(true);
        return;
      }
      if (isDismissed() || !isScreeningPath(pathname)) {
        setVisible(false);
        return;
      }
      setVisible(detectHandheld());
    }, 0);
    return () => window.clearTimeout(timer);
  }, [pathname, forceShow]);

  const dismiss = useCallback(() => {
    setVisible(false);
    try {
      localStorage.setItem(DISMISS_KEY, "1");
    } catch {
      /* ignore */
    }
  }, []);

  const copyLink = useCallback(async () => {
    const url = typeof window !== "undefined" ? window.location.href : "";
    if (!url) return;
    try {
      if (navigator.clipboard?.writeText) {
        await navigator.clipboard.writeText(url);
      } else {
        const ta = document.createElement("textarea");
        ta.value = url;
        ta.setAttribute("readonly", "");
        ta.style.position = "fixed";
        ta.style.opacity = "0";
        document.body.appendChild(ta);
        ta.select();
        document.execCommand("copy");
        ta.remove();
      }
      setCopied(true);
      window.setTimeout(() => setCopied(false), 1800);
    } catch {
      setCopied(false);
    }
  }, []);

  if (!visible) return null;

  const copy = {
    vi: {
      title: "Mở trang này trên laptop đang bán",
      body: "Hãy chạy bài kiểm tra trên chính laptop được đánh giá để kết quả phản ánh đúng thiết bị đó, thay vì chạy trên điện thoại.",
      copy: "Copy link",
      copied: "Đã copy",
      dismiss: "Đã hiểu",
      aria: "Gợi ý mở LaptopTester Web trên laptop",
    },
    en: {
      title: "Open this page on the laptop being sold",
      body: "Run checks on the laptop being assessed so the observations apply to that device, rather than to your phone.",
      copy: "Copy link",
      copied: "Copied",
      dismiss: "Got it",
      aria: "Suggestion to open LaptopTester Web on the laptop",
    },
  }[lang];

  return (
    <div
      role="region"
      aria-label={copy.aria}
      data-testid="open-on-laptop-banner"
      className={cn(
        "border-b border-amber-200/90 bg-amber-50 text-amber-950 dark:border-amber-900/50 dark:bg-amber-950/40 dark:text-amber-100",
        className,
      )}
    >
      <div className="mx-auto flex max-w-6xl flex-col gap-3 px-4 py-3 sm:flex-row sm:items-center sm:gap-4 sm:px-8">
        <div className="flex min-w-0 flex-1 items-start gap-3">
          <div className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-[8px] border border-amber-300/80 bg-white/80 text-amber-800 dark:border-amber-800 dark:bg-amber-950/60 dark:text-amber-200">
            <Laptop className="h-4 w-4" strokeWidth={1.8} aria-hidden />
          </div>
          <div className="min-w-0">
            <div className="text-body font-bold leading-snug tracking-tight">{copy.title}</div>
            <p className="mt-0.5 text-meta leading-relaxed text-amber-900/90 dark:text-amber-100/85">
              {copy.body}
            </p>
          </div>
        </div>
        <div className="flex shrink-0 flex-wrap items-center gap-2 sm:justify-end">
          <button
            type="button"
            data-testid="open-on-laptop-copy"
            onClick={copyLink}
            className="inline-flex min-h-10 items-center justify-center gap-1.5 rounded-[8px] border border-amber-400/70 bg-white px-3 text-meta font-bold text-amber-950 transition-colors hover:bg-amber-100/80 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 dark:border-amber-700 dark:bg-amber-900/50 dark:text-amber-50 dark:hover:bg-amber-900/80"
          >
            {copied ? <Check className="h-3.5 w-3.5" /> : <Copy className="h-3.5 w-3.5" />}
            {copied ? copy.copied : copy.copy}
          </button>
          <button
            type="button"
            data-testid="open-on-laptop-dismiss"
            onClick={dismiss}
            className="inline-flex min-h-10 min-w-10 items-center justify-center gap-1.5 rounded-[8px] border border-transparent px-3 text-meta font-semibold text-amber-900/80 transition-colors hover:border-amber-300 hover:bg-white/50 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 dark:text-amber-100/80 dark:hover:border-amber-700 dark:hover:bg-amber-900/40"
            aria-label={copy.dismiss}
          >
            <X className="h-4 w-4 sm:hidden" aria-hidden />
            <span className="hidden sm:inline">{copy.dismiss}</span>
          </button>
        </div>
      </div>
    </div>
  );
}
