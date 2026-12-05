const assert = require("assert");
const { normalizeTier, isValidUsagePayload, publicMetrics } = require("./usageMetrics");

const hash = "a".repeat(64);
assert.strictEqual(normalizeTier("shop"), "shop");
assert.strictEqual(normalizeTier("invalid"), "free");
assert.strictEqual(isValidUsagePayload({ installationId: hash, machineId: hash, tier: "trial", testIds: [hash] }), true);
assert.strictEqual(isValidUsagePayload({ installationId: "bad", machineId: hash, testIds: [] }), false);
assert.strictEqual(isValidUsagePayload({ installationId: hash, machineId: hash, testIds: Array(101).fill(hash) }), false);
assert.deepStrictEqual(publicMetrics({ totalUsers: 3, totalMachinesTested: 2, totalTests: 9 }),
  { totalUsers: 3, totalMachinesTested: 2, totalTests: 9 });
console.log("usageMetrics.test.js: all passed");
