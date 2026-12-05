"use client";
 
import { usePathname as useNextPathname } from "next/navigation";
import { useState, useEffect } from "react";
import { useTranslations, useLocale } from "next-intl";
import { Menu, X, Sun, Moon } from "lucide-react";
import { Link, useRouter, usePathname } from "@/i18n/navigation";
import BrandMark from "@/components/layout/BrandMark";
 
type NavLink = { href: string; label: string };
 
export default function Navbar() {
  const t = useTranslations("nav");
  const pathname = usePathname();
  const rawPathname = useNextPathname();
  const router = useRouter();
  const locale = useLocale();
  const [mobileOpen, setMobileOpen] = useState(false);
  const [theme, setTheme] = useState<"light" | "dark">("dark");

  // Theme source of truth is <html>.dark + localStorage["theme"]; light-mode
  // surfaces for the scroll host are CSS-scoped in globals.css.
  const applyThemeColor = (mode: "light" | "dark") => {
    const color = mode === "dark" ? "#121212" : "#F4F6F5";
    const metas = document.querySelectorAll('meta[name="theme-color"]');
    if (metas.length === 0) {
      const meta = document.createElement("meta");
      meta.setAttribute("name", "theme-color");
      meta.setAttribute("content", color);
      document.head.appendChild(meta);
      return;
    }
    metas.forEach((meta) => meta.setAttribute("content", color));
  };

  useEffect(() => {
    const saved = localStorage.getItem("theme") as "light" | "dark" | null;
    // Desktop-parity default: dark unless the user explicitly chose light.
    const isDark = saved !== "light";
    const initial = isDark ? "dark" : "light";
    window.setTimeout(() => setTheme(initial), 0);
    document.documentElement.classList.toggle("dark", isDark);
    applyThemeColor(initial);
  }, []);

  const toggleTheme = () => {
    const next = theme === "light" ? "dark" : "light";
    setTheme(next);
    localStorage.setItem("theme", next);
    document.documentElement.classList.toggle("dark", next === "dark");
    applyThemeColor(next);
  };
 
  useEffect(() => {
    window.setTimeout(() => setMobileOpen(false), 0);
  }, [rawPathname]);
 
  useEffect(() => {
    if (!mobileOpen) return;
    const h = (e: KeyboardEvent) => e.key === "Escape" && setMobileOpen(false);
    window.addEventListener("keydown", h);
    return () => window.removeEventListener("keydown", h);
  }, [mobileOpen]);
 
  // Lock the actual scroll host (#main-content) — body is already overflow-hidden.
  useEffect(() => {
    const host = document.getElementById("main-content");
    if (mobileOpen) {
      document.body.style.overflow = "hidden";
      if (host) host.style.overflow = "hidden";
    } else {
      document.body.style.overflow = "";
      if (host) host.style.overflow = "";
    }
    return () => {
      document.body.style.overflow = "";
      if (host) host.style.overflow = "";
    };
  }, [mobileOpen]);
 
  const links: NavLink[] = [
    { href: "/test", label: t("screening") },
    { href: "/report", label: t("report") },
  ];
 
  const isActive = (href: string) => {
    const p = pathname || "/";
    const path = href.split("?")[0];
    if (path === "/test") {
      return p === "/test" || (p.startsWith("/test/") && !p.startsWith("/test/quick"));
    }
    return p === path || p.startsWith(path + "/");
  };

  if (pathname.includes("/test/quick")) {
    return null;
  }

  // Support dark themes.
  const tk = {
    header: "bg-card/80 dark:bg-[#030303]/80 border-b border-border backdrop-blur-md",
    logoText: "text-foreground font-bold tracking-tight",
    navIdle: "text-muted-foreground hover:text-foreground hover:bg-muted/50 dark:hover:bg-secondary/40",
    navActive: "text-foreground bg-muted dark:bg-[#121212] border border-border/50",
    toggleWrap: "border-border bg-card dark:border-border dark:bg-[#0d0e11]",
    toggleIdle: "text-muted-foreground hover:text-foreground",
    toggleActive: "bg-muted dark:bg-[#121212] text-foreground",
    mobileBtn: "border-border text-muted-foreground hover:bg-muted/40",
    mobileDrawerBg: "bg-card border-border dark:bg-[#030303]",
    mobileLink: "text-foreground hover:bg-muted/40",
    mobileLabel: "text-muted-foreground font-sans",
  };
 
  const switchLocale = (next: "vi" | "en") => {
    router.replace(pathname || "/", { locale: next });
  };
  
  return (
    <>
      <header className={`sticky top-0 z-50 ${tk.header}`}>
        <div className="mx-auto max-w-6xl px-5 sm:px-8 h-16 flex items-center gap-4 sm:gap-6 min-w-0">
          {/* Logo */}
          <Link
            href="/"
            className="-ml-2 flex min-h-11 items-center gap-2 rounded-lg border border-transparent px-2 group shrink-0 transition-colors hover:bg-muted/40 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 focus-visible:ring-offset-2 dark:focus-visible:ring-offset-[#030303]"
          >
            <BrandMark className="h-8 w-8 rounded-md" />
            <span className={`text-base font-bold tracking-normal ${tk.logoText}`}>
              LaptopTester<span className="hidden min-[420px]:inline"> Web</span>
            </span>
          </Link>
  
          {/* Desktop nav */}
          <nav className="hidden lg:flex items-center gap-1.5 ml-2">
            {links.map((l) => (
              <Link
                key={l.href}
                href={l.href}
                className={`min-h-11 px-4 inline-flex items-center rounded-full text-meta font-semibold tracking-wide transition-all ${
                  isActive(l.href) ? tk.navActive : tk.navIdle
                }`}
              >
                {l.label}
              </Link>
            ))}
          </nav>
  
          {/* Right cluster — one 44px row; inner lang chips stay shorter than the pill */}
          <div className="ml-auto flex h-11 items-center gap-2 justify-end shrink-0">
            <button
              type="button"
              onClick={toggleTheme}
              className={`inline-flex h-11 w-11 shrink-0 items-center justify-center rounded-full border transition-all cursor-pointer hover:border-brand-600/30 max-[359px]:hidden ${tk.mobileBtn}`}
              aria-label={t("toggleTheme")}
            >
              {theme === "light" ? <Moon className="w-4 h-4" /> : <Sun className="w-4 h-4" />}
            </button>

            <div className={`hidden h-11 sm:inline-flex items-center border rounded-full p-0.5 text-caption ${tk.toggleWrap}`}>
              <button
                type="button"
                onClick={() => switchLocale("vi")}
                aria-pressed={locale === "vi"}
                className={`h-10 px-3 rounded-full font-bold leading-none transition-all cursor-pointer ${
                  locale === "vi" ? tk.toggleActive : tk.toggleIdle
                }`}
              >
                VI
              </button>
              <button
                type="button"
                onClick={() => switchLocale("en")}
                aria-pressed={locale === "en"}
                className={`h-10 px-3 rounded-full font-bold leading-none transition-all cursor-pointer ${
                  locale === "en" ? tk.toggleActive : tk.toggleIdle
                }`}
              >
                EN
              </button>
            </div>

            <Link
              href="/test/quick"
              className="inline-flex h-11 items-center justify-center px-4 sm:px-5 rounded-full bg-brand-600 text-white hover:bg-brand-700 active:bg-[#166534] text-sm font-semibold leading-none whitespace-nowrap transition-all focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 focus-visible:ring-offset-2 dark:focus-visible:ring-offset-[#030303]"
            >
              <span className="sm:hidden">{t("startTestShort")}</span>
              <span className="hidden sm:inline">{t("startTest")}</span>
            </Link>
 
            {/* Mobile toggle */}
            <button
              type="button"
              onClick={() => setMobileOpen((v) => !v)}
              aria-label={mobileOpen ? t("closeMenu") : t("openMenu")}
              aria-expanded={mobileOpen}
              className={`lg:hidden inline-flex h-11 w-11 items-center justify-center rounded-full border transition-colors cursor-pointer ${tk.mobileBtn}`}
            >
              {mobileOpen ? <X className="w-4 h-4" /> : <Menu className="w-4 h-4" />}
            </button>
          </div>
        </div>
      </header>

      {/* Mobile drawer */}
      {mobileOpen && (
        <div
          className="lg:hidden fixed inset-0 z-40 top-16 bg-foreground/20 dark:bg-black/35"
          onClick={() => setMobileOpen(false)}
        >
          <div
            className={`absolute top-0 inset-x-0 border-b p-4 max-h-[calc(100dvh-4rem)] overflow-y-auto ${tk.mobileDrawerBg}`}
            onClick={(e) => e.stopPropagation()}
          >
            <ul className="space-y-1 mb-3">
              {links.map((l) => (
                <li key={l.href}>
                  <Link
                    href={l.href}
                    className={`flex min-h-11 items-center px-3 text-body font-medium rounded-lg transition-colors ${tk.mobileLink}`}
                  >
                    {l.label}
                  </Link>
                </li>
              ))}
            </ul>
            <div className="flex items-center gap-2 px-1 pt-3 border-t border-border">
              <span className={`text-caption uppercase tracking-[0.14em] font-medium ${tk.mobileLabel}`}>
                {t("language")}
              </span>
              <div className={`ml-auto inline-flex h-10 items-center border rounded-full p-0.5 text-caption ${tk.toggleWrap}`}>
                <button
                  type="button"
                  onClick={() => switchLocale("vi")}
                  className={`h-9 px-3 rounded-full font-medium cursor-pointer ${
                    locale === "vi" ? tk.toggleActive : tk.toggleIdle
                  }`}
                >
                  VI
                </button>
                <button
                  type="button"
                  onClick={() => switchLocale("en")}
                  className={`h-9 px-3 rounded-full font-medium cursor-pointer ${
                    locale === "en" ? tk.toggleActive : tk.toggleIdle
                  }`}
                >
                  EN
                </button>
              </div>
            </div>
            <div className="flex items-center gap-2 px-1 pt-3 mt-3 border-t border-border">
              <span className={`text-caption uppercase tracking-[0.14em] font-medium ${tk.mobileLabel}`}>
                {t("theme")}
              </span>
              <button
                type="button"
                onClick={toggleTheme}
                className={`ml-auto inline-flex h-10 items-center justify-center px-3 rounded-full border text-meta font-semibold transition-colors cursor-pointer ${tk.mobileBtn}`}
              >
                {theme === "light" ? (
                  <>
                    <Moon className="w-3.5 h-3.5 mr-1.5" />
                    {t("darkMode")}
                  </>
                ) : (
                  <>
                    <Sun className="w-3.5 h-3.5 mr-1.5" />
                    {t("lightMode")}
                  </>
                )}
              </button>
            </div>
          </div>
        </div>
      )}
    </>
  );
}
