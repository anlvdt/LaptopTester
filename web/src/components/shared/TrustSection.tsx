"use client";

import { useTranslations } from "next-intl";
import { Zap, ShieldCheck, Sparkles } from "lucide-react";

type Item = { key: "noInstallShort" | "privateShort" | "freeShort"; icon: typeof Zap };

const ITEMS: Item[] = [
  { key: "noInstallShort", icon: Zap },
  { key: "privateShort", icon: ShieldCheck },
  { key: "freeShort", icon: Sparkles },
];

export default function TrustSection() {
  const t = useTranslations("trust");

  // Single-row trust bar: icon + one-line claim each, no card chrome.
  return (
    <section className="mx-auto mt-8 max-w-6xl px-5 sm:px-8">
      <div className="grid grid-cols-1 gap-4 border-y border-border py-5 sm:grid-cols-3 sm:gap-6">
        {ITEMS.map(({ key, icon: Icon }) => (
          <div key={key} className="flex items-start gap-3">
            <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-md border border-border bg-card text-brand-600 dark:text-brand-500">
              <Icon className="h-4 w-4" strokeWidth={1.6} />
            </span>
            <div className="min-w-0">
              <div className="text-body font-semibold leading-tight text-foreground">{t(`${key}.title`)}</div>
              <div className="mt-0.5 text-meta leading-snug text-muted-foreground">{t(`${key}.desc`)}</div>
            </div>
          </div>
        ))}
      </div>
    </section>
  );
}
