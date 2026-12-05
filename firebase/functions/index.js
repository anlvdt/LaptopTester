// Runtime: nodejs22 (see firebase.json).
// Keep the existing first-generation function contract while using the current
// SDK. The v1 compatibility entry point retains runWith/https.onRequest.
const functions = require("firebase-functions/v1");
const { defineSecret } = require("firebase-functions/params");
const { initializeApp } = require("firebase-admin/app");
const { getFirestore, FieldValue, Timestamp } = require("firebase-admin/firestore");
const crypto = require("crypto");
const nodemailer = require("nodemailer");
const { normalizeTier, isValidUsagePayload, publicMetrics } = require("./usageMetrics");
const { normalizeFeedback, escapeHtml } = require("./feedbackValidation");

// Consumer Gmail account App Password. Set with:
// firebase functions:secrets:set GMAIL_APP_PASSWORD
// Never place the App Password in source, Firebase config, or the desktop app.
const gmailAppPassword = defineSecret("GMAIL_APP_PASSWORD");

initializeApp();
const db = getFirestore();

function invalidInput(res) {
  return res.status(400).json({ success: false, message: "Dữ liệu đầu vào không hợp lệ", errorCode: "INVALID_INPUT" });
}

function getClientIp(req) {
  // Prefer Cloud Run / App Engine edge header; when falling back to X-Forwarded-For,
  // use the rightmost non-loopback address appended by Google's load balancer rather
  // than the leftmost value, which any caller can spoof.
  const gaeIp = req.headers["x-appengine-user-ip"];
  if (typeof gaeIp === "string" && gaeIp.trim()) return gaeIp.trim();

  const xff = req.headers["x-forwarded-for"];
  if (typeof xff === "string" && xff.length > 0) {
    const parts = xff.split(",").map(s => s.trim()).filter(Boolean);
    for (let i = parts.length - 1; i >= 0; i--) {
      if (parts[i] !== "127.0.0.1" && parts[i] !== "::1") return parts[i];
    }
  }
  return req.ip || req.socket?.remoteAddress || "unknown";
}

function hashClientIp(req, salt) {
  return crypto.createHash("sha256").update(`${getClientIp(req)}|${salt}`).digest("hex");
}

// ---------------------------------------------------------------------------
// Anonymous community usage metrics
// ---------------------------------------------------------------------------
// This endpoint accepts only client-side SHA-256 hashes. It never receives a
// serial number, email, machine name, or test result. Counts are best-effort
// community metrics, not an entitlement or security boundary.
const USAGE_METRICS_DOC = "global";

function setUsageCors(res) {
  res.set("Access-Control-Allow-Origin", "*");
  res.set("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
  res.set("Access-Control-Allow-Headers", "Content-Type");
}

function setPublicCors(res) {
  res.set("Access-Control-Allow-Origin", "*");
  res.set("Access-Control-Allow-Methods", "POST, OPTIONS");
  res.set("Access-Control-Allow-Headers", "Content-Type");
}

exports.recordUsage = functions.https.onRequest(async (req, res) => {
  setUsageCors(res);
  if (req.method === "OPTIONS") return res.status(204).send("");
  if (req.method !== "POST") return res.status(405).json({ success: false, errorCode: "METHOD_NOT_ALLOWED" });

  const payload = req.body || {};
  if (!isValidUsagePayload(payload)) return invalidInput(res);

  const installationId = payload.installationId;
  const machineId = payload.machineId;
  const tier = normalizeTier(payload.tier);
  const testIds = [...new Set(payload.testIds)];
  const metricRef = db.collection("usageMetrics").doc(USAGE_METRICS_DOC);
  const installationRef = db.collection("usageInstallations").doc(installationId);
  const machineRef = db.collection("usageMachines").doc(machineId);

  // Rate limit: a repeat report from the same installation inside this window
  // is answered from 2 point reads instead of repeating a multi-doc transaction.
  // Also enforce an hourly per-IP cap to prevent fake installationId flooding.
  const USAGE_REPORT_MIN_INTERVAL_MS = 30 * 60 * 1000;
  const MAX_USAGE_WRITES_PER_HOUR = 60;
  const hourBucket = Math.floor(Date.now() / (60 * 60 * 1000));
  const ipRateRef = db.collection("usageRateLimits").doc(`${hashClientIp(req, "LTP_USAGE_V1")}_${hourBucket}`);

  try {
    const installationSnap = await installationRef.get();
    const lastSeenMs = installationSnap.data()?.lastSeenAt?.toMillis?.();
    if (lastSeenMs && Date.now() - lastSeenMs < USAGE_REPORT_MIN_INTERVAL_MS) {
      const metricSnap = await metricRef.get();
      return res.status(200).json({ success: true, metrics: publicMetrics(metricSnap.data() || {}) });
    }
    const allowed = await db.runTransaction(async transaction => {
      const rateSnap = await transaction.get(ipRateRef);
      const count = Number(rateSnap.data()?.count || 0);
      if (count >= MAX_USAGE_WRITES_PER_HOUR) return false;
      transaction.set(ipRateRef, {
        count: count + 1,
        expiresAt: Timestamp.fromMillis(Date.now() + 48 * 60 * 60 * 1000),
        updatedAt: FieldValue.serverTimestamp(),
      }, { merge: true });
      return true;
    });
    if (!allowed) {
      return res.status(429).json({ success: false, errorCode: "RATE_LIMITED" });
    }
    const metrics = await db.runTransaction(async transaction => {
      const reads = [transaction.get(metricRef), transaction.get(installationRef)];
      if (testIds.length > 0) reads.push(transaction.get(machineRef));
      for (const testId of testIds) reads.push(transaction.get(db.collection("usageTestEvents").doc(testId)));
      const documents = await Promise.all(reads);
      const [metricDoc, installationDoc, machineDoc] = documents;
      const metricData = metricDoc.data() || {};
      const previousTier = installationDoc.exists ? normalizeTier(installationDoc.data().tier) : null;
      const isNewInstallation = !installationDoc.exists;
      const testStart = testIds.length > 0 ? 3 : 2;
      const newTests = documents.slice(testStart).filter(document => !document.exists).length;
      const isNewMachine = testIds.length > 0 && !machineDoc?.exists;
      const tiers = { ...(metricData.tiers || {}) };
      if (isNewInstallation) tiers[tier] = Number(tiers[tier] || 0) + 1;
      else if (previousTier !== tier) {
        tiers[previousTier] = Math.max(0, Number(tiers[previousTier] || 0) - 1);
        tiers[tier] = Number(tiers[tier] || 0) + 1;
      }

      const next = {
        totalUsers: Number(metricData.totalUsers || 0) + (isNewInstallation ? 1 : 0),
        totalMachinesTested: Number(metricData.totalMachinesTested || 0) + (isNewMachine ? 1 : 0),
        totalTests: Number(metricData.totalTests || 0) + newTests,
        tiers,
        updatedAt: FieldValue.serverTimestamp(),
      };
      transaction.set(metricRef, next, { merge: true });
      transaction.set(installationRef, {
        tier,
        firstSeenAt: installationDoc.exists ? installationDoc.data().firstSeenAt : FieldValue.serverTimestamp(),
        lastSeenAt: FieldValue.serverTimestamp(),
      }, { merge: true });
      if (testIds.length > 0) {
        transaction.set(machineRef, {
          firstTestAt: machineDoc?.exists ? machineDoc.data().firstTestAt : FieldValue.serverTimestamp(),
          lastTestAt: FieldValue.serverTimestamp(),
          totalTests: Number(machineDoc?.data()?.totalTests || 0) + newTests,
        }, { merge: true });
      }
      for (let i = 0; i < testIds.length; i++) {
        if (!documents[testStart + i].exists) {
          transaction.set(db.collection("usageTestEvents").doc(testIds[i]), {
            installationId, machineId, createdAt: FieldValue.serverTimestamp(),
          });
        }
      }
      return publicMetrics(next);
    });
    return res.status(200).json({ success: true, metrics });
  } catch (error) {
    console.error("Error recording anonymous usage:", error);
    return res.status(500).json({ success: false, errorCode: "SERVER_ERROR" });
  }
});

// ---------------------------------------------------------------------------
// Product feedback -> protected backend -> Gmail SMTP.
// The public client never receives SMTP credentials. The endpoint accepts no
// attachments and stores only a short-lived, one-way IP hash for rate limiting.
// ---------------------------------------------------------------------------
const FEEDBACK_EMAIL = "anlvdt@gmail.com";
const MAX_FEEDBACK_PER_HOUR = 5;

exports.submitFeedback = functions
  .runWith({ secrets: [gmailAppPassword] })
  .https.onRequest(async (req, res) => {
    setPublicCors(res);
    if (req.method === "OPTIONS") return res.status(204).send("");
    if (req.method !== "POST") {
      return res.status(405).json({ success: false, errorCode: "METHOD_NOT_ALLOWED" });
    }
    if (JSON.stringify(req.body || {}).length > 16000) return invalidInput(res);

    const feedback = normalizeFeedback(req.body);
    if (!feedback) return invalidInput(res);

    const hourBucket = Math.floor(Date.now() / (60 * 60 * 1000));
    const ipHash = hashClientIp(req, "LTP_FEEDBACK_V1");
    const rateRef = db.collection("feedbackRateLimits").doc(`${ipHash}_${hourBucket}`);

    try {
      const allowed = await db.runTransaction(async transaction => {
        const snapshot = await transaction.get(rateRef);
        const count = Number(snapshot.data()?.count || 0);
        if (count >= MAX_FEEDBACK_PER_HOUR) return false;
        transaction.set(rateRef, {
          count: count + 1,
          expiresAt: Timestamp.fromMillis(Date.now() + 48 * 60 * 60 * 1000),
          updatedAt: FieldValue.serverTimestamp(),
        }, { merge: true });
        return true;
      });
      if (!allowed) {
        return res.status(429).json({ success: false, errorCode: "RATE_LIMITED" });
      }

      const transporter = nodemailer.createTransport({
        host: "smtp.gmail.com",
        port: 465,
        secure: true,
        auth: { user: FEEDBACK_EMAIL, pass: gmailAppPassword.value() },
      });
      const categoryLabels = {
        bug: "Bug", feature: "Feature", report: "Report", hardware: "Hardware", other: "Other",
      };
      const safeMessage = escapeHtml(feedback.message).replace(/\r?\n/g, "<br>");
      await transporter.sendMail({
        from: `LaptopTester Feedback <${FEEDBACK_EMAIL}>`,
        to: FEEDBACK_EMAIL,
        replyTo: feedback.replyToEmail || undefined,
        subject: `[LaptopTester][${categoryLabels[feedback.category]}] ${feedback.subject.replace(/[\r\n]+/g, " ")}`,
        text: `${feedback.message}\n\nApp: ${feedback.appVersion}\nLocale: ${feedback.locale}\nDevice: ${feedback.deviceSummary || "Not provided"}\nReply-to: ${feedback.replyToEmail || "Not provided"}`,
        html: `<h2>${escapeHtml(feedback.subject)}</h2>` +
          `<p><strong>Category:</strong> ${escapeHtml(categoryLabels[feedback.category])}</p>` +
          `<p>${safeMessage}</p><hr>` +
          `<p><strong>App:</strong> ${escapeHtml(feedback.appVersion)}<br>` +
          `<strong>Locale:</strong> ${escapeHtml(feedback.locale)}<br>` +
          `<strong>Device:</strong> ${escapeHtml(feedback.deviceSummary || "Not provided")}<br>` +
          `<strong>Reply-to:</strong> ${escapeHtml(feedback.replyToEmail || "Not provided")}</p>`,
      });
      return res.status(200).json({ success: true });
    } catch (error) {
      console.error("Feedback delivery failed:", error?.message || error);
      return res.status(500).json({ success: false, errorCode: "SERVER_ERROR" });
    }
  });
