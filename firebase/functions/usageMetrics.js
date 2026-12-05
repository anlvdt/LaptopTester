const HASH_RE = /^[a-f0-9]{64}$/;
const TIERS = new Set(["free", "trial", "pro", "shop"]);

function normalizeTier(value) {
  return TIERS.has(value) ? value : "free";
}

function isValidUsagePayload(value) {
  if (!value || !HASH_RE.test(value.installationId || "") || !HASH_RE.test(value.machineId || "")) return false;
  if (value.tier != null && !TIERS.has(value.tier)) return false;
  if (!Array.isArray(value.testIds) || value.testIds.length > 100) return false;
  return value.testIds.every(id => HASH_RE.test(id));
}

function publicMetrics(data = {}) {
  return {
    totalUsers: Number(data.totalUsers || 0),
    totalMachinesTested: Number(data.totalMachinesTested || 0),
    totalTests: Number(data.totalTests || 0),
  };
}

module.exports = { normalizeTier, isValidUsagePayload, publicMetrics };
