"use client";

import React, { useEffect, useMemo, useState } from "react";
import { Icon } from "@/components/shared/icons";
import { Badge, Button, Card, cn } from "@/components/shared/ui-primitives";
import {
  detectSystemInventory,
  requestMediaDeviceLabelAccess,
  type DeviceInventoryItem,
  type SystemInventory,
} from "@/lib/utils/hardwareDetector";

interface DeviceInventoryPanelProps {
  lang: "vi" | "en";
  compact?: boolean;
  className?: string;
  onInventory?: (inventory: SystemInventory) => void;
}

const KIND_LABEL: Record<MediaDeviceKind, { vi: string; en: string; icon: keyof typeof Icon }> = {
  audioinput: { vi: "Micro", en: "Microphones", icon: "Mic" },
  videoinput: { vi: "Camera", en: "Cameras", icon: "Camera" },
  audiooutput: { vi: "Loa/output", en: "Speaker outputs", icon: "Speaker" },
};

export function DeviceInventoryPanel({ lang, compact = false, className, onInventory }: DeviceInventoryPanelProps) {
  const [inventory, setInventory] = useState<SystemInventory | null>(null);
  const [loadingLabels, setLoadingLabels] = useState(false);
  const [advancedOpen, setAdvancedOpen] = useState(false);

  async function refresh() {
    const value = await detectSystemInventory();
    setInventory(value);
    onInventory?.(value);
  }

  useEffect(() => {
    let cancelled = false;
    detectSystemInventory().then((value) => {
      if (cancelled) return;
      setInventory(value);
      onInventory?.(value);
    });
    return () => {
      cancelled = true;
    };
  }, [onInventory]);

  const grouped = useMemo(() => {
    const base: Record<MediaDeviceKind, DeviceInventoryItem[]> = {
      audioinput: [],
      videoinput: [],
      audiooutput: [],
    };
    for (const device of inventory?.devices ?? []) {
      base[device.kind]?.push(device);
    }
    return base;
  }, [inventory]);

  async function unlockLabels() {
    setLoadingLabels(true);
    await requestMediaDeviceLabelAccess("both");
    await refresh();
    setLoadingLabels(false);
  }

  if (!inventory) {
    return (
      <Card className={cn("p-5 shadow-sm", className)}>
        <div className="skeleton h-5 w-44" />
        <div className="mt-4 grid grid-cols-2 lg:grid-cols-4 gap-3">
          {Array.from({ length: 4 }).map((_, index) => (
            <div key={index} className="skeleton h-20 rounded-lg" />
          ))}
        </div>
      </Card>
    );
  }

  const specs = inventory.specs;
  const unknown = lang === "vi" ? "Không có trong browser" : "Not available in browser";
  const summaryItems = [
    {
      label: "CPU",
      value: specs.cpu ?? (specs.cores ? `${specs.cores} ${lang === "vi" ? "luồng logic" : "logical threads"}` : unknown),
      evidence: specs.cpu ? "E2" : specs.cores ? "E2" : "E0",
    },
    {
      label: "RAM",
      value: specs.ram ? `${specs.ram} GB ${lang === "vi" ? "(làm tròn)" : "(rounded)"}` : unknown,
      evidence: specs.ram ? "E2" : "E0",
    },
    {
      label: lang === "vi" ? "SSD/HDD" : "SSD/HDD",
      value: specs.storage ? `${specs.storage} GB` : unknown,
      evidence: specs.storage ? "E2" : "E0",
    },
    {
      label: lang === "vi" ? "Lưu trữ web" : "Web storage",
      value: specs.browserStorageQuota
        ? `${specs.browserStorageQuota} GB quota${specs.browserStorageUsage ? ` · ${specs.browserStorageUsage} MB used` : ""}`
        : unknown,
      evidence: specs.browserStorageQuota ? "E2" : "E0",
    },
    {
      label: "GPU",
      value: specs.gpu ?? unknown,
      evidence: specs.gpu ? "E2" : "E0",
    },
    {
      label: lang === "vi" ? "Màn hình" : "Display",
      value: `${inventory.display.estimatedPhysical} · ${inventory.display.devicePixelRatio}x · ${inventory.display.refreshRate}Hz${specs.refreshRateEstimated ? ` (${lang === "vi" ? "ước lượng" : "estimated"})` : ""}`,
      evidence: "E2",
    },
    {
      label: lang === "vi" ? "Model máy" : "Device model",
      value: [specs.brand, specs.model].filter(Boolean).join(" ") || unknown,
      evidence: specs.brand || specs.model ? "E2" : "E0",
    },
    {
      label: lang === "vi" ? "Trình duyệt" : "Browser",
      value: `${inventory.browser.name} · ${inventory.browser.platform}`,
      evidence: "E2",
    },
  ];

  return (
    <Card className={cn("p-5 sm:p-6 shadow-sm", className)}>
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div className="min-w-0">
          <div className="flex items-center gap-2">
            <div className="w-9 h-9 rounded-lg bg-muted border border-border flex items-center justify-center">
              <Icon.Laptop size={18} />
            </div>
            <div>
              <h2 className="text-body font-semibold text-foreground leading-tight">
                {lang === "vi" ? "Thông tin máy (tùy chọn)" : "Device information (optional)"}
              </h2>
              <p className="mt-1 text-meta text-muted-foreground leading-relaxed">
                {lang === "vi"
                  ? "Bạn không cần xem phần này để hoàn thành kiểm tra."
                  : "You do not need this section to complete the screening."}
              </p>
            </div>
          </div>
        </div>
        <Button
          size="sm"
          variant="secondary"
          onClick={() => setAdvancedOpen((value) => !value)}
          aria-expanded={advancedOpen}
          rightIcon={<Icon.ChevronDown size={14} className={cn("transition-transform", advancedOpen && "rotate-180")} />}
          className="shrink-0"
        >
          {advancedOpen
            ? lang === "vi" ? "Ẩn thông tin nâng cao" : "Hide advanced details"
            : lang === "vi" ? "Xem thông tin máy" : "View device information"}
        </Button>
      </div>

      {advancedOpen && (
        <div className="mt-5 border-t border-border pt-5">
          <div className="flex flex-wrap gap-2">
            <Badge tone="neutral">{inventory.display.resolutionTier}</Badge>
            <Badge tone={inventory.mediaLabelsExposed ? "ok" : "warn"}>
              {inventory.mediaLabelsExposed
                ? lang === "vi" ? "Đã thấy tên camera/micro" : "Camera/microphone names visible"
                : lang === "vi" ? "Tên camera/micro đang ẩn" : "Camera/microphone names hidden"}
            </Badge>
            {!inventory.mediaLabelsExposed && inventory.canEnumerateDevices && (
              <Button size="sm" variant="secondary" onClick={unlockLabels} disabled={loadingLabels} leftIcon={<Icon.Lock size={14} />}>
                {loadingLabels
                  ? lang === "vi" ? "Đang xin quyền..." : "Requesting..."
                  : lang === "vi" ? "Hiện tên thiết bị" : "Reveal device names"}
              </Button>
            )}
          </div>
          <p className="mt-3 text-meta leading-relaxed text-muted-foreground">
            {lang === "vi"
              ? "Nhãn E0 nghĩa là trang web không đọc được; E2 nghĩa là trình duyệt có cung cấp dữ liệu. Các mục này không thay thế thông số do hệ điều hành hoặc nhà sản xuất cung cấp."
              : "E0 means unavailable to the website; E2 means the browser exposed the data. These values do not replace OS or manufacturer specifications."}
          </p>

          <div className={cn("mt-4 grid gap-3", compact ? "grid-cols-1 sm:grid-cols-2 xl:grid-cols-4" : "grid-cols-1 sm:grid-cols-2 lg:grid-cols-4")}>
            {summaryItems.map((item) => (
              <div key={`${item.label}-${item.value}`} className="rounded-lg border border-border bg-muted/25 p-3 min-w-0">
                <div className="flex items-center justify-between gap-2">
                  <div className="text-caption uppercase tracking-widest text-muted-foreground font-semibold truncate">{item.label}</div>
                  <span className={cn("text-caption font-bold rounded px-1.5 py-0.5", item.evidence === "E0" ? "bg-muted text-muted-foreground" : "bg-brand-50 text-brand-700 border border-brand-100 dark:bg-brand-600/12 dark:text-brand-500 dark:border-brand-600/35")}>
                    {item.evidence}
                  </span>
                </div>
                <div className="mt-1 text-meta font-semibold text-foreground leading-snug break-words">{item.value}</div>
              </div>
            ))}
          </div>

          <div className="mt-5 grid grid-cols-1 lg:grid-cols-3 gap-3">
            {(Object.keys(grouped) as MediaDeviceKind[]).map((kind) => {
              const meta = KIND_LABEL[kind];
              const I = Icon[meta.icon];
              const devices = grouped[kind];
              return (
                <div key={kind} className="rounded-lg border border-border bg-card p-3 min-w-0">
                  <div className="flex items-center gap-2 text-meta font-semibold text-foreground">
                    <I size={15} />
                    <span>{lang === "vi" ? meta.vi : meta.en}</span>
                    <Badge size="sm" tone="neutral" className="ml-auto">{devices.length}</Badge>
                  </div>
                  <div className="mt-2 space-y-1.5">
                    {devices.length > 0 ? devices.slice(0, compact ? 3 : 6).map((device, index) => (
                      <div key={`${device.kind}-${device.deviceId}-${index}`} className="text-meta text-muted-foreground leading-snug break-words">
                        {device.label || `${lang === "vi" ? "Thiết bị" : "Device"} ${index + 1}`}
                        {device.isDefault ? ` · ${lang === "vi" ? "mặc định" : "default"}` : ""}
                      </div>
                    )) : (
                      <div className="text-meta text-muted-foreground">
                        {inventory.canEnumerateDevices ? (lang === "vi" ? "Không thấy thiết bị" : "No device observed") : unknown}
                      </div>
                    )}
                  </div>
                </div>
              );
            })}
          </div>

          {!compact && (
            <div className="mt-5 grid grid-cols-1 md:grid-cols-2 gap-2">
              {inventory.notes.map((note) => (
                <div key={note.key} className="rounded-lg bg-zinc-50 dark:bg-zinc-950 border border-zinc-200 dark:border-zinc-800 p-3 text-meta text-muted-foreground leading-relaxed">
                  <span className="font-semibold text-foreground">{note.evidence.toUpperCase()}:</span>{" "}
                  {lang === "vi" ? note.vi : note.en}
                </div>
              ))}
            </div>
          )}
        </div>
      )}
    </Card>
  );
}
