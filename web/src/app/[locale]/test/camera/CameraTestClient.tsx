"use client";

import React, { useState, useEffect, useRef } from "react";
import { useLocale } from "next-intl";
import { useRouter } from "@/i18n/navigation";
import { Icon } from "@/components/shared/icons";
import { Button, Card, Badge, PageHeader, PermissionExplainer, cn } from "@/components/shared/ui-primitives";
import { HomeBreadcrumb } from "@/components/shared/HomeBreadcrumb";
import { useTestStore } from "@/lib/store/testStore";
import { buildCameraMetrics, measureActualFrameRate } from "@/lib/browser-tests/camera/cameraAnalysis";
import { enumerateMediaDevices, type DeviceInventoryItem } from "@/lib/utils/hardwareDetector";

interface CameraInfo {
  width: number;
  height: number;
  frameRate: number;
  deviceLabel: string;
  facingMode: string;
}

export default function CameraTestClient() {
  const router = useRouter();
  const { setTestStatus, completeHardwareTest } = useTestStore();
  const lang = useLocale() === "en" ? "en" as const : "vi" as const;
  const [stage, setStage] = useState<"intro" | "live" | "result">("intro");
  const [showPerm, setShowPerm] = useState(false);

  const videoRef = useRef<HTMLVideoElement>(null);
  const streamRef = useRef<MediaStream | null>(null);
  const [stream, setStream] = useState<MediaStream | null>(null);
  const [streamError, setStreamError] = useState(false);
  const [isLive, setIsLive] = useState(false);
  const [cameraInfo, setCameraInfo] = useState<CameraInfo | null>(null);
  const [cameras, setCameras] = useState<DeviceInventoryItem[]>([]);
  const [selectedCameraId, setSelectedCameraId] = useState("");
  const [validationMessage, setValidationMessage] = useState("");
  const [measuringFrames, setMeasuringFrames] = useState(false);

  useEffect(() => {
    enumerateMediaDevices().then((devices) => {
      const videoDevices = devices.filter((device) => device.kind === "videoinput");
      setCameras(videoDevices);
      setSelectedCameraId((current) => current || videoDevices[0]?.deviceId || "");
    });
  }, []);

  // Attach stream to video element whenever either changes
  useEffect(() => {
    const video = videoRef.current;
    if (!video || !stream) return;
    setIsLive(false);
    video.srcObject = stream;
    const onReady = () => setIsLive(true);
    video.addEventListener("loadeddata", onReady);
    return () => video.removeEventListener("loadeddata", onReady);
  }, [stream]);

  useEffect(() => {
    if (stage !== "live") {
      setTimeout(() => {
        setIsLive(false);
      }, 0);
      if (streamRef.current) {
        streamRef.current.getTracks().forEach((track) => track.stop());
        streamRef.current = null;
        setStream(null);
      }
      return;
    }

    let cancelled = false;

    navigator.mediaDevices
      .getUserMedia({
        video: {
          width: { ideal: 1920 },
          height: { ideal: 1080 },
          frameRate: { ideal: 30 },
          ...(selectedCameraId ? { deviceId: { exact: selectedCameraId } } : {}),
        },
      })
      .then((s) => {
        if (cancelled) {
          s.getTracks().forEach((track) => track.stop());
          return;
        }
        streamRef.current = s;
        setStream(s);
        setStreamError(false);
        setIsLive(false);

        const videoTrack = s.getVideoTracks()[0];
        if (videoTrack) {
          const settings = videoTrack.getSettings();
          enumerateMediaDevices().then((devices) => {
            const videoDevices = devices.filter((device) => device.kind === "videoinput");
            setCameras(videoDevices);
            setSelectedCameraId(settings.deviceId || selectedCameraId);
          });
          setCameraInfo({
            width: settings.width || 0,
            height: settings.height || 0,
            frameRate: settings.frameRate ? Math.round(settings.frameRate) : 0,
            deviceLabel: videoTrack.label || (lang === "vi" ? "Không rõ" : "Unknown"),
            facingMode: settings.facingMode || "user",
          });
        }
      })
      .catch((err) => {
        if (!cancelled) {
          console.error("Webcam access failed:", err);
          setStreamError(true);
          setIsLive(false);
          setShowPerm(true);
        }
      });

    return () => {
      cancelled = true;
      if (streamRef.current) {
        streamRef.current.getTracks().forEach((track) => track.stop());
        streamRef.current = null;
      }
    };
  }, [stage, lang, selectedCameraId]);

  function start() {
    setShowPerm(true);
  }

  function allowPerm() {
    setShowPerm(false);
    setValidationMessage("");
    setTestStatus("camera", "testing");
    setStage("live");
  }

  function cancelPerm() {
    setShowPerm(false);
  }

  async function finish(r: "passed" | "failed" | "untested") {
    if (r === "passed" && (!cameraInfo || !isLive || streamError)) {
      setValidationMessage(
        lang === "vi"
          ? "Hãy chờ camera hiển thị live trước khi đánh dấu đạt. Bạn vẫn có thể chọn Bỏ qua hoặc báo lỗi."
          : "Wait for the camera to show a live stream before marking this as passed. You can still skip or report an issue."
      );
      return;
    }
    let metrics = cameraInfo
      ? {
          width: cameraInfo.width,
          height: cameraInfo.height,
          frameRate: cameraInfo.frameRate,
          deviceLabel: cameraInfo.deviceLabel,
          facingMode: cameraInfo.facingMode,
        }
      : undefined;

    if (r !== "untested" && cameraInfo && videoRef.current && isLive) {
      setMeasuringFrames(true);
      const measured = await measureActualFrameRate(videoRef.current);
      setMeasuringFrames(false);
      metrics = buildCameraMetrics(
        {
          width: cameraInfo.width,
          height: cameraInfo.height,
          frameRate: cameraInfo.frameRate,
          deviceLabel: cameraInfo.deviceLabel,
          facingMode: cameraInfo.facingMode,
        },
        measured
      );
      if (r === "passed" && (measured.frozen || measured.frames < 3)) {
        setValidationMessage(
          lang === "vi"
            ? "Camera có vẻ không tạo đủ khung hình trong mẫu 2 giây. Hãy chờ hình live ổn định, thử lại, hoặc báo lỗi hình ảnh."
            : "The camera did not deliver enough frames during the 2-second sample. Wait for a stable live image, try again, or report an image issue."
        );
        return;
      }
    }

    setStage("result");
    completeHardwareTest("camera",
      r,
      metrics
    );
    router.push("/test/microphone");
  }

  function getResolutionLabel(): string {
    if (!cameraInfo || cameraInfo.width === 0) return lang === "vi" ? "Không rõ" : "Unknown";
    const { width, height } = cameraInfo;
    let label = `${width}×${height}`;
    if (width >= 3840) label += " (4K UHD)";
    else if (width >= 2560) label += " (QHD)";
    else if (width >= 1920) label += " (1080p FHD)";
    else if (width >= 1280) label += " (720p HD)";
    else if (width >= 640) label += " (480p SD)";
    else label += " (Low)";
    return label;
  }

  return (
    <div className="w-full">
      <HomeBreadcrumb
        items={[{ label: lang === "vi" ? "Bài kiểm tra" : "Tests", href: "/test" }]}
        current={lang === "vi" ? "Camera" : "Camera"}
      />

      <PageHeader
        kicker={lang === "vi" ? "BÀI KIỂM TRA · ~30 giây" : "TEST · ~30s"}
        title={lang === "vi" ? "Camera" : "Camera"}
        subtitle={
          lang === "vi"
            ? "Webcam, độ phân giải thực, tốc độ khung hình. Hiển thị thông số thực từ camera."
            : "Webcam, actual resolution, frame rate. Shows real specs from your camera stream."
        }
        right={
          <Badge tone={stage === "live" ? "brand" : "neutral"} leftIcon={<span className={cn("relative inline-block w-2 h-2 rounded-full", stage === "live" ? "bg-brand-600 pulse-dot" : "bg-slate-400")} />}>
            {stage === "live"
              ? lang === "vi" ? "Đang chạy" : "Active"
              : lang === "vi" ? "Chờ cấp quyền" : "Waiting for permission"}
          </Badge>
        }
      />

      <Card className="overflow-hidden shadow-sm">
        {stage === "intro" && (
          <div className="flex flex-col">
            <div className="flex items-start gap-4 p-5 sm:p-6">
              <div className="flex h-11 w-11 shrink-0 items-center justify-center rounded-md border border-border bg-muted text-foreground">
                <Icon.Camera size={20} />
              </div>
              <div className="min-w-0">
                <div className="text-body leading-relaxed text-foreground">
                  {lang === "vi"
                    ? "Bạn sẽ thấy camera hoạt động ở dưới sau khi bấm Bắt đầu. Chúng tôi cần bạn cấp quyền truy cập camera."
                    : "You'll see the camera preview below once you click Start. We will request your browser camera permission."}
                </div>
                <div className="mt-3 flex flex-wrap gap-2">
                  <Badge tone="brand" leftIcon={<Icon.Lock size={13} />}>
                    {lang === "vi" ? "Cần quyền camera" : "Needs camera permission"}
                  </Badge>
                  <Badge tone="neutral" leftIcon={<Icon.Clock size={13} />}>
                    {lang === "vi" ? "~30 giây" : "~30s"}
                  </Badge>
                  <Badge tone="neutral" leftIcon={<Icon.ShieldCheck size={13} />}>
                    {lang === "vi" ? "Riêng tư" : "Private"}
                  </Badge>
                </div>
                {cameras.length > 1 && (
                  <label className="mt-4 block max-w-md">
                    <span className="text-meta uppercase tracking-widest text-[#64748B] dark:text-zinc-500 font-semibold">
                      {lang === "vi" ? "Chọn camera" : "Select camera"}
                    </span>
                    <select
                      value={selectedCameraId}
                      onChange={(event) => setSelectedCameraId(event.target.value)}
                      className="mt-1 h-10 w-full rounded-lg border border-border bg-white dark:bg-zinc-900 px-3 text-body text-foreground outline-none focus:ring-2 focus:ring-brand-600"
                    >
                      {cameras.map((camera, index) => (
                        <option key={`${camera.deviceId}-${index}`} value={camera.deviceId}>
                          {camera.label || `${lang === "vi" ? "Camera" : "Camera"} ${index + 1}`}
                        </option>
                      ))}
                    </select>
                  </label>
                )}
              </div>
            </div>
            <div className="flex justify-end border-t border-border px-5 py-4 sm:px-6">
              <Button size="md" variant="primary" onClick={start} rightIcon={<Icon.ArrowRight size={16} />}>
                {lang === "vi" ? "Bắt đầu" : "Start"}
              </Button>
            </div>
          </div>
        )}

        {stage === "live" && (
          <div className="p-6 sm:p-8">
            <h3 className="text-body uppercase tracking-widest text-[#64748B] dark:text-zinc-400 font-semibold mb-3">
              {lang === "vi" ? "Xem trước camera" : "Camera preview"}
            </h3>
            <div className="rounded-[12px] border border-zinc-200 dark:border-zinc-800 bg-[#0F172A] overflow-hidden shadow-md">
              <div className="aspect-[16/9] relative bg-gradient-to-br from-[#1E293B] to-[#0F172A] flex items-center justify-center">
                {!streamError ? (
                  <video
                    ref={videoRef}
                    autoPlay
                    playsInline
                    muted
                    className="w-full h-full object-cover"
                  />
                ) : (
                  <div className="w-36 h-36 rounded-full bg-[#1E293B] dark:bg-zinc-900 border border-[#334155] dark:border-zinc-800 flex items-center justify-center shadow-inner">
                    <Icon.Camera size={48} className="text-[#64748B] dark:text-zinc-550" />
                  </div>
                )}
                <div
                  className={cn(
                    "absolute top-3 left-3 inline-flex items-center gap-2 text-caption font-semibold text-white rounded-full px-2.5 h-7 shadow-sm",
                    isLive && !streamError ? "bg-[#DC2626]" : "bg-[#64748B]"
                  )}
                >
                  {isLive && !streamError && (
                    <span className="w-1.5 h-1.5 rounded-full bg-white animate-pulse" />
                  )}
                  {isLive && !streamError
                    ? "LIVE"
                    : streamError
                    ? lang === "vi"
                      ? "Không có tín hiệu"
                      : "No signal"
                    : lang === "vi"
                    ? "Đang chờ camera"
                    : "Waiting for camera"}
                </div>
                <div className="absolute bottom-3 right-3 flex h-7 items-center rounded-md bg-[#0F172A]/40 px-2 text-caption text-white/80 tnum shadow-sm backdrop-blur">
                  {streamError
                    ? (lang === "vi" ? "Không có tín hiệu" : "No camera signal")
                    : cameraInfo
                    ? `${cameraInfo.width}×${cameraInfo.height} · ${cameraInfo.frameRate} fps`
                    : (lang === "vi" ? "Đang đọc..." : "Reading...")}
                </div>
              </div>
            </div>

            {/* Real camera info */}
            {cameraInfo && (
              <div className="mt-4 grid grid-cols-2 sm:grid-cols-4 gap-3">
                <div className="rounded-lg bg-zinc-50 dark:bg-zinc-900 border border-zinc-200 dark:border-zinc-800 p-3">
                  <div className="text-caption uppercase tracking-widest text-[#94A3B8] dark:text-zinc-500 font-semibold">{lang === "vi" ? "Độ phân giải" : "Resolution"}</div>
                  <div className="mt-0.5 text-body font-semibold text-[#0F172A] dark:text-zinc-200 tnum">{getResolutionLabel()}</div>
                </div>
                <div className="rounded-lg bg-zinc-50 dark:bg-zinc-900 border border-zinc-200 dark:border-zinc-800 p-3">
                  <div className="text-caption uppercase tracking-widest text-[#94A3B8] dark:text-zinc-500 font-semibold">FPS</div>
                  <div className="mt-0.5 text-body font-semibold text-[#0F172A] dark:text-zinc-200 tnum">{cameraInfo.frameRate > 0 ? `${cameraInfo.frameRate} fps` : "N/A"}</div>
                </div>
                <div className="rounded-lg bg-zinc-50 dark:bg-zinc-900 border border-zinc-200 dark:border-zinc-800 p-3">
                  <div className="text-caption uppercase tracking-widest text-[#94A3B8] dark:text-zinc-500 font-semibold">{lang === "vi" ? "Thiết bị" : "Device"}</div>
                  <div className="mt-0.5 text-body font-semibold text-[#0F172A] dark:text-zinc-200 truncate">{cameraInfo.deviceLabel}</div>
                </div>
                <div className="rounded-lg bg-zinc-50 dark:bg-zinc-900 border border-zinc-200 dark:border-zinc-800 p-3">
                  <div className="text-caption uppercase tracking-widest text-[#94A3B8] dark:text-zinc-500 font-semibold">{lang === "vi" ? "Hướng" : "Facing"}</div>
                  <div className="mt-0.5 text-body font-semibold text-[#0F172A] dark:text-zinc-200">{cameraInfo.facingMode === "user" ? (lang === "vi" ? "Trước" : "Front") : (lang === "vi" ? "Sau" : "Rear")}</div>
                </div>
              </div>
            )}
            {cameras.length > 1 && (
              <label className="mt-4 block max-w-md">
                <span className="text-meta uppercase tracking-widest text-[#64748B] dark:text-zinc-500 font-semibold">
                  {lang === "vi" ? "Camera đang kiểm tra" : "Camera under test"}
                </span>
                <select
                  value={selectedCameraId}
                  onChange={(event) => setSelectedCameraId(event.target.value)}
                  className="mt-1 h-10 w-full rounded-lg border border-border bg-white dark:bg-zinc-900 px-3 text-body text-foreground outline-none focus:ring-2 focus:ring-brand-600"
                >
                  {cameras.map((camera, index) => (
                    <option key={`${camera.deviceId}-${index}`} value={camera.deviceId}>
                      {camera.label || `${lang === "vi" ? "Camera" : "Camera"} ${index + 1}`}
                    </option>
                  ))}
                </select>
              </label>
            )}

            <p className="mt-4 text-body text-[#64748B] dark:text-zinc-400">
              {lang === "vi"
                ? 'Khi bạn thấy hình ảnh rõ ràng, không nhiễu, hãy chọn "Mọi thứ ổn".'
                : 'When the image looks clear and stable, choose "All good".'}
            </p>

            <div className="mt-8 pt-6 border-t border-[#E2E8F0] dark:border-zinc-800 flex flex-col sm:flex-row gap-3 sm:items-center sm:justify-end">
              <Button variant="outline" leftIcon={<Icon.X size={16} />} onClick={() => finish("failed")}>
                {lang === "vi" ? "Không, có lỗi hình ảnh" : "No, it's broken"}
              </Button>
              <Button variant="outline" leftIcon={<Icon.ChevronRight size={16} />} onClick={() => finish("untested")}>
                {lang === "vi" ? "Bỏ qua bài này" : "Skip this test"}
              </Button>
              <Button variant="success" leftIcon={<Icon.Check size={16} />} onClick={() => finish("passed")} disabled={measuringFrames}>
                {measuringFrames
                  ? lang === "vi"
                    ? "Đang lấy mẫu FPS..."
                    : "Sampling FPS..."
                  : lang === "vi"
                  ? "Mọi thứ ổn"
                  : "All good"}
              </Button>
            </div>
            {validationMessage && (
              <p role="alert" className="mt-3 text-meta font-medium text-amber-700 dark:text-amber-300">
                {validationMessage}
              </p>
            )}
          </div>
        )}
      </Card>

      <PermissionExplainer
        open={showPerm}
        icon={<Icon.Camera size={22} />}
        contextLabel={lang === "vi" ? "Bài kiểm tra camera" : "Camera test"}
        title={lang === "vi" ? "Chúng tôi cần truy cập camera" : "Camera access needed"}
        body={
          lang === "vi"
            ? "Để chạy bài kiểm tra này, trình duyệt sẽ hỏi quyền truy cập. Toàn bộ dữ liệu xử lý trực tiếp trên máy hiện tại — không có gì được gửi đi."
            : "To run this test, your browser will ask you to allow access. Everything is processed locally — nothing leaves your device."
        }
        allowLabel={lang === "vi" ? "Cho phép & tiếp tục" : "Allow & continue"}
        cancelLabel={lang === "vi" ? "Huỷ" : "Cancel"}
        onAllow={allowPerm}
        onCancel={cancelPerm}
      />
    </div>
  );
}
