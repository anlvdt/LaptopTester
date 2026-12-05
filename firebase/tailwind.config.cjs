/** @type {import('tailwindcss').Config} */
module.exports = {
  content: ["./index.html", "./public/**/*.html", "./admin-tools/**/*.html"],
  theme: {
    extend: {
      colors: {
        dark: { 900: "#0a0a0a", 800: "#121212", 700: "#1a1a1a", 600: "#242424", 500: "#2a2a2a" },
        accent: { DEFAULT: "#22c55e", light: "#4ade80", dark: "#16a34a" },
        muted: { DEFAULT: "#a1a1aa", light: "#d4d4d8", dark: "#71717a" }
      },
      fontFamily: { sans: ["Inter", "system-ui", "sans-serif"] },
      animation: {
        float: "float 6s ease-in-out infinite",
        shimmer: "shimmer 2s linear infinite",
        "fade-up": "fadeUp 0.8s ease-out forwards"
      },
      keyframes: {
        float: { "0%, 100%": { transform: "translateY(0)" }, "50%": { transform: "translateY(-20px)" } },
        shimmer: { from: { backgroundPosition: "0 0" }, to: { backgroundPosition: "-200% 0" } },
        fadeUp: { from: { opacity: "0", transform: "translateY(20px)" }, to: { opacity: "1", transform: "translateY(0)" } }
      }
    }
  }
};
