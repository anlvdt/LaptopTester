import fs from "node:fs";
import path from "node:path";

const root = process.cwd();
const aboutPath = path.join(root, "src/app/[locale]/about/page.tsx");
const guidePath = path.join(root, "src/app/[locale]/guide/page.tsx");
const footerPath = path.join(root, "src/components/layout/Footer.tsx");
const sitemapPath = path.join(root, "src/app/sitemap.ts");
const viMessagesPath = path.join(root, "src/i18n/messages/vi.json");
const enMessagesPath = path.join(root, "src/i18n/messages/en.json");

const about = fs.readFileSync(aboutPath, "utf8");
const guide = fs.readFileSync(guidePath, "utf8");
const footer = fs.readFileSync(footerPath, "utf8");
const sitemap = fs.readFileSync(sitemapPath, "utf8");
const viMessages = fs.readFileSync(viMessagesPath, "utf8");
const enMessages = fs.readFileSync(enMessagesPath, "utf8");

function assert(condition, message) {
  if (!condition) {
    throw new Error(message);
  }
}

assert(about.includes("LaptopTester Web là công cụ kiểm tra laptop thực dụng"), "About page needs practical Vietnamese positioning");
assert(about.includes("LaptopTester Web is a practical laptop screening tool"), "About page needs practical English positioning");
assert(about.includes("Dành cho ai?"), "About page must identify target audiences");
assert(about.includes("Nói đúng mức bằng chứng"), "About page must explain evidence discipline");
assert(about.includes("Dùng đúng mục đích"), "About page must state the practical decision boundary");
assert(about.includes('href="/guide"'), "About page must link to the usage guide");
assert(about.includes('href="/test/quick"'), "About page must link to the quick check");
assert(!about.includes("/tools/handover"), "About page must not promote handover");

assert(guide.includes("Dùng LaptopTester Web theo đúng tình huống của bạn"), "Guide page needs Vietnamese headline");
assert(guide.includes("Use LaptopTester Web for your exact laptop moment"), "Guide page needs English headline");
assert(guide.includes("Quy trình nhanh 2-3 phút"), "Guide must explain the quick-test flow");
assert(guide.includes("KIỂM TRA CHI TIẾT"), "Guide must cover detailed tests");
assert(guide.includes("Kiểm tra nhanh"), "Guide must cover the quick check");
assert(guide.includes("Từng mục"), "Guide must cover one-item checks");
assert(!guide.includes("Mua laptop cũ"), "Guide must not keep a buyer handover workflow");
assert(!guide.includes("Bán laptop cũ"), "Guide must not keep a seller handover workflow");
assert(!guide.includes("Cài máy mới"), "Guide should not retain the removed setup workflow");
assert(!guide.includes("Tìm app thay thế"), "Guide should not retain the removed alternatives workflow");
assert(guide.includes("Không khả dụng"), "Guide must explain unavailable-in-browser evidence");
assert(!guide.includes("/tools/handover"), "Guide must not link to handover");
assert(guide.includes('href="/test/quick"'), "Guide must link to the quick check");
assert(!guide.includes('href: "/tools/setup"'), "Guide must not link to the removed setup wizard");
assert(!guide.includes('href: "/tools/alternatives"'), "Guide must not link to the removed alternatives finder");

assert(footer.includes('href="/guide"'), "Guide must remain reachable from the footer without competing with the three primary navigation layers");
assert(sitemap.includes('{ path: "/guide", priority: 0.7'), "Sitemap must include the guide route");
assert(viMessages.includes('"guide": "Hướng dẫn"'), "Vietnamese nav/footer guide copy is required");
assert(enMessages.includes('"guide": "Guide"'), "English nav/footer guide copy is required");

// Terms of Service (production polish parity)
const termsPath = path.join(root, "src/app/[locale]/terms/page.tsx");
assert(fs.existsSync(termsPath), "Terms page must exist");
assert(footer.includes('href="/terms"'), "Footer must link to terms");
assert(sitemap.includes('{ path: "/terms"'), "Sitemap must include terms route");
assert(viMessages.includes('"terms": "Điều khoản"'), "Vietnamese footer terms copy is required");
assert(enMessages.includes('"terms": "Terms"'), "English footer terms copy is required");
assert(viMessages.includes('"title": "Điều khoản sử dụng"'), "Vietnamese terms page title is required");
assert(enMessages.includes('"title": "Terms of Service"'), "English terms page title is required");
assert(fs.existsSync(path.join(root, "src/app/api/health/route.ts")), "Health API route must exist");

console.log("Static about/guide/terms/health regression checks passed.");
