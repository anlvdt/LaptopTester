import { Icon } from "@/components/shared/icons";
import { cn } from "@/components/shared/ui-primitives";
import { getDisclaimer, type DisclaimerKind } from "@/lib/disclaimers";

interface DisclaimerBoxProps {
  kind: DisclaimerKind;
  lang: "vi" | "en";
  tone?: "neutral" | "warn" | "brand";
  className?: string;
  compact?: boolean;
}

export function DisclaimerBox({
  kind,
  lang,
  tone = "neutral",
  className,
  compact = false,
}: DisclaimerBoxProps) {
  const copy = getDisclaimer(kind, lang);
  const tones = {
    neutral: "border-border bg-muted/50 text-muted-foreground dark:bg-secondary/50",
    warn: "border-amber-200 bg-amber-50 text-amber-800 dark:border-amber-900/45 dark:bg-amber-950/20 dark:text-amber-200",
    brand: "border-brand-100 bg-brand-50 text-brand-800 dark:border-brand-600/35 dark:bg-brand-600/12 dark:text-brand-600",
  };
  const iconTone = {
    neutral: "text-muted-foreground",
    warn: "text-amber-600 dark:text-amber-300",
    brand: "text-brand-700 dark:text-brand-600",
  };

  return (
    <aside
      className={cn(
        "rounded-lg border leading-relaxed",
        compact ? "px-3 py-2 text-meta" : "p-4 text-meta",
        tones[tone],
        className
      )}
    >
      <div className="flex items-start gap-2.5">
        <Icon.Info size={compact ? 14 : 16} className={cn("mt-0.5 shrink-0", iconTone[tone])} />
        <div className="min-w-0">
          <div className="font-bold text-foreground">{copy.title}</div>
          <p className={cn(compact ? "mt-0.5" : "mt-1")}>{copy.body}</p>
          {copy.points && copy.points.length > 0 && (
            <ul className={cn("list-disc pl-4", compact ? "mt-1 space-y-0.5" : "mt-2 space-y-1")}>
              {copy.points.map((point) => (
                <li key={point}>{point}</li>
              ))}
            </ul>
          )}
        </div>
      </div>
    </aside>
  );
}
