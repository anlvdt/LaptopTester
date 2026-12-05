import type { ComponentType } from "react";
import { Icon, type IconProps } from "@/components/shared/icons";
import type { HardwareTest } from "@/lib/store/testStore";

export interface TestCatalogItem {
  key: HardwareTest;
  href: string;
  icon: ComponentType<IconProps>;
}

export const TEST_CATALOG: TestCatalogItem[] = [
  { key: "display", href: "/test/display", icon: Icon.Display },
  { key: "keyboard", href: "/test/keyboard", icon: Icon.Keyboard },
  { key: "touchpad", href: "/test/touchpad", icon: Icon.Touchpad },
  { key: "camera", href: "/test/camera", icon: Icon.Camera },
  { key: "microphone", href: "/test/microphone", icon: Icon.Mic },
  { key: "speaker", href: "/test/speaker", icon: Icon.Speaker },
  { key: "battery", href: "/test/battery", icon: Icon.Battery },
  { key: "network", href: "/test/network", icon: Icon.Wifi },
];
