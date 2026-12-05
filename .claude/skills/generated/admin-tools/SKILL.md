---
name: admin-tools
description: "Skill for the Admin-tools area of LaptopTesterPro. 4 symbols across 2 files."
---

# Admin-tools

4 symbols | 2 files | Cohesion: 100%

## When to Use

- Working with code in `firebase/`
- Understanding how generateLicenseKey, createLicense, generateLicenseKey work
- Modifying admin-tools-related functionality

## Key Files

| File | Symbols |
|------|---------|
| `firebase/admin-tools/generate-license.js` | generateLicenseKey, createLicense |
| `firebase/public/admin-tools/generate-license.js` | generateLicenseKey, createLicense |

## Key Symbols

| Symbol | Type | File | Line |
|--------|------|------|------|
| `generateLicenseKey` | Function | `firebase/admin-tools/generate-license.js` | 22 |
| `createLicense` | Function | `firebase/admin-tools/generate-license.js` | 34 |
| `generateLicenseKey` | Function | `firebase/public/admin-tools/generate-license.js` | 22 |
| `createLicense` | Function | `firebase/public/admin-tools/generate-license.js` | 34 |

## How to Explore

1. `gitnexus_context({name: "generateLicenseKey"})` — see callers and callees
2. `gitnexus_query({query: "admin-tools"})` — find related execution flows
3. Read key files listed above for implementation details
