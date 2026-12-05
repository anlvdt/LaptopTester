import assert from "node:assert/strict";
import { spawn } from "node:child_process";

const port = 3217;
const spawnedOrigin = `http://127.0.0.1:${port}`;
let server = null;
let output = "";

async function ready(origin) {
  try {
    return (await fetch(`${origin}/api/health`)).ok;
  } catch {
    return false;
  }
}

async function getOrigin() {
  if (await ready("http://127.0.0.1:3000")) return "http://127.0.0.1:3000";
  server = spawn("npm", ["run", "dev", "--", "--hostname", "127.0.0.1", "--port", String(port)], {
    stdio: ["ignore", "pipe", "pipe"],
  });
  server.stdout.on("data", (chunk) => { output += chunk; });
  server.stderr.on("data", (chunk) => { output += chunk; });
  for (let attempt = 0; attempt < 80; attempt += 1) {
    if (await ready(spawnedOrigin)) return spawnedOrigin;
    await new Promise((resolve) => setTimeout(resolve, 250));
  }
  throw new Error(`Dev server did not start:\n${output}`);
}

try {
  const origin = await getOrigin();
  const health = await fetch(`${origin}/api/health`);
  assert.equal(health.status, 200);

  for (const path of [
    "/api/advisor",
    "/api/software",
    "/api/live/steam?appId=1",
    "/api/live/wikidata?q=laptop",
    "/api/affiliate/deals",
    "/api/affiliate/deal-click?id=anything",
    "/api/offers/live-feed",
  ]) {
    assert.equal((await fetch(`${origin}${path}`)).status, 404, `${path} must remain removed`);
  }

  console.log("Security regression checks passed.");
} finally {
  server?.kill("SIGTERM");
}
