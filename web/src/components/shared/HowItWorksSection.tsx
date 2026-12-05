"use client";

import { useTranslations } from "next-intl";

const STEPS = ["howStep1", "howStep2", "howStep3"] as const;

export default function HowItWorksSection() {
  const t = useTranslations("hero");

  return (
    <section className="mx-auto mt-6 max-w-6xl px-5 sm:px-8">
      {/* Flat horizontal stepper — desktop Navigation parity, no heavy cards */}
      <ol className="grid grid-cols-1 gap-3 sm:grid-cols-3 sm:gap-0 sm:divide-x sm:divide-border">
        {STEPS.map((key, i) => (
          <li key={key} className="flex items-center gap-3 rounded-lg border border-border bg-card px-4 py-3 sm:rounded-none sm:border-0 sm:bg-transparent sm:px-5">
            <span className="flex h-7 w-7 shrink-0 items-center justify-center rounded-md bg-brand-600/15 text-meta font-bold tnum text-brand-700 dark:text-brand-300">
              {i + 1}
            </span>
            <div className="min-w-0">
              <span className="block text-body font-semibold leading-tight text-foreground">{t(key)}</span>
              <span className="mt-0.5 block text-meta leading-snug text-muted-foreground">{t(`${key}Desc`)}</span>
            </div>
          </li>
        ))}
      </ol>
    </section>
  );
}
