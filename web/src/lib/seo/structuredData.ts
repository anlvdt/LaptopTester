/**
 * JSON-LD structured data builders for SEO + GEO.
 *
 * These payloads are emitted server-side into <script type="application/ld+json">
 * blocks so search engines and generative-answer crawlers (Google, Bing,
 * GPTBot, ClaudeBot, PerplexityBot) can read app identity, capabilities, and
 * task-oriented content without executing JavaScript.
 */

const APP_URL = "https://app.laptoptester.io.vn";

export function webApplicationSchema() {
  return {
    "@context": "https://schema.org",
    "@type": "WebApplication",
    name: "LaptopTester Web",
    alternateName: "Laptopia",
    url: APP_URL,
    applicationCategory: "UtilitiesApplication",
    operatingSystem: "Any (browser-based, no install required)",
    inLanguage: ["vi", "en"],
    license: "https://polyformproject.org/licenses/noncommercial/1.0.0/",
    offers: { "@type": "Offer", price: "0", priceCurrency: "VND" },
    description:
      "Free browser-based laptop screening: display dead pixels, keyboard keys, touchpad, camera, microphone, speakers, battery status, and network speed. Works on macOS and Windows laptops without installing anything.",
    featureList: [
      "Display dead pixel and backlight leak test",
      "Keyboard key-by-key test with key repeat detection",
      "Touchpad swipe, click, right-click and scroll test",
      "Camera clarity and stability test",
      "Microphone recording and playback test",
      "Speaker left/right channel test",
      "Battery level and charging state reading",
      "Network latency and download speed estimate",
      "Session report summarizing all checks",
    ],
    browserRequirements: "Requires JavaScript",
    screenshot: `${APP_URL}/laptopia-home.png`,
    author: { "@type": "Organization", name: "LaptopTester", url: "https://laptoptester.io.vn" },
  };
}

export function organizationSchema() {
  return {
    "@context": "https://schema.org",
    "@type": "Organization",
    name: "LaptopTester",
    url: "https://laptoptester.io.vn",
    logo: `${APP_URL}/favicon.ico`,
    sameAs: ["https://laptoptester.io.vn", "https://github.com/anlvdt/LaptopTester"],
  };
}

export function breadcrumbSchema(locale: "vi" | "en", items: { name: string; path: string }[]) {
  return {
    "@context": "https://schema.org",
    "@type": "BreadcrumbList",
    itemListElement: items.map((item, index) => ({
      "@type": "ListItem",
      position: index + 1,
      name: item.name,
      item: `${APP_URL}/${locale}${item.path}`,
    })),
  };
}

export interface FaqItem {
  question: string;
  answer: string;
}

export function faqSchema(items: FaqItem[]) {
  return {
    "@context": "https://schema.org",
    "@type": "FAQPage",
    mainEntity: items.map((item) => ({
      "@type": "Question",
      name: item.question,
      acceptedAnswer: { "@type": "Answer", text: item.answer },
    })),
  };
}

export function howToSchema(locale: "vi" | "en", name: string, description: string, steps: string[]) {
  return {
    "@context": "https://schema.org",
    "@type": "HowTo",
    name,
    description,
    inLanguage: locale,
    step: steps.map((text, index) => ({
      "@type": "HowToStep",
      position: index + 1,
      text,
    })),
  };
}
