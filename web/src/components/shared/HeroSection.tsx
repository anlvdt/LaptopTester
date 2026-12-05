"use client";

import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { ArrowRight } from "lucide-react";

export default function HeroSection() {
  const t = useTranslations("hero");

  return (
    <section className="relative flex items-center justify-center px-5 pb-10 pt-12 sm:px-8 sm:pb-12 sm:pt-14">
      <div className="mesh-gradient-bg" />

      <div className="relative z-10 mx-auto max-w-4xl text-center">
        <div className="anim-fade-up mb-4 inline-flex h-8 items-center gap-2 rounded-full border border-brand-600/30 bg-brand-600/10 px-3 text-brand-700 dark:text-brand-300">
          <span className="h-1.5 w-1.5 rounded-full bg-brand-600" />
          <span className="text-caption font-bold uppercase tracking-[0.14em]">{t("kicker")}</span>
        </div>

        <h1 className="anim-fade-up anim-d1 text-balance text-display font-bold leading-[1.08] tracking-tight text-foreground">
          {t("titleFull")}
        </h1>

        <p className="anim-fade-up anim-d2 mx-auto mt-4 max-w-2xl text-balance text-body leading-relaxed text-muted-foreground">
          {t("subtitleFull")}
        </p>

        <div className="anim-fade-up anim-d3 mt-7 flex flex-col items-stretch justify-center gap-2.5 sm:flex-row sm:items-center">
          <Link
            href="/test/quick"
            className="inline-flex h-12 w-full items-center justify-center gap-2 rounded-full bg-brand-600 px-7 text-body font-semibold text-white transition-all hover:bg-brand-700 active:bg-[#166534] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 focus-visible:ring-offset-2 sm:w-auto"
          >
            {t("ctaPrimary")}
            <ArrowRight className="h-4 w-4" strokeWidth={2.2} aria-hidden />
          </Link>
          <Link
            href="#tung-muc"
            className="inline-flex h-12 items-center justify-center rounded-full border border-border bg-card px-6 text-body font-semibold text-foreground transition-colors hover:border-brand-600/35 hover:bg-muted/50 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 focus-visible:ring-offset-2"
          >
            {t("ctaEach")}
          </Link>
        </div>

        <div className="anim-fade-up anim-d3 mx-auto mt-6 flex max-w-2xl flex-wrap items-center justify-center gap-x-5 gap-y-2 text-meta font-medium text-muted-foreground">
          <span>{t("opsTime")}</span>
          <span aria-hidden className="h-1 w-1 rounded-full bg-border" />
          <span>{t("opsTests")}</span>
          <span aria-hidden className="h-1 w-1 rounded-full bg-border" />
          <span>{t("opsReport")}</span>
        </div>
      </div>
    </section>
  );
}
