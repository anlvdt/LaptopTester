import assert from "node:assert/strict";
import { readFileSync } from "node:fs";

const read = (file) => readFileSync(new URL(`../${file}`, import.meta.url), "utf8");
const home = read("src/app/[locale]/page.tsx");
const wrapper = read("src/components/layout/MainThemeWrapper.tsx");
const footer = read("src/components/layout/Footer.tsx");
const localeLayout = read("src/app/[locale]/layout.tsx");
const css = read("src/app/globals.css");

assert.doesNotMatch(home, /AdUnit|Affiliate|IntentHub|handover/, "Home must stay focused on laptop checks");
assert.match(wrapper, /id="main-content"/, "Scroll/theme host #main-content must stay stable");
assert.match(wrapper, /min-h-full/, "Scroll host inner column must fill the viewport so short pages can pin the footer");
assert.match(localeLayout, /flex-1/, "Page content must grow so the footer sits at the bottom of short screens");
assert.doesNotMatch(footer, /mt-24/, "Footer must not use leftover top margin that floats it mid-viewport");
assert.match(css, /html:not\(\.dark\) #main-content/, "Light-mode surface must be CSS-scoped to #main-content when root is not dark");
assert.doesNotMatch(css, /\.app-light\s*\{/, "Legacy JS-toggled .app-light layer must stay removed");

console.log("Focused home contrast regression checks passed.");
