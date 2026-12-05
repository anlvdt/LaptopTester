import type { Metadata, Viewport } from "next";
import { Inter, JetBrains_Mono } from "next/font/google";
import "./globals.css";

// Web fonts for non-Windows platforms (Windows keeps Segoe UI Variable first
// in the stack; see @theme --font-sans in globals.css).
const inter = Inter({
  subsets: ["latin", "latin-ext", "vietnamese"],
  display: "swap",
  variable: "--font-inter",
});
const jetbrainsMono = JetBrains_Mono({
  subsets: ["latin", "latin-ext"],
  display: "swap",
  variable: "--font-jetbrains",
});

export const viewport: Viewport = {
  themeColor: [
    { media: "(prefers-color-scheme: light)", color: "#F4F6F5" },
    { media: "(prefers-color-scheme: dark)", color: "#121212" },
  ],
  width: "device-width",
  initialScale: 1,
};

export const metadata: Metadata = {
  applicationName: "LaptopTester Web",
  title: {
    default: "LaptopTester Web — Browser-based laptop screening",
    template: "%s | LaptopTester Web",
  },
  description:
    "Free browser-based laptop screening — 8 checks for display, keyboard, camera, mic, speakers, touchpad, battery, and network. No install required.",
  metadataBase: new URL("https://app.laptoptester.io.vn"),
  manifest: "/manifest.webmanifest",
  keywords: [
    "kiểm tra laptop",
    "test laptop",
    "kiểm tra màn hình",
    "kiểm tra bàn phím",
    "kiểm tra webcam",
    "kiểm tra micro",
    "LaptopTester",
  ],
  authors: [{ name: "LaptopTester", url: "https://laptoptester.io.vn" }],
  creator: "LaptopTester",
  publisher: "LaptopTester",
  alternates: {
    canonical: "/vi",
    languages: {
      vi: "/vi",
      en: "/en",
      "x-default": "/vi",
    },
  },
  openGraph: {
    title: "LaptopTester Web — Browser-based laptop screening",
    description:
      "Free browser-based laptop screening for display, keyboard, camera, mic, speakers, touchpad, battery, and network.",
    url: "/vi",
    siteName: "LaptopTester Web",
    type: "website",
    locale: "vi_VN",
    alternateLocale: ["en_US"],
    images: [
      {
        url: "/laptopia-home.png",
        width: 1440,
        height: 900,
        alt: "LaptopTester Web browser-based laptop check dashboard",
      },
    ],
  },
  twitter: {
    card: "summary_large_image",
    title: "LaptopTester Web — Browser-based laptop screening",
    description:
      "Free browser-based laptop screening with clearly labeled browser limits and a report after each session.",
    images: ["/laptopia-home.png"],
  },
  appleWebApp: {
    title: "LaptopTester Web",
    statusBarStyle: "default",
    capable: true,
  },
  robots: {
    index: true,
    follow: true,
    googleBot: {
      index: true,
      follow: true,
      "max-image-preview": "large",
      "max-snippet": -1,
      "max-video-preview": -1,
    },
  },
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html
      lang="vi"
      suppressHydrationWarning
      className={`dark h-dvh overflow-hidden ${inter.variable} ${jetbrainsMono.variable}`}
    >
      <body className="h-dvh flex flex-col overflow-hidden bg-background text-foreground transition-colors duration-200">
        {children}
      </body>
    </html>
  );
}
