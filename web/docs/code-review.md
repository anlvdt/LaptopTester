# Laptopia Code Review Rubric

Status: active  
Use with: `/review`, PR review, or commit review  
Last reviewed: 2026-06-03

## Review Priority

Lead with findings. Sort by severity and include file and line references.

## P0: Must Fix Before Ship

- Misleading diagnostic claims, such as treating browser estimates as certified measurements.
- Security regressions: SSRF, open redirects, leaked secrets, missing rate limits, unsafe headers, or user-controlled upstream URLs.
- False pass/fail paths in quick or detailed tests.
- Camera or microphone streams that continue after completion or navigation.
- External redirects that can be abused for arbitrary destinations.

## P1: Should Fix Before Production

- Inconsistent Vietnamese/English user-facing copy.
- UI states that are inaccessible by keyboard or unclear to screen readers.
- Mobile overflow not contained to the intended scroller.
- Test metrics that cannot explain the final result.
- Network, battery, display, speaker, or touchpad wording that overstates browser capability.

## P2: Improve Soon

- Large components that should be split after behavior stabilizes.
- Duplicate scoring or capture logic between quick and detailed tests.
- Missing docs for a changed protocol.
- Missing visual regression coverage for important flows.

## Expected Verification

For behavior changes, reviewers should look for:

- `npm run lint`
- `npm run build`
- `npm run test:security` when relevant
- Browser visual checks for affected routes
- Explicit statement of untested areas

## Claim Boundary Checklist

Ask these questions before approving:

- Is every result labeled as user-confirmed, browser-observed, estimated, or unavailable?
- Does the report avoid laboratory, certification, or guaranteed-health language?
- Are unsupported browser states rendered as `N/A` or equivalent, not as pass?
- Does quick test require meaningful interaction before marking a sensitive test as passed?
- Are generated patterns described as visual inspection aids, not physical sensor measurements?
