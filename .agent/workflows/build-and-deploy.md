---
description: Build, obfuscate, and deploy LaptopTester (release + landing page + admin page)
---

# Build & Deploy Workflow

## Prerequisites
- .NET 8 SDK installed
- `gh` CLI authenticated (`gh auth login`)
- `firebase-tools` available (`npx firebase-tools`)
- Obfuscar installed (`dotnet tool install --global Obfuscar.GlobalTool`)

---

## 1. Bump Version

Update version in **3 places**:

// turbo-all

1. **csproj**: `src/LaptopTesterPro.UI/LaptopTesterPro.UI.csproj` → `<Version>X.Y.Z</Version>`
2. **UpdateDialog**: `src/LaptopTesterPro.UI/Views/UpdateDialog.xaml` → `Text="vX.Y.Z"`
3. **Landing page**: `firebase/public/index.html` → hero badge, 2 download links, footer

---

## 2. Build & Test

```powershell
# Build
dotnet build src/LaptopTesterPro.sln --verbosity quiet

# Test (must be 503/503 passed)
dotnet test src/LaptopTesterPro.sln --verbosity quiet

# Publish release
dotnet publish src/LaptopTesterPro.UI/LaptopTesterPro.UI.csproj -c Release -r win-x64 --self-contained false -o release/LaptopTester-vX.Y.Z
```

---

## 3. Obfuscate

```powershell
# Run Obfuscar (config: obfuscar.xml)
obfuscar.console obfuscar.xml

# Copy obfuscated DLLs back into release folder
Copy-Item release/LaptopTester-vX.Y.Z-obfuscated/LaptopTesterPro.dll release/LaptopTester-vX.Y.Z/ -Force
Copy-Item release/LaptopTester-vX.Y.Z-obfuscated/LaptopTesterPro.Core.dll release/LaptopTester-vX.Y.Z/ -Force
```

> **Note**: Update `obfuscar.xml` paths if version changes (InPath/OutPath).

---

## 4. Create ZIP & GitHub Release

### ⚠️ Two GitHub repos!

| Repo | Visibility | Purpose |
|------|-----------|---------|
| `anlvdt/LaptopTesterPro` | **Private** | Source code & development releases |
| `anlvdt/LaptopTester` | **Public** | Download releases (landing page links here) |

> **CRITICAL**: Landing page download links MUST point to the **public** repo (`LaptopTester`).
> Private repo URLs return 404 for unauthenticated users!

```powershell
# Create zip
Compress-Archive -Path "release/LaptopTester-vX.Y.Z/*" -DestinationPath "release/LaptopTester-vX.Y.Z.zip" -Force

# Release on PRIVATE repo (source tracking)
gh release create vX.Y.Z "release/LaptopTester-vX.Y.Z.zip" --repo anlvdt/LaptopTesterPro --title "LaptopTester vX.Y.Z" --notes "Release notes here" --latest

# Release on PUBLIC repo (user downloads)
gh release create vX.Y.Z "release/LaptopTester-vX.Y.Z.zip" --repo anlvdt/LaptopTester --title "LaptopTester vX.Y.Z" --notes "Release notes here" --latest
```

Or to **update an existing release**:
```powershell
gh release upload vX.Y.Z "release/LaptopTester-vX.Y.Z.zip" --repo anlvdt/LaptopTester --clobber
```

---

## 5. Update Landing Page & version.json

After creating the release, update these files:

### 5a. `firebase/public/index.html`
- **Hero badge** (line ~238): version number `Phiên bản X.Y`
- **Hero download button** (line ~257): `https://github.com/anlvdt/LaptopTester/releases/download/vX.Y.Z/LaptopTester-vX.Y.Z.zip`
- **Pricing free download** (line ~733): same URL as above
- **"Mới trong" badge** (line ~557): version number
- **i18n `feat.new`** (line ~1026): `'Mới trong vX.Y'`

### 5b. `firebase/public/version.json`
```json
{
  "version": "X.Y.Z",
  "version_code": XYZ,
  "download_url": "https://github.com/anlvdt/LaptopTester/releases/download/vX.Y.Z/LaptopTester-vX.Y.Z.zip",
  "release_date": "YYYY-MM-DD",
  "changelog": ["..."],
  "min_version": "3.0.0",
  "force_update": false
}
```

### 5c. Version sync is now automated
`scripts/bump-version.py` updates the landing + changelog + version.json in one pass.
There is no longer a root-level mirror at `firebase/index.html` (removed — it drifted).
Do not re-create it.

---

## 6. Deploy Firebase

```bash
cd firebase

# Deploy landing page + changelog (default project: laptoptester)
firebase deploy --only hosting
```

- Landing page source: `firebase/public/index.html`
- Changelog source: `firebase/public/changelog.html`
- **Admin panel is LOCAL ONLY** (`firebase/admin-tools/admin.html` — Firebase Auth +
  `isAdmin()` Firestore rules). It is NOT deployed to Hosting; do not re-add it.

---

## 7. Git Commit & Push

```bash
git add -A
git commit -m "chore: bump to vX.Y.Z - [description]"
git push origin main
```

---

## Quick Reference

| File | Purpose |
|------|---------|
| `obfuscar.xml` | Obfuscation config |
| `firebase/.firebaserc` | Firebase project aliases |
| `firebase/firebase.json` | Hosting config |
| `firebase/public/` | Deployed hosting content |
| `firebase/public/version.json` | App update check endpoint |
| `firebase/admin-tools/` | Admin source (backup) |
