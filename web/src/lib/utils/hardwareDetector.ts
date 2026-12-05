"use client";

export interface DetectedSpecs {
  brand: string | null;
  model: string | null;
  cpu: string | null;
  ram: number | null;
  storage: number | null;
  browserStorageQuota: number | null;
  browserStorageUsage: number | null;
  screen: string;
  os: string;
  arch: string;
  gpu: string | null;
  refreshRate: number;
  refreshRateEstimated: boolean;
  cores: number;
  devicePixelRatio: number;
}

export type EvidenceLevel = "unavailable" | "user-observed" | "browser-observed" | "browser-estimated";

export interface DeviceInventoryItem {
  kind: MediaDeviceKind;
  label: string;
  deviceId: string;
  groupId: string;
  isDefault: boolean;
}

export interface DisplayInventory {
  cssViewport: string;
  screenCss: string;
  availableCss: string;
  estimatedPhysical: string;
  devicePixelRatio: number;
  colorDepth: number;
  refreshRate: number;
  resolutionTier: "HD" | "FHD" | "QHD" | "4K+" | "Unknown";
}

export interface BrowserInventory {
  name: string;
  platform: string;
  language: string;
  online: boolean;
  cookiesEnabled: boolean;
}

export interface SystemInventory {
  specs: DetectedSpecs;
  display: DisplayInventory;
  browser: BrowserInventory;
  devices: DeviceInventoryItem[];
  deviceCounts: Record<MediaDeviceKind, number>;
  mediaLabelsExposed: boolean;
  canEnumerateDevices: boolean;
  canSelectAudioOutput: boolean;
  storageEstimateSupported: boolean;
  notes: Array<{
    key: string;
    evidence: EvidenceLevel;
    vi: string;
    en: string;
  }>;
}

export interface BatteryInfo {
  charging: boolean;
  level: number;
  chargingTime: number | null;
  dischargingTime: number | null;
  apiSupported: boolean;
}

/** Map measured or reported Hz to a common panel refresh rate; avoid bogus low values when tab is throttled. */
export function normalizeRefreshRateHz(fps: number): number {
  if (!Number.isFinite(fps) || fps < 48) return 60;
  if (fps >= 110 && fps <= 130) return 120;
  if (fps >= 135 && fps <= 150) return 144;
  if (fps >= 155 && fps <= 170) return 165;
  if (fps >= 230 && fps <= 250) return 240;
  if (fps >= 80 && fps <= 100) return 90;
  if (fps >= 55 && fps <= 65) return 60;
  const standards = [60, 90, 120, 144, 165, 240] as const;
  for (const hz of standards) {
    if (Math.abs(fps - hz) <= hz * 0.08) return hz;
  }
  return fps >= 48 && fps <= 360 ? fps : 60;
}

export async function detectRefreshRateEstimate(): Promise<{ hz: number; estimated: boolean }> {
  if (typeof window === "undefined") return { hz: 60, estimated: true };

  const screenHz = (window.screen as Screen & { refreshRate?: number }).refreshRate;
  if (typeof screenHz === "number" && screenHz >= 48) {
    return { hz: normalizeRefreshRateHz(screenHz), estimated: false };
  }

  if (document.hidden) return { hz: 60, estimated: true };

  const hz = await new Promise<number>((resolve) => {
    let count = 0;
    const start = performance.now();
    const tick = () => {
      count++;
      if (count < 60) {
        window.requestAnimationFrame(tick);
      } else {
        const elapsed = performance.now() - start;
        resolve(Math.round((count * 1000) / elapsed));
      }
    };
    window.requestAnimationFrame(tick);
  });

  return { hz: normalizeRefreshRateHz(hz), estimated: true };
}

export async function detectRefreshRate(): Promise<number> {
  if (typeof window === "undefined") return 60;

  const { hz } = await detectRefreshRateEstimate();
  return hz;
}

export async function detectSpecs(): Promise<DetectedSpecs> {
  const specs: DetectedSpecs = {
    brand: null,
    model: null,
    cpu: null,
    ram: null,
    storage: null,
    browserStorageQuota: null,
    browserStorageUsage: null,
    screen: "Unknown",
    os: "Unknown",
    arch: "Unknown",
    gpu: null,
    refreshRate: 60,
    refreshRateEstimated: false,
    cores: 0,
    devicePixelRatio: 1,
  };

  if (typeof window === "undefined" || typeof navigator === "undefined") {
    return specs;
  }

  const ua = navigator.userAgent;

  // 1. OS — reliably detectable from UA
  if (/Macintosh|Mac OS X/i.test(ua)) specs.os = "macOS";
  else if (/Windows NT/i.test(ua)) specs.os = "Windows";
  else if (/Android/i.test(ua)) specs.os = "Android";
  else if (/iPhone|iPad|iPod/i.test(ua)) specs.os = "iOS";
  else if (/CrOS/i.test(ua)) specs.os = "ChromeOS";
  else if (/Linux/i.test(ua)) specs.os = "Linux";

  // 2. Screen — real physical values from browser APIs
  const screenW = window.screen.width;
  const screenH = window.screen.height;
  const dpr = window.devicePixelRatio || 1;
  specs.devicePixelRatio = dpr;
  const physW = Math.round(screenW * dpr);
  const physH = Math.round(screenH * dpr);
  const { hz, estimated } = await detectRefreshRateEstimate();
  specs.refreshRate = hz;
  specs.refreshRateEstimated = estimated;
  specs.screen = `${physW}×${physH} @${dpr}x ${hz}Hz${estimated ? " (ước lượng)" : ""}`;

  // 3. GPU — real value from WebGL debug info
  try {
    const canvas = document.createElement("canvas");
    const gl = (canvas.getContext("webgl2") || canvas.getContext("webgl") || canvas.getContext("experimental-webgl")) as WebGLRenderingContext | null;
    if (gl) {
      const debugInfo = gl.getExtension("WEBGL_debug_renderer_info");
      if (debugInfo) {
        const renderer = gl.getParameter(debugInfo.UNMASKED_RENDERER_WEBGL);
        if (renderer && typeof renderer === "string" && renderer.length > 0) {
          specs.gpu = renderer;
        }
      }
    }
  } catch {}

  // 4. Architecture — from UA data or GPU hints
  const navData = navigator as unknown as {
    userAgentData?: {
      getHighEntropyValues?: (keys: string[]) => Promise<{ architecture?: string; bitness?: string; model?: string; platform?: string }>;
    };
  };
  if (navData.userAgentData?.getHighEntropyValues) {
    try {
      const entropy = await navData.userAgentData.getHighEntropyValues(["architecture", "bitness", "model", "platform"]);
      if (entropy.architecture === "arm") specs.arch = "ARM64";
      else if (entropy.architecture === "x86" && entropy.bitness === "64") specs.arch = "x86_64";
      else if (entropy.architecture === "x86") specs.arch = "x86";
      else if (entropy.architecture) specs.arch = entropy.architecture;
    } catch {}
  }
  if (specs.arch === "Unknown") {
    if (/arm|aarch64|ARM64/i.test(ua)) specs.arch = "ARM64";
    else if (specs.gpu && /Apple/i.test(specs.gpu)) specs.arch = "ARM64";
    else if (/x86_64|x64|Win64|WOW64/i.test(ua)) specs.arch = "x86_64";
  }

  // 5. Hardware concurrency — real value
  specs.cores = navigator.hardwareConcurrency || 0;

  // 6. Device memory — real value from API (Chrome only, returns power-of-2 GiB)
  const deviceMemory = (navigator as unknown as { deviceMemory?: number }).deviceMemory;
  if (typeof deviceMemory === "number" && deviceMemory > 0) {
    specs.ram = deviceMemory;
  }

  // 7. Brand detection — only from UA string, never guess
  if (specs.os === "macOS" || specs.os === "iOS") {
    specs.brand = "Apple";
  } else {
    if (/Lenovo|ThinkPad/i.test(ua)) specs.brand = "Lenovo";
    else if (/ASUS/i.test(ua)) specs.brand = "ASUS";
    else if (/Dell/i.test(ua)) specs.brand = "Dell";
    else if (/HP|Hewlett-Packard/i.test(ua)) specs.brand = "HP";
    else if (/Acer/i.test(ua)) specs.brand = "Acer";
    else if (/Samsung/i.test(ua)) specs.brand = "Samsung";
    else if (/Surface/i.test(ua)) specs.brand = "Microsoft";
  }

  // 8. CPU — only detectable on Apple Silicon via GPU renderer string
  if (specs.gpu) {
    if (/Apple M4/i.test(specs.gpu)) specs.cpu = "Apple M4";
    else if (/Apple M3/i.test(specs.gpu)) specs.cpu = "Apple M3";
    else if (/Apple M2/i.test(specs.gpu)) specs.cpu = "Apple M2";
    else if (/Apple M1/i.test(specs.gpu)) specs.cpu = "Apple M1";
    else if (/Apple GPU/i.test(specs.gpu) || /Apple/i.test(specs.gpu)) specs.cpu = "Apple Silicon";
  }

  try {
    const estimate = await navigator.storage?.estimate?.();
    if (estimate?.quota) specs.browserStorageQuota = Math.round(estimate.quota / 1024 / 1024 / 1024);
    if (estimate?.usage) specs.browserStorageUsage = Math.round(estimate.usage / 1024 / 1024);
  } catch {}

  // Physical SSD/HDD size is NOT available via browser APIs — leave null.
  specs.storage = null;

  return specs;
}

function detectBrowserName(ua: string): string {
  if (/Edg\//i.test(ua)) return "Microsoft Edge";
  if (/OPR\//i.test(ua)) return "Opera";
  if (/Firefox\//i.test(ua)) return "Firefox";
  if (/Chrome\//i.test(ua) && !/Chromium/i.test(ua)) return "Chrome";
  if (/Safari\//i.test(ua) && !/Chrome\//i.test(ua)) return "Safari";
  return "Unknown";
}

function resolutionTier(physicalWidth: number, physicalHeight: number): DisplayInventory["resolutionTier"] {
  const long = Math.max(physicalWidth, physicalHeight);
  const short = Math.min(physicalWidth, physicalHeight);
  if (!long || !short) return "Unknown";
  if (long >= 3840 || short >= 2160) return "4K+";
  if (long >= 2560 || short >= 1440) return "QHD";
  if (long >= 1920 || short >= 1080) return "FHD";
  return "HD";
}

export async function enumerateMediaDevices(): Promise<DeviceInventoryItem[]> {
  if (typeof navigator === "undefined" || !navigator.mediaDevices?.enumerateDevices) {
    return [];
  }

  try {
    const devices = await navigator.mediaDevices.enumerateDevices();
    return devices.map((device, index) => ({
      kind: device.kind,
      label: device.label || "",
      deviceId: device.deviceId || `${device.kind}-${index}`,
      groupId: device.groupId || "",
      isDefault: device.deviceId === "default",
    }));
  } catch {
    return [];
  }
}

export async function requestMediaDeviceLabelAccess(kind: "audio" | "video" | "both" = "both"): Promise<boolean> {
  if (typeof navigator === "undefined" || !navigator.mediaDevices?.getUserMedia) {
    return false;
  }

  let stream: MediaStream | null = null;
  try {
    stream = await navigator.mediaDevices.getUserMedia({
      audio: kind === "audio" || kind === "both",
      video: kind === "video" || kind === "both",
    });
    return true;
  } catch {
    return false;
  } finally {
    stream?.getTracks().forEach((track) => track.stop());
  }
}

export async function detectSystemInventory(): Promise<SystemInventory> {
  const specs = await detectSpecs();
  const devices = await enumerateMediaDevices();
  const dpr = typeof window !== "undefined" ? window.devicePixelRatio || 1 : 1;
  const screenWidth = typeof window !== "undefined" ? window.screen.width : 0;
  const screenHeight = typeof window !== "undefined" ? window.screen.height : 0;
  const physicalWidth = Math.round(screenWidth * dpr);
  const physicalHeight = Math.round(screenHeight * dpr);
  const deviceCounts = devices.reduce<Record<MediaDeviceKind, number>>(
    (acc, device) => {
      acc[device.kind] = (acc[device.kind] ?? 0) + 1;
      return acc;
    },
    { audioinput: 0, audiooutput: 0, videoinput: 0 }
  );

  return {
    specs,
    devices,
    deviceCounts,
    mediaLabelsExposed: devices.some((device) => Boolean(device.label)),
    canEnumerateDevices: typeof navigator !== "undefined" && Boolean(navigator.mediaDevices?.enumerateDevices),
    canSelectAudioOutput:
      (typeof HTMLMediaElement !== "undefined" && "setSinkId" in HTMLMediaElement.prototype) ||
      (typeof AudioContext !== "undefined" && "setSinkId" in AudioContext.prototype),
    storageEstimateSupported:
      typeof navigator !== "undefined" && Boolean(navigator.storage?.estimate),
    display: {
      cssViewport:
        typeof window !== "undefined"
          ? `${window.innerWidth}×${window.innerHeight}`
          : "Unknown",
      screenCss: screenWidth && screenHeight ? `${screenWidth}×${screenHeight}` : "Unknown",
      availableCss:
        typeof window !== "undefined"
          ? `${window.screen.availWidth}×${window.screen.availHeight}`
          : "Unknown",
      estimatedPhysical: physicalWidth && physicalHeight ? `${physicalWidth}×${physicalHeight}` : "Unknown",
      devicePixelRatio: dpr,
      colorDepth: typeof window !== "undefined" ? window.screen.colorDepth || 0 : 0,
      refreshRate: specs.refreshRate,
      resolutionTier: resolutionTier(physicalWidth, physicalHeight),
    },
    browser: {
      name: typeof navigator !== "undefined" ? detectBrowserName(navigator.userAgent) : "Unknown",
      platform: typeof navigator !== "undefined" ? navigator.platform || specs.os : specs.os,
      language: typeof navigator !== "undefined" ? navigator.language || "Unknown" : "Unknown",
      online: typeof navigator !== "undefined" ? navigator.onLine : true,
      cookiesEnabled: typeof navigator !== "undefined" ? navigator.cookieEnabled : false,
    },
    notes: [
      {
        key: "cpu-model",
        evidence: specs.cpu ? "browser-observed" : "unavailable",
        vi: specs.cpu
          ? "CPU chỉ được nhận diện khi chuỗi GPU/User-Agent để lộ thông tin."
          : "Trình duyệt không cho đọc model CPU chính xác; chỉ đọc được số luồng logic.",
        en: specs.cpu
          ? "CPU is identified only when GPU/User-Agent strings expose it."
          : "Browsers do not expose exact CPU model; only logical thread count is available.",
      },
      {
        key: "ram",
        evidence: specs.ram ? "browser-observed" : "unavailable",
        vi: specs.ram
          ? "RAM từ Device Memory API là số GiB làm tròn theo bậc, không phải cấu hình đầy đủ."
          : "Trình duyệt này không cho đọc RAM qua Device Memory API.",
        en: specs.ram
          ? "Device Memory API reports rounded GiB buckets, not the full installed configuration."
          : "This browser does not expose RAM through the Device Memory API.",
      },
      {
        key: "storage",
        evidence: "unavailable",
        vi: "Dung lượng SSD/HDD vật lý, loại ổ và sức khỏe ổ không có trong browser. Quota bên dưới chỉ là vùng lưu trữ web.",
        en: "Physical SSD/HDD capacity, drive type, and drive health are not available in browser. Quota below is web storage only.",
      },
      {
        key: "refresh-rate",
        evidence: specs.refreshRateEstimated ? "browser-estimated" : "browser-observed",
        vi: specs.refreshRateEstimated
          ? "Browser không đọc được tần số quét từ hệ điều hành, nên giá trị Hz được ước lượng qua requestAnimationFrame. Màn hình 120Hz+ có thể bị làm tròn về 60Hz khi pin yếu hoặc tiết kiệm năng lượng."
          : "Tần số quét đọc trực tiếp từ Screen.refreshRate API.",
        en: specs.refreshRateEstimated
          ? "The browser cannot read the refresh rate from the OS, so the Hz value is estimated via requestAnimationFrame. 120Hz+ panels may be throttled to 60Hz under battery saver."
          : "Refresh rate read directly from the Screen.refreshRate API.",
      },
      {
        key: "keyboard-pointer",
        evidence: "unavailable",
        vi: "Browser nhận phím và pointer events, nhưng không phân biệt chắc chắn bàn phím/touchpad tích hợp với thiết bị rời.",
        en: "The browser receives keyboard and pointer events, but cannot reliably distinguish built-in devices from external ones.",
      },
    ],
  };
}

export async function detectBattery(): Promise<BatteryInfo> {
  const result: BatteryInfo = {
    charging: false,
    level: 0,
    chargingTime: null,
    dischargingTime: null,
    apiSupported: false,
  };

  if (typeof window === "undefined" || typeof navigator === "undefined") {
    return result;
  }

  try {
    const nav = navigator as unknown as {
      getBattery?: () => Promise<{
        charging: boolean;
        level: number;
        chargingTime: number;
        dischargingTime: number;
      }>;
    };
    if (nav.getBattery) {
      const bat = await nav.getBattery();
      result.apiSupported = true;
      result.charging = bat.charging;
      result.level = bat.level;

      if (bat.chargingTime !== Infinity && bat.chargingTime > 0) {
        result.chargingTime = bat.chargingTime;
      }
      if (bat.dischargingTime !== Infinity && bat.dischargingTime > 0) {
        result.dischargingTime = bat.dischargingTime;
      }
    }
  } catch {}

  return result;
}
