const assert = require("assert");
const { normalizeFeedback, escapeHtml } = require("./feedbackValidation");

const valid = normalizeFeedback({
  category: "bug",
  subject: "Keyboard reset mismatch",
  message: "The tested-key counter does not reset with the visual keyboard.",
  replyToEmail: "USER@example.com",
  appVersion: "3.8.17",
  locale: "en",
  deviceSummary: "Windows 11; Arm64",
});
assert(valid);
assert.strictEqual(valid.replyToEmail, "user@example.com");
assert.strictEqual(valid.category, "bug");

assert.strictEqual(normalizeFeedback({ subject: "x", message: "short" }), null);
assert.strictEqual(normalizeFeedback({ subject: "Valid subject", message: "A valid long message", replyToEmail: "bad" }), null);
assert.strictEqual(normalizeFeedback({ subject: "Valid subject", message: "A valid long message", appVersion: "x".repeat(40) }), null);
assert.strictEqual(escapeHtml("<script>&\"'"), "&lt;script&gt;&amp;&quot;&#39;");

console.log("feedbackValidation tests passed");
