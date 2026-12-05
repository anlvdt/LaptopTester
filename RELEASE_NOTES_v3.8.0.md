# LaptopTester v3.8.0

**Date:** 2026-08-03

## Highlights

- UI optimization + landing page update
- Dashboard quick actions + CPU reference scores
- Licensing, startup speed, detection accuracy, shop Home UX

## Publish checklist (after push)

1. Push `main` (and create/push tag `v3.8.0` if not created by CI).
2. Create GitHub Release on `anlvdt/LaptopTester` for tag `v3.8.0` (notes = this file / CHANGELOG section).
3. Attach Windows installer zip `LaptopTester-v3.8.0.zip` from CI publish — **do not invent a binary**.
4. Deploy Firebase Hosting (`firebase deploy --only hosting`) after `firebase login --reauth` so live `version.json` / changelog match the repo.

> Local status at prep time: no `v3.8.0` GitHub release yet; latest remote release was `v3.6.0`. No local Windows build artifact for 3.8.0. Firebase CLI present but credentials need reauth — deploy deferred (commit-only request).
