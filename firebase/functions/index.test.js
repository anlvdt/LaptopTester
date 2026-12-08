const assert = require("assert");
const crypto = require("crypto");
const Module = require("module");

// ---------------------------------------------------------------------------
// Controllable in-memory mocks for firebase-functions, firebase-admin, nodemailer
// ---------------------------------------------------------------------------
const harness = {
  nowMs: 1_700_000_000_000,
  secretValue: "test-app-password-secret",
  store: new Map(), // collectionName -> Map<docId, object>
  transactionFailure: null,
  getFailure: null,
  transportConfigs: [],
  sentMails: [],
  sendMailError: null,
  initializeAppCalls: 0,
  serverTimestampToken: { __type: "serverTimestamp" },
};

function deepClone(value) {
  if (value === null || typeof value !== "object") return value;
  if (value === harness.serverTimestampToken) return value;
  if (typeof value.toMillis === "function") {
    const ms = value.toMillis();
    return { toMillis: () => ms, _ms: ms };
  }
  if (Array.isArray(value)) return value.map(deepClone);
  const out = {};
  for (const [k, v] of Object.entries(value)) {
    out[k] = deepClone(v);
  }
  return out;
}

function getCollectionMap(name) {
  if (!harness.store.has(name)) harness.store.set(name, new Map());
  return harness.store.get(name);
}

function makeSnapshot(id, raw) {
  return {
    id,
    exists: raw !== undefined,
    data: () => (raw === undefined ? undefined : deepClone(raw)),
  };
}

function makeDocRef(collectionName, docId) {
  return {
    id: docId,
    collectionName,
    path: `${collectionName}/${docId}`,
    async get() {
      if (harness.getFailure) throw harness.getFailure;
      const col = getCollectionMap(collectionName);
      return makeSnapshot(docId, col.get(docId));
    },
  };
}

const fakeDb = {
  collection(name) {
    return {
      doc(id) {
        return makeDocRef(name, id);
      },
    };
  },
  async runTransaction(fn) {
    if (harness.transactionFailure) throw harness.transactionFailure;
    const stagedWrites = [];
    const tx = {
      async get(docRef) {
        const col = getCollectionMap(docRef.collectionName);
        return makeSnapshot(docRef.id, col.get(docRef.id));
      },
      set(docRef, data, options = {}) {
        stagedWrites.push({ docRef, data: deepClone(data), merge: Boolean(options?.merge) });
      },
    };
    const result = await fn(tx);
    for (const { docRef, data, merge } of stagedWrites) {
      const col = getCollectionMap(docRef.collectionName);
      if (merge && col.has(docRef.id)) {
        col.set(docRef.id, { ...col.get(docRef.id), ...data });
      } else {
        col.set(docRef.id, data);
      }
    }
    return result;
  },
};

const mocks = {
  "firebase-functions/v1": {
    https: {
      onRequest(handler) {
        return handler;
      },
    },
    runWith(opts) {
      return {
        https: {
          onRequest(handler) {
            handler.__runWithOpts = opts;
            return handler;
          },
        },
      };
    },
  },
  "firebase-functions/params": {
    defineSecret(name) {
      return {
        name,
        value: () => harness.secretValue,
      };
    },
  },
  "firebase-admin/app": {
    initializeApp() {
      harness.initializeAppCalls += 1;
    },
  },
  "firebase-admin/firestore": {
    getFirestore() {
      return fakeDb;
    },
    FieldValue: {
      serverTimestamp() {
        return harness.serverTimestampToken;
      },
    },
    Timestamp: {
      fromMillis(ms) {
        return { toMillis: () => ms, _ms: ms };
      },
    },
  },
  nodemailer: {
    createTransport(config) {
      harness.transportConfigs.push(config);
      return {
        async sendMail(mail) {
          if (harness.sendMailError) throw harness.sendMailError;
          harness.sentMails.push(mail);
          return { messageId: "mock-msg-id" };
        },
      };
    },
  },
};

const originalLoad = Module._load;
Module._load = function patchedLoad(request, parent, isMain) {
  if (Object.prototype.hasOwnProperty.call(mocks, request)) {
    return mocks[request];
  }
  return originalLoad.call(this, request, parent, isMain);
};

let functionsModule;
try {
  delete require.cache[require.resolve("./index.js")];
  functionsModule = require("./index.js");
} finally {
  Module._load = originalLoad;
}

const { recordUsage, submitFeedback } = functionsModule;

function resetHarness(nowMs = 1_700_000_000_000) {
  harness.nowMs = nowMs;
  harness.secretValue = "test-app-password-secret";
  harness.store.clear();
  harness.transactionFailure = null;
  harness.getFailure = null;
  harness.transportConfigs.length = 0;
  harness.sentMails.length = 0;
  harness.sendMailError = null;
}

function makeReq({ method = "POST", headers = {}, ip = "198.51.100.1", remoteAddress = "198.51.100.2", body = {} } = {}) {
  const lowerHeaders = {};
  for (const [k, v] of Object.entries(headers)) {
    lowerHeaders[k.toLowerCase()] = v;
  }
  return {
    method,
    headers: lowerHeaders,
    ip,
    socket: { remoteAddress },
    body,
  };
}

function makeRes() {
  const res = {
    statusCode: 200,
    headers: {},
    jsonBody: undefined,
    sentBody: undefined,
    set(k, v) {
      this.headers[k] = v;
      return this;
    },
    status(code) {
      this.statusCode = code;
      return this;
    },
    json(payload) {
      this.jsonBody = payload;
      return this;
    },
    send(payload) {
      this.sentBody = payload;
      return this;
    },
  };
  return res;
}

function sha256(str) {
  return crypto.createHash("sha256").update(str).digest("hex");
}

function doc(collectionName, docId) {
  return getCollectionMap(collectionName).get(docId);
}

function setDoc(collectionName, docId, data) {
  getCollectionMap(collectionName).set(docId, deepClone(data));
}

async function withMockedClockAndMutedErrors(fn) {
  const realNow = Date.now;
  const realErr = console.error;
  const capturedErrors = [];
  Date.now = () => harness.nowMs;
  console.error = (...args) => capturedErrors.push(args.map(String).join(" "));
  try {
    await fn(capturedErrors);
  } finally {
    Date.now = realNow;
    console.error = realErr;
  }
}

async function runTests() {
  assert.strictEqual(harness.initializeAppCalls, 1, "initializeApp should be called once at load");
  assert.strictEqual(typeof recordUsage, "function");
  assert.strictEqual(typeof submitFeedback, "function");
  assert.ok(submitFeedback.__runWithOpts?.secrets?.length === 1, "submitFeedback should bind gmailAppPassword secret");

  const HASH_1 = "1".repeat(64);
  const HASH_2 = "2".repeat(64);
  const MACHINE_1 = "a".repeat(64);
  const TEST_1 = "b".repeat(64);
  const TEST_2 = "c".repeat(64);
  const TEST_3 = "d".repeat(64);

  // 1. CORS & HTTP method gating on recordUsage and submitFeedback
  await withMockedClockAndMutedErrors(async () => {
    resetHarness();
    const optUsage = makeRes();
    await recordUsage(makeReq({ method: "OPTIONS" }), optUsage);
    assert.strictEqual(optUsage.statusCode, 204);
    assert.strictEqual(optUsage.sentBody, "");
    assert.strictEqual(optUsage.headers["Access-Control-Allow-Origin"], "*");
    assert.strictEqual(optUsage.headers["Access-Control-Allow-Methods"], "GET, POST, OPTIONS");

    const getUsage = makeRes();
    await recordUsage(makeReq({ method: "GET" }), getUsage);
    assert.strictEqual(getUsage.statusCode, 405);
    assert.deepStrictEqual(getUsage.jsonBody, { success: false, errorCode: "METHOD_NOT_ALLOWED" });

    const optFeedback = makeRes();
    await submitFeedback(makeReq({ method: "OPTIONS" }), optFeedback);
    assert.strictEqual(optFeedback.statusCode, 204);
    assert.strictEqual(optFeedback.headers["Access-Control-Allow-Methods"], "POST, OPTIONS");

    const putFeedback = makeRes();
    await submitFeedback(makeReq({ method: "PUT" }), putFeedback);
    assert.strictEqual(putFeedback.statusCode, 405);
    assert.deepStrictEqual(putFeedback.jsonBody, { success: false, errorCode: "METHOD_NOT_ALLOWED" });
  });

  // 2. recordUsage invalid/null payload -> 400 INVALID_INPUT, no DB writes
  await withMockedClockAndMutedErrors(async () => {
    resetHarness();
    const res = makeRes();
    await recordUsage(makeReq({ body: { installationId: "bad", machineId: MACHINE_1, testIds: [] } }), res);
    assert.strictEqual(res.statusCode, 400);
    assert.strictEqual(res.jsonBody.errorCode, "INVALID_INPUT");
    assert.strictEqual(res.jsonBody.success, false);
    assert.strictEqual(harness.store.size, 0);

    const nullBodyRes = makeRes();
    await recordUsage(makeReq({ body: null }), nullBodyRes);
    assert.strictEqual(nullBodyRes.statusCode, 400);
    assert.strictEqual(nullBodyRes.jsonBody.errorCode, "INVALID_INPUT");
  });

  // 3. IP extraction & SHA-256 hashing precedence (x-appengine-user-ip vs X-Forwarded-For rightmost non-loopback vs req.ip)
  await withMockedClockAndMutedErrors(async () => {
    resetHarness(1_700_000_000_000);
    const hourBucket = Math.floor(harness.nowMs / (60 * 60 * 1000));

    // 3a. x-appengine-user-ip overrides x-forwarded-for & req.ip
    const r1 = makeRes();
    await recordUsage(makeReq({
      headers: {
        "x-appengine-user-ip": " 203.0.113.9 ",
        "x-forwarded-for": "198.51.100.55, 198.51.100.77",
      },
      ip: "192.0.2.1",
      body: { installationId: HASH_1, machineId: MACHINE_1, tier: "pro", testIds: [TEST_1] },
    }), r1);
    assert.strictEqual(r1.statusCode, 200);
    const expectedAppEngineKey = `${sha256("203.0.113.9|LTP_USAGE_V1")}_${hourBucket}`;
    assert.ok(doc("usageRateLimits", expectedAppEngineKey), "Expected rate limit keyed by trimmed x-appengine-user-ip");

    // 3b. x-forwarded-for picks rightmost non-loopback IP (ignores spoofed leftmost & trailing loopbacks)
    resetHarness(1_700_000_000_000);
    const r2 = makeRes();
    await recordUsage(makeReq({
      headers: {
        "x-forwarded-for": "9.9.9.9, 198.51.100.88, 127.0.0.1, ::1",
      },
      ip: "192.0.2.1",
      body: { installationId: HASH_1, machineId: MACHINE_1, tier: "free", testIds: [] },
    }), r2);
    assert.strictEqual(r2.statusCode, 200);
    const expectedXffKey = `${sha256("198.51.100.88|LTP_USAGE_V1")}_${hourBucket}`;
    assert.ok(doc("usageRateLimits", expectedXffKey), "Expected rate limit keyed by rightmost non-loopback XFF IP");

    // 3c. All-loopback XFF falls back to req.ip -> socket.remoteAddress -> "unknown"
    resetHarness(1_700_000_000_000);
    const r3 = makeRes();
    await recordUsage(makeReq({
      headers: { "x-forwarded-for": "127.0.0.1, ::1" },
      ip: "",
      remoteAddress: "",
      body: { installationId: HASH_1, machineId: MACHINE_1, tier: "free", testIds: [] },
    }), r3);
    assert.strictEqual(r3.statusCode, 200);
    const expectedUnknownKey = `${sha256("unknown|LTP_USAGE_V1")}_${hourBucket}`;
    assert.ok(doc("usageRateLimits", expectedUnknownKey), "Expected fallback to 'unknown'");
  });

  // 4. recordUsage 30-minute dedup window (inside window skips writes; >=30m writes) & 59->60 boundary
  await withMockedClockAndMutedErrors(async () => {
    const baseMs = 1_700_000_000_000;
    resetHarness(baseMs);
    setDoc("usageMetrics", "global", {
      totalUsers: 10,
      totalMachinesTested: 7,
      totalTests: 25,
      tiers: { pro: 4, free: 6 },
    });
    // 29m 59s ago -> within 30m window
    setDoc("usageInstallations", HASH_1, {
      tier: "pro",
      firstSeenAt: { toMillis: () => baseMs - 86_400_000 },
      lastSeenAt: { toMillis: () => baseMs - (30 * 60 * 1000 - 1) },
    });
    // Even if IP rate limit is at max, dedup window returns cached metrics cleanly without incrementing or 429
    const hourBucket = Math.floor(baseMs / (60 * 60 * 1000));
    const rateKey = `${sha256("198.51.100.1|LTP_USAGE_V1")}_${hourBucket}`;
    setDoc("usageRateLimits", rateKey, { count: 59 });

    const rDedup = makeRes();
    await recordUsage(makeReq({
      body: { installationId: HASH_1, machineId: MACHINE_1, tier: "shop", testIds: [TEST_1] },
    }), rDedup);
    assert.strictEqual(rDedup.statusCode, 200);
    assert.deepStrictEqual(rDedup.jsonBody, {
      success: true,
      metrics: { totalUsers: 10, totalMachinesTested: 7, totalTests: 25 },
    });
    assert.strictEqual(doc("usageRateLimits", rateKey).count, 59);
    assert.strictEqual(doc("usageTestEvents", TEST_1), undefined);

    // Exactly 30m00s later -> count 59 -> 60 succeeds; next call at 60 hits 429
    harness.nowMs = baseMs + 1;
    const rBoundaryAllow = makeRes();
    await recordUsage(makeReq({
      body: { installationId: HASH_1, machineId: MACHINE_1, tier: "shop", testIds: [TEST_1] },
    }), rBoundaryAllow);
    assert.strictEqual(rBoundaryAllow.statusCode, 200);
    assert.strictEqual(doc("usageRateLimits", rateKey).count, 60);

    harness.nowMs = baseMs + 31 * 60 * 1000;
    const rExpiredLimit = makeRes();
    await recordUsage(makeReq({
      body: { installationId: HASH_1, machineId: MACHINE_1, tier: "shop", testIds: [TEST_1] },
    }), rExpiredLimit);
    assert.strictEqual(rExpiredLimit.statusCode, 429);
    assert.deepStrictEqual(rExpiredLimit.jsonBody, { success: false, errorCode: "RATE_LIMITED" });
  });

  // 5. recordUsage transactions: new installation, duplicate testIds dedup, tier migration, clamped decrement, existing testIds
  await withMockedClockAndMutedErrors(async () => {
    const baseMs = 1_700_000_000_000;
    resetHarness(baseMs);

    // 5a. New installation + new machine + duplicate testId in payload
    const rNew = makeRes();
    await recordUsage(makeReq({
      body: { installationId: HASH_1, machineId: MACHINE_1, tier: "pro", testIds: [TEST_1, TEST_1, TEST_2] },
    }), rNew);
    assert.strictEqual(rNew.statusCode, 200);
    assert.deepStrictEqual(rNew.jsonBody, {
      success: true,
      metrics: { totalUsers: 1, totalMachinesTested: 1, totalTests: 2 },
    });
    assert.deepStrictEqual(doc("usageMetrics", "global").tiers, { pro: 1 });
    assert.strictEqual(doc("usageMachines", MACHINE_1).totalTests, 2);
    assert.ok(doc("usageTestEvents", TEST_1));
    assert.ok(doc("usageTestEvents", TEST_2));

    const hourBucket = Math.floor(baseMs / (60 * 60 * 1000));
    const rateDoc = doc("usageRateLimits", `${sha256("198.51.100.1|LTP_USAGE_V1")}_${hourBucket}`);
    assert.strictEqual(rateDoc.count, 1);
    assert.strictEqual(rateDoc.expiresAt.toMillis(), baseMs + 48 * 60 * 60 * 1000);

    // 5b. Advance >30m, same installation switches tier pro -> shop, submits 1 old test + 1 new test
    harness.nowMs = baseMs + 31 * 60 * 1000;
    const rUpdate = makeRes();
    await recordUsage(makeReq({
      body: { installationId: HASH_1, machineId: MACHINE_1, tier: "shop", testIds: [TEST_1, TEST_3] },
    }), rUpdate);
    assert.strictEqual(rUpdate.statusCode, 200);
    assert.deepStrictEqual(rUpdate.jsonBody, {
      success: true,
      metrics: { totalUsers: 1, totalMachinesTested: 1, totalTests: 3 },
    });
    assert.deepStrictEqual(doc("usageMetrics", "global").tiers, { pro: 0, shop: 1 });
    assert.strictEqual(doc("usageMachines", MACHINE_1).totalTests, 3);
    assert.strictEqual(doc("usageInstallations", HASH_1).tier, "shop");

    // 5c. New installation with empty testIds does NOT increment totalMachinesTested or create machine doc
    const rNoTests = makeRes();
    await recordUsage(makeReq({
      body: { installationId: HASH_2, machineId: "e".repeat(64), testIds: [] },
    }), rNoTests);
    assert.strictEqual(rNoTests.statusCode, 200);
    assert.deepStrictEqual(rNoTests.jsonBody, {
      success: true,
      metrics: { totalUsers: 2, totalMachinesTested: 1, totalTests: 3 },
    });
    assert.strictEqual(doc("usageMachines", "e".repeat(64)), undefined);
    assert.strictEqual(doc("usageMetrics", "global").tiers.free, 1);

    // 5d. Tier decrement clamps at 0 when previousTier count was already 0/missing
    harness.nowMs = baseMs + 62 * 60 * 1000;
    setDoc("usageMetrics", "global", { totalUsers: 2, totalMachinesTested: 1, totalTests: 3, tiers: {} });
    const rClamp = makeRes();
    await recordUsage(makeReq({
      body: { installationId: HASH_1, machineId: MACHINE_1, tier: "trial", testIds: [] },
    }), rClamp);
    assert.strictEqual(rClamp.statusCode, 200);
    assert.strictEqual(doc("usageMetrics", "global").tiers.shop, 0);
    assert.strictEqual(doc("usageMetrics", "global").tiers.trial, 1);
  });

  // 6. recordUsage error path -> 500 SERVER_ERROR
  await withMockedClockAndMutedErrors(async (errs) => {
    resetHarness();
    harness.getFailure = new Error("firestore unavailable");
    const res = makeRes();
    await recordUsage(makeReq({
      body: { installationId: HASH_1, machineId: MACHINE_1, testIds: [] },
    }), res);
    assert.strictEqual(res.statusCode, 500);
    assert.deepStrictEqual(res.jsonBody, { success: false, errorCode: "SERVER_ERROR" });
    assert.ok(errs.some(m => m.includes("Error recording anonymous usage")));
  });

  // 7. submitFeedback 16KB payload cap & invalid feedback validation
  await withMockedClockAndMutedErrors(async () => {
    resetHarness();
    // 7a. Oversized payload (> 16000 serialized bytes) rejected BEFORE rate limit or nodemailer
    const bigRes = makeRes();
    await submitFeedback(makeReq({
      body: {
        category: "bug",
        subject: "Valid subject",
        message: "Valid message body that is long enough",
        extraPadding: "x".repeat(16001),
      },
    }), bigRes);
    assert.strictEqual(bigRes.statusCode, 400);
    assert.strictEqual(bigRes.jsonBody.errorCode, "INVALID_INPUT");
    assert.strictEqual(harness.store.size, 0);
    assert.strictEqual(harness.transportConfigs.length, 0);

    // 7b. Invalid normalized feedback (too short / invalid email)
    const badRes = makeRes();
    await submitFeedback(makeReq({
      body: { category: "bug", subject: "ab", message: "too short", replyToEmail: "invalid" },
    }), badRes);
    assert.strictEqual(badRes.statusCode, 400);
    assert.strictEqual(badRes.jsonBody.errorCode, "INVALID_INPUT");
  });

  // 8. submitFeedback rate limit boundary (4->5 allowed, 5->429 rejected without sending email)
  await withMockedClockAndMutedErrors(async () => {
    const baseMs = 1_700_000_000_000;
    resetHarness(baseMs);
    const hourBucket = Math.floor(baseMs / (60 * 60 * 1000));
    const rateKey = `${sha256("198.51.100.1|LTP_FEEDBACK_V1")}_${hourBucket}`;
    setDoc("feedbackRateLimits", rateKey, { count: 4 });

    const r5 = makeRes();
    await submitFeedback(makeReq({
      body: {
        category: "feature",
        subject: "Add CSV export",
        message: "Please add CSV export for battery health logs.",
      },
    }), r5);
    assert.strictEqual(r5.statusCode, 200);
    assert.strictEqual(doc("feedbackRateLimits", rateKey).count, 5);
    assert.strictEqual(harness.sentMails.length, 1);
    assert.strictEqual(harness.sentMails[0].replyTo, undefined);
    assert.ok(harness.sentMails[0].text.includes("Device: Not provided"));

    const r6 = makeRes();
    await submitFeedback(makeReq({
      body: {
        category: "feature",
        subject: "Add CSV export",
        message: "Please add CSV export for battery health logs.",
      },
    }), r6);
    assert.strictEqual(r6.statusCode, 429);
    assert.deepStrictEqual(r6.jsonBody, { success: false, errorCode: "RATE_LIMITED" });
    assert.strictEqual(harness.transportConfigs.length, 1);
    assert.strictEqual(harness.sentMails.length, 1);
  });

  // 9. submitFeedback success path: SMTP transport config, HTML escaping, subject CRLF stripping, replyTo
  await withMockedClockAndMutedErrors(async () => {
    const baseMs = 1_700_000_000_000;
    resetHarness(baseMs);
    harness.secretValue = "smtp-secret-xyz";

    const res = makeRes();
    await submitFeedback(makeReq({
      headers: { "x-appengine-user-ip": "203.0.113.55" },
      body: {
        category: "hardware",
        subject: "Sensor\r\ninjection <test>",
        message: "Line 1 <script>alert(1)</script>\nLine 2 & \"quotes\"",
        replyToEmail: "Buyer@Example.com",
        appVersion: "3.9.1",
        locale: "en",
        deviceSummary: "ThinkPad X1 <Gen11>",
      },
    }), res);

    assert.strictEqual(res.statusCode, 200);
    assert.deepStrictEqual(res.jsonBody, { success: true });

    const hourBucket = Math.floor(baseMs / (60 * 60 * 1000));
    const rateDoc = doc("feedbackRateLimits", `${sha256("203.0.113.55|LTP_FEEDBACK_V1")}_${hourBucket}`);
    assert.strictEqual(rateDoc.count, 1);

    assert.strictEqual(harness.transportConfigs.length, 1);
    assert.deepStrictEqual(harness.transportConfigs[0], {
      host: "smtp.gmail.com",
      port: 465,
      secure: true,
      auth: { user: "anlvdt@gmail.com", pass: "smtp-secret-xyz" },
    });

    assert.strictEqual(harness.sentMails.length, 1);
    const mail = harness.sentMails[0];
    assert.strictEqual(mail.to, "anlvdt@gmail.com");
    assert.strictEqual(mail.replyTo, "buyer@example.com");
    assert.strictEqual(mail.subject, "[LaptopTester][Hardware] Sensor injection <test>");
    assert.ok(!mail.subject.includes("\r") && !mail.subject.includes("\n"));
    assert.ok(mail.html.includes("&lt;script&gt;alert(1)&lt;/script&gt;<br>Line 2 &amp; &quot;quotes&quot;"));
    assert.ok(mail.html.includes("ThinkPad X1 &lt;Gen11&gt;"));
  });

  // 10. submitFeedback nodemailer error & Firestore transaction error -> 500 SERVER_ERROR without leaking secret
  await withMockedClockAndMutedErrors(async (errs) => {
    resetHarness();
    harness.sendMailError = new Error("SMTP 535 Authentication failed");
    const mailErrRes = makeRes();
    await submitFeedback(makeReq({
      body: {
        category: "bug",
        subject: "Crash on export",
        message: "Exporting PDF failed when path contains spaces.",
      },
    }), mailErrRes);
    assert.strictEqual(mailErrRes.statusCode, 500);
    assert.deepStrictEqual(mailErrRes.jsonBody, { success: false, errorCode: "SERVER_ERROR" });
    assert.ok(!JSON.stringify(mailErrRes.jsonBody).includes(harness.secretValue));
    assert.ok(errs.some(m => m.includes("SMTP 535 Authentication failed")));

    resetHarness();
    harness.transactionFailure = new Error("tx aborted");
    const txErrRes = makeRes();
    await submitFeedback(makeReq({
      body: {
        category: "other",
        subject: "General note",
        message: "Testing Firestore transaction error handling path.",
      },
    }), txErrRes);
    assert.strictEqual(txErrRes.statusCode, 500);
    assert.deepStrictEqual(txErrRes.jsonBody, { success: false, errorCode: "SERVER_ERROR" });
  });

  console.log("index.test.js: all passed (10 test suites)");
}

runTests().catch((err) => {
  console.error(err);
  process.exit(1);
});
