import React from "react";
import { Icon } from "./icons";

export const cn = (...xs: (string | undefined | null | boolean)[]) => xs.filter(Boolean).join(" ");

// ---------- Button ----------
interface ButtonProps extends React.ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: "primary" | "secondary" | "ghost" | "danger" | "success" | "outline";
  size?: "sm" | "md" | "lg" | "xl";
  leftIcon?: React.ReactNode;
  rightIcon?: React.ReactNode;
  as?: React.ElementType;
}

export const Button = React.forwardRef<HTMLButtonElement, ButtonProps>(({
  variant = "primary",
  size = "md",
  className = "",
  as: As = "button",
  leftIcon,
  rightIcon,
  children,
  ...rest
}, ref) => {
  // Desktop Theme.Buttons parity: radius 6, disabled 0.4, hover/pressed states.
  // Brand fill is #16A34A; text-on-accent is white (desktop TextOnAccent).
  const base =
    "inline-flex items-center justify-center gap-2 rounded-md font-medium transition-all select-none cursor-pointer focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-brand-600 disabled:opacity-40 disabled:cursor-not-allowed";
  const sizes = {
    sm: "min-h-9 px-3 text-meta",
    md: "min-h-11 px-4 text-body font-semibold",
    lg: "min-h-12 px-5 text-body font-semibold",
    xl: "min-h-14 px-7 text-body font-semibold",
  };
  const variants = {
    primary: "bg-brand-600 text-white hover:bg-brand-700 active:bg-[#166534] shadow-sm",
    secondary: "bg-secondary text-foreground border border-border hover:bg-muted active:bg-muted",
    ghost: "bg-transparent text-foreground hover:bg-muted",
    danger: "bg-[#DC2626] text-white hover:bg-[#EF4444] dark:bg-[#F87171] dark:text-[#450A0A] dark:hover:opacity-90",
    success: "bg-[#3D9B6A] text-white hover:bg-[#15803D]",
    outline: "bg-transparent text-brand-700 dark:text-brand-500 border border-brand-600 hover:bg-brand-50 dark:hover:bg-brand-600/10",
  };
  return (
    <As ref={ref} className={cn(base, sizes[size], variants[variant], className)} {...rest}>
      {leftIcon}
      {children}
      {rightIcon}
    </As>
  );
});
Button.displayName = "Button";

// ---------- Card (desktop Card: bg-card, 1px border, radius 8) ----------
type CardProps = React.HTMLAttributes<HTMLDivElement>;

export const Card: React.FC<CardProps> = ({ className = "", children, ...rest }) => {
  return (
    <div
      className={cn("bg-card border border-border rounded-lg transition-colors duration-200", className)}
      {...rest}
    >
      {children}
    </div>
  );
};

// ---------- Badge / Pill ----------
interface BadgeProps extends React.HTMLAttributes<HTMLSpanElement> {
  tone?: "neutral" | "brand" | "ok" | "warn" | "bad";
  size?: "sm" | "md";
  leftIcon?: React.ReactNode;
}

export const Badge: React.FC<BadgeProps> = ({ tone = "neutral", size = "md", children, leftIcon, className = "" }) => {
  const tones = {
    neutral: "bg-muted text-muted-foreground border-border",
    brand: "bg-brand-50 dark:bg-brand-600/12 text-brand-700 dark:text-brand-500 border-brand-100 dark:border-brand-600/35",
    ok: "bg-[#F0FDF4] dark:bg-emerald-950/20 text-[#15803D] dark:text-emerald-400 border-[#DCFCE7] dark:border-emerald-900/30",
    warn: "bg-[#FFFBEB] dark:bg-amber-950/20 text-[#B45309] dark:text-amber-400 border-[#FEF3C7] dark:border-amber-900/30",
    bad: "bg-[#FEF2F2] dark:bg-rose-950/20 text-[#B91C1C] dark:text-rose-400 border-[#FEE2E2] dark:border-rose-900/30",
  };
  const sizes = {
    sm: "text-caption h-6 px-2 gap-1",
    md: "text-meta h-7 px-2.5 gap-1.5",
  };
  return (
    <span className={cn("inline-flex items-center rounded-full border font-medium transition-colors duration-200", tones[tone], sizes[size], className)}>
      {leftIcon}
      {children}
    </span>
  );
};

// ---------- StatusChip ----------
interface StatusChipProps {
  status: "pass" | "warn" | "fail" | "pending" | "active";
  label?: string;
}

export const StatusChip: React.FC<StatusChipProps> = ({ status, label }) => {
  const map = {
    pass: { tone: "ok" as const, icon: <Icon.Check size={14} />, fallback: "Đạt" },
    warn: { tone: "warn" as const, icon: <Icon.Alert size={14} />, fallback: "Cần lưu ý" },
    fail: { tone: "bad" as const, icon: <Icon.X size={14} />, fallback: "Lỗi" },
    pending: { tone: "neutral" as const, icon: <Icon.Clock size={14} />, fallback: "Chờ" },
    active: {
      tone: "brand" as const,
      icon: <span className="relative inline-block w-2 h-2 rounded-full bg-brand-600 pulse-dot" />,
      fallback: "Đang chạy",
    },
  };
  const m = map[status] || map.pending;
  return <Badge tone={m.tone} leftIcon={m.icon}>{label || m.fallback}</Badge>;
};

// ---------- Progress Bar ----------
interface ProgressBarProps {
  value: number;
  max?: number;
  className?: string;
  tone?: "brand" | "ok" | "warn";
}

export const ProgressBar: React.FC<ProgressBarProps> = ({ value, max = 100, className = "", tone = "brand" }) => {
  const pct = Math.max(0, Math.min(100, (value / max) * 100));
  const tones = {
    brand: "bg-brand-600",
    ok: "bg-[#16A34A] dark:bg-[#22C55E]",
    warn: "bg-[#F59E0B]",
  };
  return (
    <div className={cn("h-1.5 w-full bg-muted rounded-full overflow-hidden transition-colors duration-200", className)}>
      <div
        className={cn("h-full transition-all duration-500 ease-out rounded-full", tones[tone])}
        style={{ width: `${pct}%` }}
      />
    </div>
  );
};

// ---------- Gauge (circular score) ----------
// Verdict thresholds/colors mirror the desktop QuickTestScoreEngine:
// ≥80 ok #3D9B6A · ≥50 warn #F59E0B · <50 bad #EF4444 · brand #16A34A.
interface GaugeProps {
  value: number;
  label?: string;
  size?: number;
  tone?: "ok" | "warn" | "bad" | "brand";
}

export const Gauge: React.FC<GaugeProps> = ({ value = 0, label, size = 224, tone }) => {
  const v = Math.max(0, Math.min(100, value));
  const auto = v >= 80 ? "ok" : v >= 50 ? "warn" : "bad";
  const t = tone || auto;
  const colorMap = {
    ok: "#10B981",
    warn: "#F59E0B",
    bad: "#EF4444",
    brand: "#16A34A",
  };
  const r = (size - 18) / 2;
  const C = 2 * Math.PI * r;
  const dash = (v / 100) * C;
  return (
    <div className="relative inline-flex items-center justify-center select-none" style={{ width: size, height: size }}>
      <svg width={size} height={size} viewBox={`0 0 ${size} ${size}`}>
        <circle cx={size / 2} cy={size / 2} r={r} fill="none" stroke="#E2E8F0" className="stroke-[#E2E8F0] dark:stroke-zinc-800" strokeWidth="10" />
        <circle
          cx={size / 2}
          cy={size / 2}
          r={r}
          fill="none"
          stroke={colorMap[t]}
          strokeWidth="10"
          strokeLinecap="round"
          strokeDasharray={`${dash} ${C - dash}`}
          strokeDashoffset={C / 4}
          transform={`rotate(-90 ${size / 2} ${size / 2})`}
          style={{ transition: "stroke-dasharray 1.2s cubic-bezier(.2,.7,.2,1)" }}
        />
      </svg>
      <div className="absolute inset-0 flex flex-col items-center justify-center">
        <div className="text-score font-semibold tnum tracking-tight leading-none text-foreground">
          {Math.round(v)}
        </div>
        {label && <div className="mt-1.5 text-caption font-semibold uppercase tracking-widest text-muted-foreground">{label}</div>}
      </div>
    </div>
  );
};

// ---------- Skeleton ----------
export const Skeleton: React.FC<{ className?: string }> = ({ className = "" }) => {
  return <div className={cn("skeleton rounded-md", className)} />;
};

// ---------- Permission Explainer ----------
interface PermissionExplainerProps {
  open: boolean;
  title: string;
  body: string;
  contextLabel?: string;
  allowLabel?: string;
  cancelLabel?: string;
  onAllow: () => void;
  onCancel: () => void;
  icon?: React.ReactNode;
}

export const PermissionExplainer: React.FC<PermissionExplainerProps> = ({
  open,
  title,
  body,
  contextLabel,
  allowLabel,
  cancelLabel,
  onAllow,
  onCancel,
  icon,
}) => {
  const allowRef = React.useRef<HTMLButtonElement>(null);

  React.useEffect(() => {
    if (!open) return;
    const prev = document.activeElement as HTMLElement | null;
    allowRef.current?.focus();
    return () => { prev?.focus(); };
  }, [open]);

  React.useEffect(() => {
    if (!open) return;
    const handler = (e: KeyboardEvent) => {
      if (e.key === "Escape") onCancel();
    };
    window.addEventListener("keydown", handler);
    return () => window.removeEventListener("keydown", handler);
  }, [open, onCancel]);

  if (!open) return null;
  return (
    <div
      className="fixed inset-0 z-50 flex items-end sm:items-center justify-center bg-[#0F172A]/25 dark:bg-black/45 px-4 py-6"
      onClick={onCancel}
    >
      <div
        role="dialog"
        aria-modal="true"
        aria-labelledby="perm-dialog-title"
        className="w-full max-w-md bg-white dark:bg-zinc-900 rounded-[12px] border border-[#E2E8F0] dark:border-zinc-800 shadow-xl p-6 transition-colors duration-200"
        onClick={(e) => e.stopPropagation()}
      >
        {contextLabel && (
          <div className="mb-3 text-caption uppercase tracking-[0.16em] text-[#64748B] dark:text-zinc-500 font-semibold">
            {contextLabel}
          </div>
        )}
        <div className="flex items-start gap-4">
          <div className="shrink-0 w-11 h-11 rounded-full bg-brand-50 dark:bg-brand-600/12 text-brand-700 dark:text-brand-600 flex items-center justify-center border border-brand-100 dark:border-brand-600/35">
            {icon || <Icon.ShieldCheck size={22} />}
          </div>
          <div className="min-w-0">
            <h3 id="perm-dialog-title" className="text-body font-semibold text-foreground">{title}</h3>
            <p className="mt-1.5 text-body text-[#64748B] dark:text-zinc-400 leading-relaxed">{body}</p>
          </div>
        </div>
        <div className="mt-6 flex items-center gap-2 justify-end">
          <Button variant="ghost" onClick={onCancel}>
            {cancelLabel || "Huỷ"}
          </Button>
          <Button ref={allowRef} variant="primary" onClick={onAllow} leftIcon={<Icon.Check size={16} />}>
            {allowLabel || "Cho phép"}
          </Button>
        </div>
      </div>
    </div>
  );
};

// ---------- PageHeader ----------
interface PageHeaderProps {
  title: string;
  subtitle?: string;
  kicker?: string;
  right?: React.ReactNode;
}

export const PageHeader: React.FC<PageHeaderProps> = ({ title, subtitle, kicker, right }) => {
  return (
    <div className="mb-6 flex flex-col gap-3 sm:mb-7 sm:flex-row sm:items-end sm:gap-6">
      <div className="min-w-0 flex-1">
        {kicker && (
          <div className="mb-1.5 text-caption font-semibold uppercase tracking-[0.14em] text-muted-foreground">
            {kicker}
          </div>
        )}
        <h1 className="text-2xl sm:text-page font-bold leading-tight tracking-tight text-foreground">
          {title}
        </h1>
        {subtitle && <p className="mt-2 max-w-2xl text-body leading-relaxed text-muted-foreground">{subtitle}</p>}
      </div>
      {right && <div className="shrink-0">{right}</div>}
    </div>
  );
};
