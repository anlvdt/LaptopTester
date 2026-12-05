"use client";

import { useEffect } from "react";
import { usePathname } from "next/navigation";

export default function ScrollToTop() {
  const pathname = usePathname();

  useEffect(() => {
    const reset = () => {
      // App-shell model: content scrolls inside #main-content, not window.
      const host = document.getElementById("main-content");
      if (host) host.scrollTop = 0;
      window.scrollTo({ top: 0, left: 0, behavior: "auto" });
    };
    reset();
    const raf = window.requestAnimationFrame(reset);
    const timer = window.setTimeout(reset, 80);
    return () => {
      window.cancelAnimationFrame(raf);
      window.clearTimeout(timer);
    };
  }, [pathname]);

  return null;
}
