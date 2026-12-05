import { NextResponse } from "next/server";

export const dynamic = "force-dynamic";

function getBuildId(): string {
  return (
    process.env.NEXT_PUBLIC_BUILD_ID ||
    process.env.BUILD_ID ||
    process.env.VERCEL_GIT_COMMIT_SHA ||
    "dev"
  );
}

/**
 * Lightweight liveness probe. No auth, no upstream calls, no rate-limit bucket.
 * Safe for load balancers and deploy smoke checks.
 */
export async function GET() {
  return NextResponse.json(
    {
      ok: true,
      service: "laptopia",
      buildId: getBuildId(),
      checkedAt: new Date().toISOString(),
      node: process.version,
    },
    {
      headers: {
        "Cache-Control": "no-store",
      },
    },
  );
}
