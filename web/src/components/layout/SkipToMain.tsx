"use client";

import { useLocale } from "next-intl";

export function SkipToMain() {
  const locale = useLocale();
  const label = locale === "en" ? "Skip to main content" : "Bỏ qua đến nội dung chính";

  return (
    <a href="#main-content" className="skip-link">
      {label}
    </a>
  );
}
