import type { CameraTestMetrics } from "@/lib/types/testMetrics";
import { CAMERA_THRESHOLDS } from "@/lib/diagnostics/autoScoring";

type MeasureMethod = "requestVideoFrameCallback" | "video-current-time";
interface MeasureResult {
  fps: number;
  frames: number;
  frozen: boolean;
  durationMs: number;
  method: MeasureMethod;
}

function measureViaVideoFrameCallback(
  video: HTMLVideoElement,
  sampleMs: number
): Promise<MeasureResult> {
  return new Promise((resolve) => {
    let frames = 0;
    const start = performance.now();
    let handle = 0;

    const tick = () => {
      frames++;
      if (performance.now() - start >= sampleMs) {
        const durationMs = Math.round(performance.now() - start);
        const fps = durationMs > 0 ? Math.round((frames / durationMs) * 1000) : 0;
        resolve({ fps, frames, frozen: frames < 3, durationMs, method: "requestVideoFrameCallback" });
        return;
      }
      handle = video.requestVideoFrameCallback(tick);
    };

    handle = video.requestVideoFrameCallback(tick);
    setTimeout(() => {
      if (frames === 0) {
        video.cancelVideoFrameCallback(handle);
        resolve({ fps: 0, frames: 0, frozen: true, durationMs: sampleMs, method: "requestVideoFrameCallback" });
      }
    }, sampleMs + 500);
  });
}

function measureViaRaf(
  video: HTMLVideoElement,
  sampleMs: number
): Promise<MeasureResult> {
  return new Promise((resolve) => {
    let frames = 0;
    const start = performance.now();
    let rafId = 0;
    let lastTime = video.currentTime;

    const tick = () => {
      const now = performance.now();
      if (video.currentTime !== lastTime) {
        frames++;
        lastTime = video.currentTime;
      }
      if (now - start >= sampleMs) {
        cancelAnimationFrame(rafId);
        const durationMs = Math.round(now - start);
        const fps = durationMs > 0 ? Math.round((frames / durationMs) * 1000) : 0;
        resolve({ fps, frames, frozen: frames < 3, durationMs, method: "video-current-time" });
        return;
      }
      rafId = requestAnimationFrame(tick);
    };

    rafId = requestAnimationFrame(tick);
  });
}

export function measureActualFrameRate(
  video: HTMLVideoElement,
  sampleMs = 2000
): Promise<MeasureResult> {
  if (video.readyState < 2) {
    return Promise.resolve({ fps: 0, frames: 0, frozen: true, durationMs: 0, method: "video-current-time" as MeasureMethod });
  }
  if ("requestVideoFrameCallback" in video) {
    return measureViaVideoFrameCallback(video, sampleMs);
  }
  return measureViaRaf(video, sampleMs);
}

export function buildCameraMetrics(
  settings: {
    width: number;
    height: number;
    frameRate: number;
    deviceLabel: string;
    facingMode: string;
  },
  measured: MeasureResult
): CameraTestMetrics {
  const settingsFps = settings.frameRate;
  const measuredFps = measured.fps;
  const fpsMismatch =
    settingsFps > 0 &&
    measuredFps > 0 &&
    Math.abs(settingsFps - measuredFps) > Math.max(8, settingsFps * 0.35);

  return {
    ...settings,
    measuredFps,
    settingsFps,
    framesSampled: measured.frames,
    frameSampleDurationMs: measured.durationMs,
    frameSampleMethod: measured.method,
    frameFrozen: measured.frozen,
    streamStable: !measured.frozen && measuredFps >= CAMERA_THRESHOLDS.minStreamFps,
    fpsMismatch,
  };
}
