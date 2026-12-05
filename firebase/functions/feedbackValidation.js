const ALLOWED_CATEGORIES = new Set(["bug", "feature", "report", "hardware", "other"]);

function cleanText(value, maxLength) {
  if (typeof value !== "string") return "";
  const cleaned = value.replace(/\u0000/g, "").trim();
  return cleaned.length <= maxLength ? cleaned : "";
}

function isPlausibleEmail(value) {
  if (value === null || value === undefined || value === "") return true;
  if (typeof value !== "string" || value.length > 254 || /\s/.test(value)) return false;
  return /^[^@]+@[^@]+\.[^@]+$/.test(value);
}

function normalizeFeedback(payload) {
  if (!payload || typeof payload !== "object" || Array.isArray(payload)) return null;
  const category = ALLOWED_CATEGORIES.has(payload.category) ? payload.category : "other";
  const subject = cleanText(payload.subject, 120);
  const message = cleanText(payload.message, 5000);
  const replyToEmail = cleanText(payload.replyToEmail || "", 254).toLowerCase();
  const appVersion = cleanText(payload.appVersion || "unknown", 32);
  const locale = payload.locale === "en" ? "en" : "vi";
  const deviceSummary = cleanText(payload.deviceSummary || "", 300);

  if (subject.length < 3 || message.length < 10 || !appVersion ||
      !isPlausibleEmail(replyToEmail) || (payload.deviceSummary && !deviceSummary)) return null;
  return { category, subject, message, replyToEmail, appVersion, locale, deviceSummary };
}

function escapeHtml(value) {
  return String(value || "")
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;")
    .replace(/'/g, "&#39;");
}

module.exports = { normalizeFeedback, escapeHtml };
