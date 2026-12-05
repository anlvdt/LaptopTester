/**
 * Runs after the HTML is loaded and before React hydrates.
 * Next.js 16 / React 19 reject raw <script> (and beforeInteractive Script)
 * inside components, so boot work that used to live in RootLayout lives here.
 */

try {
  const theme = localStorage.getItem("theme");
  // Desktop-parity default: dark unless the user explicitly chose light.
  document.documentElement.classList.toggle("dark", theme !== "light");
} catch {
  document.documentElement.classList.add("dark");
}

function scrollHost(): HTMLElement | null {
  return document.getElementById("main-content");
}

function scrollToHash(smooth: boolean) {
  const host = scrollHost();
  if (!host) return;
  let raw = location.hash.replace(/^#/, "");
  const q = raw.indexOf("?");
  if (q >= 0) raw = raw.slice(0, q);
  if (!raw) return;
  let el: HTMLElement | null = null;
  try {
    el = document.getElementById(decodeURIComponent(raw));
  } catch {
    return;
  }
  if (!el) return;
  el.focus?.({ preventScroll: true });
  const top = el.getBoundingClientRect().top - host.getBoundingClientRect().top + host.scrollTop - 80;
  host.scrollTo({ top: Math.max(0, top), behavior: smooth ? "smooth" : "auto" });
}

window.addEventListener("hashchange", () => {
  scrollToHash(true);
});
const hashPoll = window.setInterval(() => {
  if (scrollHost()) {
    window.clearInterval(hashPoll);
    scrollToHash(false);
  }
}, 80);
window.setTimeout(() => window.clearInterval(hashPoll), 8000);

if ("serviceWorker" in navigator && !/^(localhost|127\.0\.0\.1|0\.0\.0\.0)$/.test(location.hostname)) {
  window.addEventListener("load", () => {
    navigator.serviceWorker.register("/sw.js").catch(() => undefined);
  });
}
