import fs from "node:fs";
import path from "node:path";

const root = process.cwd();
const read = (file) => fs.readFileSync(path.join(root, file), "utf8");
const navbar = read("src/components/layout/Navbar.tsx");
const footer = read("src/components/layout/Footer.tsx");
const sitemap = read("src/app/sitemap.ts");
const home = read("src/app/[locale]/page.tsx");
const tests = read("tests/laptopia.spec.ts");

function assert(condition, message) {
  if (!condition) throw new Error(message);
}

assert(!fs.existsSync(path.join(root, "src/app/[locale]/tools")), "Handover/tools routes must be deleted");
assert(!fs.existsSync(path.join(root, "src/components/shared/IntentHub.tsx")), "IntentHub must be deleted");
assert(!fs.existsSync(path.join(root, "src/components/shared/IntentPresetCards.tsx")), "Buy/sell presets must be deleted");
assert(!fs.existsSync(path.join(root, "src/components/shared/SellerListingKit.tsx")), "Seller listing kit must be deleted");
assert(!fs.existsSync(path.join(root, "src/lib/data/handoverChecklist.ts")), "Handover checklist data must be deleted");
assert(!home.includes("IntentHub"), "Home must not mount buy/sell suggestions");
assert(navbar.includes('{ href: "/test", label: t("screening") }'), "Navbar must keep the test hub in primary navigation");
assert(navbar.includes('href="/test/quick"') && navbar.includes('t("startTest")'), "Navbar must keep Quick Test as the primary CTA");
assert(!navbar.includes("/tools/handover"), "Navbar must not expose handover");
assert(!navbar.includes("usedLaptop"), "Navbar must not keep a used-laptop layer");
assert(!footer.includes('href="/tools"'), "Footer must not link to tools");
assert(!sitemap.includes("/tools/handover"), "Sitemap must not include handover");
assert(tests.includes("removed tool URLs are not part of the product"), "Playwright coverage for removed routes is required");
assert(tests.includes("/vi/tools/handover"), "Playwright must assert the handover URL is gone");

console.log("Practical-scope regression checks passed.");
