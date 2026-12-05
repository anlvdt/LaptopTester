# LaptopTester — Optional Desktop Backend (`firebase/`)

## Overview

Optional Firebase Cloud Functions supporting the Windows WPF desktop application under **GNU General Public License v3.0 (`GPL-3.0`)** (`/LICENSE`). Firebase Hosting and landing pages have been retired; all releases are published directly via GitHub Releases (`https://github.com/anlvdt/LaptopTester/releases`).

## Cloud Functions (`firebase/functions/`)

| Endpoint | Purpose |
|----------|---------|
| `recordUsage` | Optional anonymous aggregate usage counter (hashed installation/machine IDs only; no hardware specs, serials, or personal data). |
| `submitFeedback` | In-app bug/feature feedback delivery via `smtp.gmail.com:465` using `GMAIL_APP_PASSWORD` secret and hourly IP-hash rate limiting. |

## Local Verification & Deployment

```bash
cd firebase/functions
npm install
npm test
node -c index.js

# Deploy manually if needed:
# firebase functions:secrets:set GMAIL_APP_PASSWORD
# firebase deploy --only functions,firestore:rules,storage --project laptoptester
```

## Security Posture

- Both `firestore.rules` and `storage.rules` enforce default-deny (`allow read, write: if false;`). Cloud Functions access Firestore exclusively via Firebase Admin SDK.
