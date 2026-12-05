import type { MetadataRoute } from "next";

export default function manifest(): MetadataRoute.Manifest {
  return {
    name: "LaptopTester Web — Sàng lọc laptop qua trình duyệt",
    short_name: "LaptopTester",
    description:
      "Sàng lọc laptop qua trình duyệt, ghi rõ giới hạn dữ liệu và có báo cáo sau phiên.",
    start_url: "/vi",
    scope: "/",
    display: "standalone",
    orientation: "portrait-primary",
    background_color: "#121212",
    theme_color: "#15803D",
    categories: ["utilities", "productivity"],
    lang: "vi",
    icons: [
      {
        src: "/laptopia-logo-192.png",
        sizes: "192x192",
        type: "image/png",
        purpose: "any",
      },
      {
        src: "/laptopia-logo.png",
        sizes: "512x512",
        type: "image/png",
        purpose: "any",
      },
      {
        src: "/laptopia-mark.svg",
        sizes: "any",
        type: "image/svg+xml",
        purpose: "any",
      },
    ],
    screenshots: [
      {
        src: "/laptopia-home.png",
        sizes: "1440x900",
        type: "image/png",
        form_factor: "wide",
        label: "LaptopTester Web home screen",
      },
    ],
  };
}
