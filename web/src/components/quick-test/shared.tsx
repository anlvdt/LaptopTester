"use client";

import React from "react";
import { cn } from "@/components/shared/ui-primitives";

export function MiniStat({ label, value, ok }: { label: string; value: string; ok: boolean }) {
  return (
    <div
      className={cn(
        "rounded-lg border px-3 py-2",
        ok ? "border-[#22C55E]/35 bg-[#F0FDF4] dark:border-emerald-800/35 dark:bg-emerald-950/15" : "border-zinc-200 dark:border-zinc-800 bg-zinc-50 dark:bg-zinc-950"
      )}
    >
      <div className="text-caption uppercase tracking-widest text-[#475569] dark:text-zinc-400 font-semibold">{label}</div>
      <div className="mt-0.5 text-body font-bold text-[#0F172A] dark:text-zinc-100 tnum truncate">{value}</div>
    </div>
  );
}

export function QuickPermissionGate({
  icon,
  title,
  body,
  action,
  onEnable,
}: {
  icon: React.ReactNode;
  title: string;
  body: string;
  action: string;
  onEnable: () => void;
}) {
  return (
    <div className="rounded-[12px] border border-zinc-200 dark:border-zinc-800 bg-white dark:bg-zinc-900 p-5 sm:p-6 shadow-sm">
      <div className="flex items-start gap-4">
        <div className="flex h-12 w-12 shrink-0 items-center justify-center rounded-full border border-brand-100 bg-brand-50 text-brand-700 dark:border-brand-600/35 dark:bg-brand-600/12 dark:text-brand-600">
          {icon}
        </div>
        <div>
          <h3 className="text-body font-semibold text-[#0F172A] dark:text-zinc-100">{title}</h3>
          <p className="mt-1 text-meta leading-relaxed text-[#475569] dark:text-zinc-400">{body}</p>
          <button
            type="button"
            onClick={onEnable}
            className="mt-4 inline-flex h-9 items-center justify-center rounded-lg bg-brand-600 px-3.5 text-meta font-semibold text-[#052E16] transition-colors hover:bg-brand-500"
          >
            {action}
          </button>
        </div>
      </div>
    </div>
  );
}
