"use client";

import { useTranslations, useLocale } from "next-intl";
import { Link, useRouter, usePathname } from "@/i18n/navigation";
import BrandMark from "@/components/layout/BrandMark";

export default function Footer() {
  const t = useTranslations("footer");
  const locale = useLocale();
  const router = useRouter();
  const pathname = usePathname();

  const switchLocale = (next: "vi" | "en") => {
    router.replace(pathname || "/", { locale: next });
  };

  if (pathname.includes("/test/quick")) return null;

  return (
    <footer className="mt-10 shrink-0 border-t border-border bg-card">
      <div className="mx-auto flex max-w-6xl flex-col gap-5 px-5 py-6 sm:flex-row sm:items-center sm:justify-between sm:px-8">
        <div className="flex items-center gap-2 text-meta text-muted-foreground">
          <BrandMark className="h-7 w-7 rounded-md" />
          <span>© {new Date().getFullYear()} LaptopTester. {t("copyright")}</span>
        </div>

        <div className="flex flex-wrap items-center gap-x-1 gap-y-1 text-meta text-muted-foreground">
          <Link href="/about" className="inline-flex h-10 items-center px-2 hover:text-foreground">
            {t("about")}
          </Link>
          <Link href="/guide" className="inline-flex h-10 items-center px-2 hover:text-foreground">
            {t("guide")}
          </Link>
          <Link href="/report" className="inline-flex h-10 items-center px-2 hover:text-foreground">
            {t("report")}
          </Link>
          <Link href="/contact" className="inline-flex h-10 items-center px-2 hover:text-foreground">
            {t("contact")}
          </Link>
          <Link href="/privacy" className="inline-flex h-10 items-center px-2 hover:text-foreground">
            {t("privacy")}
          </Link>
          <Link href="/terms" className="inline-flex h-10 items-center px-2 hover:text-foreground">
            {t("terms")}
          </Link>
          <div className="ml-1 inline-flex h-10 items-center rounded-full border border-border p-0.5 text-caption">
            <button
              type="button"
              onClick={() => switchLocale("vi")}
              className={`h-9 px-3 rounded-full font-medium leading-none cursor-pointer ${
                locale === "vi" ? "bg-muted text-foreground" : "hover:text-foreground"
              }`}
            >
              VI
            </button>
            <button
              type="button"
              onClick={() => switchLocale("en")}
              className={`h-9 px-3 rounded-full font-medium leading-none cursor-pointer ${
                locale === "en" ? "bg-muted text-foreground" : "hover:text-foreground"
              }`}
            >
              EN
            </button>
          </div>
        </div>
      </div>
    </footer>
  );
}
