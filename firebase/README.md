# LaptopTester — Firebase Backend

## Overview

- **Landing Page (Firebase Hosting):** https://www.laptoptester.io.vn/ (`firebase/public/`)
- **Release Console:** `firebase/admin-tools/admin.html` (local admin tool authenticated via Firebase Auth, calling `adminTriggerRelease` / `adminGetReleaseStatus`).
- **License Model:** Non-commercial open source under **PolyForm Noncommercial License 1.0.0** (`/LICENSE`). All app features are unlocked locally with zero license keys, ads, donations, or watermarks.

## Cloud Functions (`firebase/functions/`)

| Endpoint | Purpose |
|----------|---------|
| `recordUsage` | Optional anonymous aggregate usage counter (hashed installation/machine IDs only; no hardware specs, serials, or personal data). |
| `submitFeedback` | In-app bug/feature feedback delivery via `smtp.gmail.com:465` using `GMAIL_APP_PASSWORD` secret and hourly IP-hash rate limiting. |
| `adminTriggerRelease` | Maintainer-only (`Firebase Auth` allowlist) dispatch for GitHub Actions `release.yml`. |
| `adminGetReleaseStatus` | Maintainer-only status poller for the latest GitHub Actions `release.yml` workflow run. |

## Local Verification & Deployment

```bash
# Build landing page Tailwind CSS
cd firebase
npm run build:css

# Run Cloud Functions unit tests
cd functions
npm install
npm test

# Deploy manually when approved
# firebase functions:secrets:set GMAIL_APP_PASSWORD
# firebase functions:secrets:set GITHUB_TOKEN
# firebase deploy
```

## Security Posture

- Both `firestore.rules` and `storage.rules` enforce default-deny (`allow read, write: if false;`). Cloud Functions access Firestore exclusively via Firebase Admin SDK.
