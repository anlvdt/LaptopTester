"use client";

import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { TEST_CATALOG } from "@/lib/data/testCatalog";
import { Icon } from "@/components/shared/icons";

export default function TestsGrid() {
  const t = useTranslations("tests");

  return (
    <section id="tung-muc" className="mx-auto mt-4 max-w-6xl scroll-mt-24 px-5 sm:mt-6 sm:px-8">
      <div className="mb-5">
        <div className="min-w-0 max-w-2xl">
          <h2 className="text-title font-bold tracking-tight text-foreground sm:text-title">
            {t("title")}
          </h2>
          <p className="mt-1.5 text-body leading-relaxed text-muted-foreground">{t("subtitle")}</p>
        </div>
      </div>

      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
        {TEST_CATALOG.map(({ key, href, icon: TestIcon }) => (
          <Link
            key={key}
            href={href}
            className="bento-card group flex min-h-[132px] flex-col p-4 text-left transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 focus-visible:ring-offset-2 dark:focus-visible:ring-offset-[#121212]"
          >
            <div className="flex items-start justify-between">
              <div className="app-icon-tile transition-colors group-hover:border-brand-600/35 group-hover:bg-brand-600/15">
                <TestIcon className="h-5 w-5" />
              </div>
              <span className="inline-flex items-center gap-1 text-caption text-muted-foreground">
                <Icon.Clock className="h-3 w-3" />
                <span className="font-mono tnum">{t(`${key}.duration`)}</span>
              </span>
            </div>

            <div className="mt-4 text-body font-semibold tracking-tight text-foreground">
              {t(`${key}.name`)}
            </div>
            <div className="mt-1 flex-1 text-meta leading-snug text-muted-foreground">
              {t(`${key}.description`)}
            </div>
          </Link>
        ))}
      </div>
    </section>
  );
}
