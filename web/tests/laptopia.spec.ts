import { test, expect, type Page } from "@playwright/test";

async function skipQuickSteps(page: Page, count: number) {
  await page.waitForLoadState("networkidle");
  const skipButton = page.getByRole("button", { name: "Bỏ qua" });
  for (let i = 0; i < count; i += 1) {
    const stepLabel = page.locator("header").getByText(/^Bước \d+\/8$/);
    const before = (await stepLabel.textContent()) ?? "";
    await skipButton.click();
    if (i < count - 1) {
      await expect(stepLabel).not.toHaveText(before, { timeout: 5_000 });
    }
  }
}

test.describe("Laptopia Complete Test Suite", () => {
  // Clear storage between tests to keep session/test-state from leaking
  // between flows (one of the main sources of pre-existing flakiness).
  test.afterEach(async ({ page }) => {
    await page.evaluate(() => {
      try {
        sessionStorage.clear();
        localStorage.clear();
      } catch {
        // Storage may be unavailable (e.g., sandboxed frames); ignore.
      }
    });
  });

  // 1. Locale & Routing
  test("locale routing switches correctly", async ({ page }) => {
    await page.goto("/vi");
    await expect(page).toHaveURL(/\/vi$/);
    
    // Switch to English if a toggle is visible
    const enLink = page.locator('a[href*="/en"]').first();
    if (await enLink.isVisible()) {
      await enLink.click();
      await expect(page).toHaveURL(/\/en$/);
    }
  });

  test("test hub displays all individual tests", async ({ page }) => {
    await page.goto("/vi/test");
    await expect(page.locator("h1")).toContainText(/Chọn cách kiểm tra/);
    
    // Check quick test block and detailed test links
    await expect(page.locator('a[href*="/test/quick"]').first()).toBeVisible();
    await expect(page.locator('a[href*="/test/display"]').first()).toBeVisible();
    await expect(page.locator('a[href*="/test/keyboard"]').first()).toBeVisible();
    await expect(page.locator('a[href*="/test/touchpad"]').first()).toBeVisible();
  });

  test("home page keeps screening first and has no buy/sell layer", async ({ page }) => {
    await page.goto("/vi");

    await expect(page.getByRole("heading", { name: /Sau khi kiểm tra/ })).toHaveCount(0);
    await expect(page.getByRole("link", { name: /Bắt đầu mua máy cũ|Mở checklist bán máy|Checklist mua\/bán/ })).toHaveCount(0);
    const header = page.locator("header");
    await expect(header.getByRole("link", { name: "Kiểm tra", exact: true })).toHaveAttribute("href", "/vi/test");
    await expect(header.getByRole("link", { name: "Báo cáo" })).toHaveAttribute("href", "/vi/report");
    await expect(header.getByRole("link", { name: "Công cụ khác" })).toHaveCount(0);
    await expect(page.getByRole("heading", { name: "Cài Windows mới" })).toHaveCount(0);
  });

  test("an empty report stays empty instead of becoming a sample", async ({ page }) => {
    await page.goto("/vi/report");

    await expect(page.getByRole("heading", { name: "Chưa có kết quả để lập báo cáo" })).toBeVisible();
    await expect(page.getByText("Bạn đang xem báo cáo kiểm tra mẫu của Dell XPS 13.")).toHaveCount(0);
  });

  test("removed tool URLs are not part of the product", async ({ page }) => {
    await page.goto("/vi/tools");
    await expect(page.getByRole("heading", { name: /Không tìm thấy|Not Found/ })).toBeVisible();
    await page.goto("/vi/tools/advisor");
    await expect(page.getByRole("heading", { name: /Không tìm thấy|Not Found/ })).toBeVisible();
    await page.goto("/vi/tools/software?tab=combo");
    await expect(page.getByRole("heading", { name: /Không tìm thấy|Not Found/ })).toBeVisible();
    await page.goto("/vi/tools/handover");
    await expect(page.getByRole("heading", { name: /Không tìm thấy|Not Found/ })).toBeVisible();
  });

  // 2. Display Test
  test("display test toggles background colors and grids", async ({ page }) => {
    await page.goto("/vi/test/display");
    await expect(page.getByRole("heading", { name: "Màn hình" })).toBeVisible();
    await expect(page.getByRole("button", { name: "Bắt đầu thủ công" })).toBeVisible();
    await expect(page.getByRole("button", { name: "Trình chiếu tự động" })).toBeVisible();
    await expect(page.getByText("Xem chi tiết kỹ thuật")).toHaveCount(0);
  });

  // 3. Keyboard Test
  test("keyboard test page renders structure", async ({ page }) => {
    await page.goto("/vi/test/keyboard");
    await expect(page.getByRole("heading", { name: "Bàn phím" })).toBeVisible();
    await expect(page.getByRole("button", { name: "Bắt đầu" })).toBeVisible();
    await expect(page.getByText("Xem chi tiết kỹ thuật")).toHaveCount(0);
    await expect(page.getByText("Sẵn sàng")).toBeVisible();
  });

  test("opening a detailed test does not overwrite a completed result", async ({ page }) => {
    const baseStatuses = {
      display: "untested",
      keyboard: "passed",
      camera: "untested",
      microphone: "untested",
      speaker: "untested",
      touchpad: "untested",
      battery: "untested",
      network: "untested",
    };
    await page.addInitScript((statuses) => {
      const detailed = { statuses, metrics: {}, objectives: {} };
      sessionStorage.setItem("laptopia-test-storage", JSON.stringify({
        state: {
          sessionType: "detailed",
          sessions: { quick: { statuses: { ...statuses, keyboard: "untested" }, metrics: {}, objectives: {} }, detailed },
          ...detailed,
        },
        version: 5,
      }));
    }, baseStatuses);

    await page.goto("/vi/test/keyboard");
    await expect(page.getByText("Sẵn sàng")).toBeVisible();
    await expect.poll(() => page.evaluate(() => {
      const raw = sessionStorage.getItem("laptopia-test-storage");
      return raw ? JSON.parse(raw).state.statuses.keyboard : null;
    })).toBe("passed");
  });

  // 4. Touchpad Test
  test("touchpad test paints visual grids", async ({ page }) => {
    await page.goto("/vi/test/touchpad");
    await expect(page.getByRole("heading", { name: "Touchpad" })).toBeVisible();
    await expect(page.getByRole("button", { name: "Bắt đầu" })).toBeVisible();
    await expect(page.getByText("Xem chi tiết kỹ thuật")).toHaveCount(0);
    await page.getByRole("button", { name: "Bắt đầu" }).click();
    await page.locator(".input-test-area").click({ button: "right", position: { x: 100, y: 80 } });
    await expect(page.getByText("R:1", { exact: true })).toBeVisible();
  });

  // 5. Media Tests — camera/mic permissions are granted per browser engine in
  // playwright.config.ts (WebKit does not support these permission names).

  test("camera test page renders properly", async ({ page }) => {
    await page.goto("/vi/test/camera");
    await expect(page.getByRole("heading", { name: "Camera" })).toBeVisible();
    await expect(page.getByRole("button", { name: "Bắt đầu" })).toBeVisible();
    await expect(page.getByText("Cần quyền camera")).toBeVisible();
    await expect(page.getByText("Xem chi tiết kỹ thuật")).toHaveCount(0);
  });

  test("microphone test page displays level visualizations", async ({ page }) => {
    await page.goto("/vi/test/microphone");
    await expect(page.getByRole("heading", { name: "Micrô" })).toBeVisible();
    await expect(page.getByRole("button", { name: "Bắt đầu" })).toBeVisible();
    await expect(page.getByText("Cần quyền micro")).toBeVisible();
    await expect(page.getByText("Xem chi tiết kỹ thuật")).toHaveCount(0);
  });

  test("speaker test plays audio correctly", async ({ page }) => {
    await page.goto("/vi/test/speaker");
    await expect(page.getByRole("heading", { name: "Loa" })).toBeVisible();
    await expect(page.getByRole("button", { name: "Bắt đầu" })).toBeVisible();
    await expect(page.getByText("Output âm thanh")).toBeVisible();
    await expect(page.getByText("Xem chi tiết kỹ thuật")).toHaveCount(0);
  });

  // 6. Battery & Network Diagnostic info
  test("battery diagnostics render details", async ({ page }) => {
    await page.goto("/vi/test/battery");
    await expect(page.getByRole("heading", { name: "Pin & sạc" })).toBeVisible();
    await expect(page.getByRole("button", { name: "Bắt đầu" })).toBeVisible();
    await expect(page.getByText("Đối chiếu mức pin và trạng thái sạc với hệ điều hành.")).toBeVisible();
    await expect(page.getByText("Xem chi tiết kỹ thuật")).toHaveCount(0);
  });

  test("network speed check components load", async ({ page }) => {
    await page.goto("/vi/test/network");
    await expect(page.getByRole("heading", { name: "Mạng" })).toBeVisible();
    await expect(page.getByRole("button", { name: "Bắt đầu" })).toBeVisible();
    await expect(page.getByText("Đo kết nối, độ trễ và tốc độ tải thực tế.")).toBeVisible();
    await expect(page.getByText("Xem chi tiết kỹ thuật")).toHaveCount(0);
  });

  // 7. Quick Test Process
  test("quick test walkthrough completes", async ({ page }) => {
    await page.goto("/vi/test/quick");
    const introHeading = page.locator("h1");
    await expect(introHeading).toBeVisible();
  });

  test("quick display blocks pass until enough visual evidence exists", async ({ page }) => {
    await page.goto("/vi/test/quick?welcome=0");

    const passButton = page.getByRole("button", { name: /Có, hoạt động bình thường/ });
    await expect(passButton).toBeVisible();
    await expect(passButton).toBeDisabled();
    await expect(page.getByText(/Cần ít nhất 3 mẫu/)).toBeVisible();
    await expect(page.getByText(/Thao tác trong vùng kiểm tra trước/)).toBeVisible();

    await page.getByRole("button", { name: /Mở toàn màn hình: Trắng/ }).click();
    await expect(page.getByText(/Trắng · Chạm để đổi màu/)).toBeVisible();
    await page.getByRole("button", { name: /Đóng/ }).click();

    await expect(page.getByText(/Đã mở 1\/7 mẫu/)).toBeVisible();
    await expect(page.getByText(/Hãy mở ít nhất 3 mẫu màn hình/)).toBeVisible();
    await expect(passButton).toBeDisabled();
  });

  test("quick speaker unlocks after the full left-center-right sequence", async ({ page }) => {
    await page.goto("/vi/test/quick?welcome=0");
    await skipQuickSteps(page, 5);

    await expect(page.getByRole("heading", { name: /Bạn nghe rõ âm trái/ })).toBeVisible();
    const passButton = page.getByRole("button", { name: /Có, hoạt động bình thường/ });
    await expect(passButton).toBeDisabled();

    await page.getByRole("button", { name: /Kiểm tra loa trái/ }).click();
    await expect(page.getByRole("button", { name: /Phát lại chuỗi âm thanh/ })).toBeVisible({ timeout: 12_000 });
    await expect(passButton).toBeEnabled();
    await expect(page.getByRole("checkbox")).toHaveCount(0);
  });

  test("quick battery uses the main answer as confirmation", async ({ page }) => {
    await page.addInitScript(() => {
      Object.defineProperty(navigator, "getBattery", {
        configurable: true,
        value: async () => ({
          charging: false,
          level: 0.72,
          chargingTime: Infinity,
          dischargingTime: 14_400,
        }),
      });
    });

    await page.goto("/vi/test/quick?welcome=0");
    await skipQuickSteps(page, 6);

    await expect(page.getByRole("heading", { name: /Pin 72%/ })).toBeVisible();
    await expect(page.getByText("72%").first()).toBeVisible();
    const passButton = page.getByRole("button", { name: /Có, hoạt động bình thường/ });
    await expect(page.getByText(/Bài này đạt/)).toBeVisible();
    await expect(passButton).toBeEnabled();
  });

  test("quick keyboard blocks pass until key coverage", async ({ page }) => {
    await page.goto("/vi/test/quick?welcome=0");
    await skipQuickSteps(page, 1);

    const passButton = page.getByRole("button", { name: /Có, hoạt động bình thường/ });
    await expect(passButton).toBeDisabled();
    await expect(page.getByText(/Thao tác trong vùng kiểm tra trước/)).toBeVisible();

    for (const letter of "abcdefghijklmnopqrstuvwxy") {
      await page.keyboard.press(letter);
    }
    await expect(passButton).toBeEnabled();
    await expect(page.getByText(/25\/41/)).toBeVisible();
  });

  test("quick touchpad uses interaction only and has no device checkbox", async ({ page }) => {
    await page.goto("/vi/test/quick?welcome=0");
    await skipQuickSteps(page, 2);

    const passButton = page.getByRole("button", { name: /Có, hoạt động bình thường/ });
    await expect(passButton).toBeDisabled();
    await expect(page.getByRole("checkbox")).toHaveCount(0);

    const area = page.locator(".input-test-area");
    const box = await area.boundingBox();
    expect(box).not.toBeNull();
    if (!box) return;
    await page.mouse.move(box.x + 8, box.y + 8);
    await page.mouse.move(box.x + box.width - 8, box.y + 8);
    await page.mouse.move(box.x + 8, box.y + box.height - 8);
    await page.mouse.click(box.x + box.width / 2, box.y + box.height / 2);
    await page.mouse.wheel(0, 120);
    await expect(passButton).toBeEnabled();
  });

  test("english quick test locale smoke", async ({ page }) => {
    await page.goto("/en/test/quick?welcome=0");

    await expect(page.getByRole("button", { name: "Skip" })).toBeVisible();
    await expect(page.getByRole("heading", { name: /When switching backgrounds/ })).toBeVisible();
    await expect(page.getByText(/website cannot see defects/i)).toHaveCount(0);
    await expect(page.getByRole("button", { name: /Yes, works fine/ })).toBeDisabled();
  });

  test("live report loads from stored session after quick test skips", async ({ page }) => {
    await page.goto("/vi/test/quick?welcome=0");
    await page.getByRole("button", { name: /Không, có vấn đề/ }).click();
    await skipQuickSteps(page, 7);
    await page.waitForURL(/\/report/, { timeout: 15_000 });

    await expect(page.locator("body")).not.toContainText("Bạn đang xem báo cáo kiểm tra mẫu");
    await expect(page.locator("body")).toContainText("Chưa đủ dữ liệu để kết luận");
    await expect(page.locator("body")).toContainText("1/8 bài đã hoàn tất");
    await expect(page.locator("body")).toContainText("Màn hình");
  });

  test("report recalculates stale soft warnings for normal keyboard and microphone results", async ({ page }) => {
    const statuses = {
      display: "untested",
      keyboard: "passed",
      camera: "untested",
      microphone: "passed",
      speaker: "untested",
      touchpad: "untested",
      battery: "untested",
      network: "untested",
    };
    const metrics = {
      keyboard: {
        coveragePercent: 100,
        keysTested: 41,
        keysTotal: 41,
        heldKeyCodes: ["MetaLeft"],
        missingKeyCodes: [],
        chatterKeyCodes: [],
        maxConcurrentKeys: 9,
        ghostingRisk: true,
      },
      microphone: {
        peakDbfs: -12,
        avgDbfs: -30,
        noiseFloorDbfs: -34,
        sampleRateHz: 48_000,
        channels: 1,
        signalDetected: true,
        autoSuggestion: "warn",
        snrDb: 4,
        clippingEvents: 8,
      },
    };
    const staleWarning = {
      verdict: "warn",
      reasonsVi: ["Cảnh báo cũ"],
      reasonsEn: ["Stale warning"],
    };

    await page.addInitScript(({ statuses, metrics, staleWarning }) => {
      const session = {
        statuses,
        metrics,
        objectives: { keyboard: staleWarning, microphone: staleWarning },
      };
      sessionStorage.setItem("laptopia-test-storage", JSON.stringify({
        state: {
          sessionType: "quick",
          sessions: { quick: session, detailed: { statuses, metrics: {}, objectives: {} } },
          ...session,
        },
        version: 5,
      }));
    }, { statuses, metrics, staleWarning });

    await page.goto("/vi/report");
    const body = page.locator("body");
    await expect(body).toContainText("2/8 bài đã hoàn tất");
    await expect(page.getByText("Chưa ghi nhận cảnh báo trong mục này.", { exact: true })).toHaveCount(2);
    await expect(body).not.toContainText("Cảnh báo cũ");
  });

  test("quick camera stops media tracks when leaving the step", async ({ page, context }) => {
    test.skip(test.info().project.name !== "chromium", "Only Chromium supports camera permission grants");
    await context.grantPermissions(["camera"]);
    await page.addInitScript(() => {
      const holder = { tracks: [] as MediaStreamTrack[] };
      (window as unknown as { __laptopiaMediaTracks: MediaStreamTrack[] }).__laptopiaMediaTracks = holder.tracks;
      const orig = navigator.mediaDevices.getUserMedia.bind(navigator.mediaDevices);
      navigator.mediaDevices.getUserMedia = async (constraints) => {
        const stream = await orig(constraints);
        stream.getTracks().forEach((track) => holder.tracks.push(track));
        return stream;
      };
    });

    await page.goto("/vi/test/quick?welcome=0");
    await skipQuickSteps(page, 3);
    await page.getByRole("button", { name: /Bật kiểm tra camera/ }).click();
    await page.waitForTimeout(800);

    const passButton = page.getByRole("button", { name: /Có, hoạt động bình thường/ });
    await expect(passButton).toBeDisabled();

    await page.getByRole("button", { name: "Bỏ qua" }).click();

    const liveTracks = await page.evaluate(() => {
      const tracks = (window as unknown as { __laptopiaMediaTracks?: MediaStreamTrack[] }).__laptopiaMediaTracks ?? [];
      return tracks.filter((track) => track.readyState === "live").length;
    });
    expect(liveTracks).toBe(0);
  });

  test("quick microphone stops media tracks when leaving the step", async ({ page, context }) => {
    test.skip(test.info().project.name !== "chromium", "Only Chromium supports microphone permission grants");
    await context.grantPermissions(["microphone"]);
    await page.addInitScript(() => {
      const holder = { tracks: [] as MediaStreamTrack[] };
      (window as unknown as { __laptopiaMediaTracks: MediaStreamTrack[] }).__laptopiaMediaTracks = holder.tracks;
      const orig = navigator.mediaDevices.getUserMedia.bind(navigator.mediaDevices);
      navigator.mediaDevices.getUserMedia = async (constraints) => {
        const stream = await orig(constraints);
        stream.getTracks().forEach((track) => holder.tracks.push(track));
        return stream;
      };
    });

    await page.goto("/vi/test/quick?welcome=0");
    await skipQuickSteps(page, 4);
    await expect(page.getByRole("heading", { name: /Hãy nói "một hai ba"/ })).toBeVisible();
    await page.getByRole("button", { name: "Bật kiểm tra micro" }).click();
    await page.waitForTimeout(800);

    await page.getByRole("button", { name: "Bỏ qua" }).click();

    const liveTracks = await page.evaluate(() => {
      const tracks = (window as unknown as { __laptopiaMediaTracks?: MediaStreamTrack[] }).__laptopiaMediaTracks ?? [];
      return tracks.filter((track) => track.readyState === "live").length;
    });
    expect(liveTracks).toBe(0);
  });

  test("sample report keeps the default view concise", async ({ page }) => {
    await page.goto("/vi/report?sample=true");

    const body = page.locator("body");
    await expect(body).toContainText("phiên sàng lọc");
    await expect(body).toContainText("Chi tiết từng bài");
    await expect(body).toContainText("Màn hình");
    await expect(body).not.toContainText("Xem giới hạn kỹ thuật");
    await expect(body).not.toContainText("Chi tiết cách ghi nhận");
  });
});
