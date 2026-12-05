// Runtime: nodejs22 (see firebase.json).
// Keep the existing first-generation function contract while using the current
// SDK. The v1 compatibility entry point retains runWith/https.onRequest.
const functions = require("firebase-functions/v1");
const { defineSecret } = require("firebase-functions/params");
const { initializeApp } = require("firebase-admin/app");
const { getFirestore, FieldValue, Timestamp } = require("firebase-admin/firestore");
const { getAuth } = require("firebase-admin/auth");
const crypto = require("crypto");
const nodemailer = require("nodemailer");
const { normalizeTier, isValidUsagePayload, publicMetrics } = require("./usageMetrics");
const { normalizeFeedback, escapeHtml } = require("./feedbackValidation");

// GitHub PAT for the release automation, stored in Cloud Secret Manager.
// Set once with: firebase functions:secrets:set GITHUB_TOKEN
const githubToken = defineSecret("GITHUB_TOKEN");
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
  // Firebase Functions terminate Google's load balancer; the caller IP is only
  // reliable via the first hop of X-Forwarded-For.
  const xff = req.headers["x-forwarded-for"];
  if (typeof xff === "string" && xff.length > 0) return xff.split(",")[0].trim();
  return req.headers["x-appengine-user-ip"] || req.connection?.remoteAddress || "unknown";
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
  const USAGE_REPORT_MIN_INTERVAL_MS = 30 * 60 * 1000;

  try {
    const installationSnap = await installationRef.get();
    const lastSeenMs = installationSnap.data()?.lastSeenAt?.toMillis?.();
    if (lastSeenMs && Date.now() - lastSeenMs < USAGE_REPORT_MIN_INTERVAL_MS) {
      const metricSnap = await metricRef.get();
      return res.status(200).json({ success: true, metrics: publicMetrics(metricSnap.data() || {}) });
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
    const ipHash = crypto.createHash("sha256")
      .update(`${getClientIp(req)}|LTP_FEEDBACK_V1`)
      .digest("hex");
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

// ---------------------------------------------------------------------------
// Admin automation (Firebase Auth + GitHub Actions release pipeline)
// ---------------------------------------------------------------------------
const ADMIN_EMAILS = ["anlvdt@gmail.com"];

function setAdminCors(res) {
  res.set("Access-Control-Allow-Origin", "*");
  res.set("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
  res.set("Access-Control-Allow-Headers", "Content-Type, Authorization");
}

/**
 * Admin gate for HTTP automation endpoints.
 * Accepts only a Firebase Auth ID token for an allowlisted admin email.
 */
async function verifyAdminRequest(req) {
  const authHeader = req.headers.authorization;
  if (!authHeader || !authHeader.startsWith("Bearer ")) {
    return null;
  }
  try {
    const idToken = authHeader.split("Bearer ")[1];
    const decoded = await getAuth().verifyIdToken(idToken);
    if (!ADMIN_EMAILS.includes(decoded.email)) {
      return null;
    }
    return decoded;
  } catch {
    return null;
  }
}

function getGithubToken() {
  return process.env.GITHUB_TOKEN || githubToken.value() || "";
}

/**
 * POST /adminTriggerRelease
 * Body: { version, changelog }
 * Triggers GitHub Actions release workflow via repository_dispatch.
 */
exports.adminTriggerRelease = functions
  .runWith({ secrets: [githubToken] })
  .https.onRequest(async (req, res) => {
  setAdminCors(res);
  if (req.method === "OPTIONS") {
    return res.status(204).send("");
  }
  if (req.method !== "POST") {
    return res.status(405).json({ success: false, message: "Method not allowed" });
  }

  const adminUser = await verifyAdminRequest(req);
  if (!adminUser) {
    return res.status(403).json({ success: false, message: "Unauthorized" });
  }

  const token = getGithubToken();
  if (!token) {
    return res.status(500).json({
      success: false,
      message: "GITHUB_TOKEN chưa cấu hình trên Firebase Functions",
    });
  }

  const { version, changelog } = req.body || {};
  if (!version || !/^\d+\.\d+\.\d+$/.test(version)) {
    return res.status(400).json({
      success: false,
      message: "version phải có dạng X.Y.Z",
    });
  }

  try {
    const response = await fetch(
      "https://api.github.com/repos/anlvdt/LaptopTester/dispatches",
      {
        method: "POST",
        headers: {
          Authorization: `Bearer ${token}`,
          Accept: "application/vnd.github+json",
          "X-GitHub-Api-Version": "2022-11-28",
          "Content-Type": "application/json",
        },
        body: JSON.stringify({
          event_type: "admin-release",
          client_payload: {
            version,
            changelog: changelog || `Release v${version}`,
            triggered_by: adminUser.email,
          },
        }),
      }
    );

    if (!response.ok) {
      const body = await response.text();
      console.error("GitHub dispatch failed:", response.status, body);
      return res.status(502).json({
        success: false,
        message: "Không thể kích hoạt GitHub Actions",
        detail: body,
      });
    }

    return res.status(200).json({
      success: true,
      message: `Đã kích hoạt phát hành v${version}`,
      version,
    });
  } catch (error) {
    console.error("adminTriggerRelease error:", error);
    return res.status(500).json({ success: false, message: error.message });
  }
});

/**
 * GET /adminGetReleaseStatus
 * Returns latest release workflow run status from GitHub Actions.
 */
exports.adminGetReleaseStatus = functions
  .runWith({ secrets: [githubToken] })
  .https.onRequest(async (req, res) => {
  setAdminCors(res);
  if (req.method === "OPTIONS") {
    return res.status(204).send("");
  }
  if (req.method !== "GET") {
    return res.status(405).json({ success: false, message: "Method not allowed" });
  }

  const adminUser = await verifyAdminRequest(req);
  if (!adminUser) {
    return res.status(403).json({ success: false, message: "Unauthorized" });
  }

  const token = getGithubToken();
  if (!token) {
    return res.status(500).json({
      success: false,
      message: "GITHUB_TOKEN chưa cấu hình",
    });
  }

  try {
    const response = await fetch(
      "https://api.github.com/repos/anlvdt/LaptopTester/actions/workflows/release.yml/runs?per_page=1",
      {
        headers: {
          Authorization: `Bearer ${token}`,
          Accept: "application/vnd.github+json",
          "X-GitHub-Api-Version": "2022-11-28",
        },
      }
    );

    if (!response.ok) {
      const body = await response.text();
      return res.status(502).json({ success: false, message: body });
    }

    const data = await response.json();
    const run = data.workflow_runs?.[0];
    if (!run) {
      return res.status(200).json({ success: true, run: null });
    }

    return res.status(200).json({
      success: true,
      run: {
        id: run.id,
        status: run.status,
        conclusion: run.conclusion,
        html_url: run.html_url,
        created_at: run.created_at,
        updated_at: run.updated_at,
        head_branch: run.head_branch,
        event: run.event,
      },
    });
  } catch (error) {
    console.error("adminGetReleaseStatus error:", error);
    return res.status(500).json({ success: false, message: error.message });
  }
});
