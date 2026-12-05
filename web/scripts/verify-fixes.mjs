import { chromium } from "playwright";

const results = [];
const push = (name, ok, note) => results.push({ name, ok, note });

const browser = await chromium.launch();

// 1) Portal overlay renders inside document.body (quick test) and survives card overflow.
{
  const ctx = await browser.newContext({ viewport: { width: 1280, height: 800 } });
  const page = await ctx.newPage();
  await page.goto("http://localhost:3000/vi/test/quick", { waitUntil: "domcontentloaded" });
  await page.waitForTimeout(1200);
  // click a display pattern swatch to open fullscreen
  const tile = page.locator(`button[aria-label*="Mở toàn màn hình"]`).first();
  await tile.click();
  await page.waitForTimeout(700);
  const bodyOverlay = await page.evaluate(() => {
    const els = [...document.body.querySelectorAll("div.fixed.inset-0")];
    return {
      count: els.length,
      z120: els.some((el) => el.style.zIndex === "120" || (el.className || "").includes("z-[120]") || getComputedStyle(el).zIndex === "120"),
      isDirectChildOfBody: els.some((el) => el.parentElement === document.body),
    };
  });
  push("quick-overlay-portal", bodyOverlay.isDirectChildOfBody && bodyOverlay.count > 0, JSON.stringify(bodyOverlay));
  await ctx.close();
}

// 2) Detailed display overlay also portaled
{
  const ctx = await browser.newContext({ viewport: { width: 1280, height: 800 } });
  const page = await ctx.newPage();
  await page.goto("http://localhost:3000/vi/test/display", { waitUntil: "domcontentloaded" });
  await page.waitForTimeout(1200);
  const start = page.locator("button", { hasText: "Bắt đầu thủ công" });
  await start.click();
  await page.waitForTimeout(700);
  const bodyOverlay = await page.evaluate(() => {
    const els = [...document.body.querySelectorAll("div.fixed.inset-0.bg-black")];
    return {
      count: els.length,
      isDirectChildOfBody: els.some((el) => el.parentElement === document.body),
    };
  });
  push("detailed-overlay-portal", bodyOverlay.isDirectChildOfBody && bodyOverlay.count > 0, JSON.stringify(bodyOverlay));
  await ctx.close();
}

// 3) Right-click counting via pointerdown button 2 on detailed touchpad page
{
  const ctx = await browser.newContext({ viewport: { width: 1280, height: 800 } });
  const page = await ctx.newPage();
  await page.goto("http://localhost:3000/vi/test/touchpad", { waitUntil: "domcontentloaded" });
  await page.waitForTimeout(1200);
  const start = page.locator("button", { hasText: "Bắt đầu" });
  await start.click();
  await page.waitForTimeout(700);
  await page.dispatchEvent("[data-testid='touchpad-area'], div.cursor-crosshair.shadow-inner", "pointerdown", {
    bubbles: true,
    cancelable: true,
    button: 2,
    buttons: 2,
    clientX: 500,
    clientY: 300,
    pointerType: "mouse",
  });
  const clicks = await page.evaluate(() => {
    const el = document.body.innerText;
    const m = el.match(/R:[^0-9]*(\d+)/);
    return m ? parseInt(m[1], 10) : -1;
  });
  push("touchpad-rightclick-pointerdown", clicks >= 1, `R count after pointerdown button2: ${clicks}`);
  await ctx.close();
}

// 4) Right-click counting on quick touchpad (via quick test flow)
{ do {
  const ctx = await browser.newContext({ viewport: { width: 1280, height: 800 } });
  const page = await ctx.newPage();
  await page.goto("http://localhost:3000/vi/test/quick", { waitUntil: "domcontentloaded" });
  await page.waitForTimeout(1200);
  const btn = page.locator("button", { hasText: "Bắt đầu" }).first();
  if (await btn.count()) {
    await btn.click();
    await page.waitForTimeout(1500);
  }
  // find the touchpad test area (cursor-crosshair div)
  const area = page.locator("div.cursor-crosshair").first();
  // Advance steps until the touchpad step area appears
  let found = await area.count();
  let advanced = 0;
  while (found === 0 && advanced < 8) {
    const nextBtn = page.getByRole("button", { name: "Bỏ qua" });
    if (await nextBtn.count()) {
      await nextBtn.click();
      await page.waitForTimeout(900);
    } else {
      break;
    }
    found = await area.count();
    advanced++;
  }
  if (found === 0) {
    push("quick-touchpad-rightclick-pointerdown", false, "no cursor-crosshair area found");
    await ctx.close();
    continue;
  }
  await page.waitForTimeout(500);
  await area.dispatchEvent("pointerdown", {
    bubbles: true,
    cancelable: true,
    button: 2,
    buttons: 2,
    clientX: 300,
    clientY: 150,
    pointerType: "mouse",
  });
  await page.waitForTimeout(300);
  const rc = await page.evaluate(() => {
    const el = document.body.innerText;
    // Avoid \u/\n escapes (they do not round-trip through some write paths);
    // [^0-9] alone is sufficient because newline is not a digit.
    const m =
      el.match(/CLICK PH\u1EA2I[^0-9]*(\d+)/i) ||
      el.match(/CLICK PHAI[^0-9]*(\d+)/i) ||
      el.match(/RIGHT[^0-9]*(\d+)/i) ||
      el.match(/Ph\u1EA3i[^0-9]*(\d+)/i) ||
      el.match(/Right[^0-9]*(\d+)/i);
    return m ? parseInt(m[1], 10) : -1;
  });
  push("quick-touchpad-rightclick-pointerdown", rc >= 1, `right-clicks shown: ${rc}`);
  await ctx.close();
} while (false); }

await browser.close();
console.table(results);
process.exit(results.every((r) => r.ok) ? 0 : 1);
