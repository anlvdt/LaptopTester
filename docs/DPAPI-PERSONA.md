# DPAPI Storage Scope — Persona Documentation (M-5)

**Feature:** codebase-audit, M-5 DPAPI Persona
**Status:** Design decision documented and accepted (2026-08 audit).

## What the application encrypts, and how

Two secrets are persisted to local disk: the **license data** (machine-bound
activation records for Pro / Shop / Trial licenses) and the user's **LLM API
key** entered in Settings. Both are encrypted before writing, using Windows
DPAPI through `ProtectedData.Protect` / `ProtectedData.Unprotect` with the
**`DataProtectionScope.CurrentUser`** scope:

| Secret | Writer | Scope | Storage |
| --- | --- | --- | --- |
| License data (`license.dat`) | `LicenseService` (AES key derived from DPAPI-protected material) | `CurrentUser` | `%LOCALAPPDATA%` |
| LLM API token (Settings) | `SettingsService.ProtectToken` (`DPAPI:` prefix) | `CurrentUser` | `%APPDATA%\settings.json` |

## Which persona does this design serve?

`CurrentUser` scope binds the decryption key to the **Windows user profile**.
The same ciphertext cannot be decrypted by any other Windows account on the
machine, and the decryption key never leaves the profile's DPAPI store.

This matches the **individual professional / personal persona**: one person,
one machine, one Windows account. License activation happens once and keeps
working across reboots, updates, and application launches with zero extra
effort. This is the dominant usage pattern for LaptopTester Pro and the
scenario the product is optimized for.

## Why not `LocalMachine`?

The alternative, `DataProtectionScope.LocalMachine`, would let **any** Windows
account on the machine decrypt the license and the API key. That is a weaker
confidentiality guarantee: a colleague, a customer sitting at the technician's
bench, or malware running under a different account could read the secrets
directly from disk. `CurrentUser` is deliberately chosen to keep secrets
confined to the operator's own profile, which is the safer default for a tool
that may hold a customer's machine during inspection.

## Trade-off for the Shop (multi-user) persona

For the **Shop license persona** — several technicians sharing one Windows
machine — `CurrentUser` scope means the secrets follow the profile, not the
hardware:

| Situation | Behavior |
| --- | --- |
| Technician A activates on account A | Activation binds to account A only |
| Technician B logs in on the same PC | The license appears **not activated**; B must activate on B's profile |
| Profile is deleted / rebuilt | Activation is lost on that profile; re-activate (server allows re-grant within machine limits) |

This is an **accepted trade-off**, not a bug: per-profile activation is a
visible, honest signal of who activated the license, and it avoids leaking
one technician's API key or license to all other accounts on the bench PC.
It also keeps each shop able to run one Windows account per workstation
(see workarounds below) without any product change.

## Recommended shop workarounds

1. **One shared Windows account per workstation.** The shop creates a single
   local account (e.g. `Technicians`) that all staff log into on that machine.
   Activation is done once; every technician on that bench inherits it.
2. **Activate on the admin account** if technicians elevate or switch users
   rarely; the shop then treats the admin profile as the licensed identity.
3. **Per-technician activations** when staff rotate across machines: each
   technician activates once per machine they use; the license's
   machine-count entitlement is designed for this.

## If a future release needs machine-scoped storage

Switching to `LocalMachine` is a one-argument change in
`SettingsService.ProtectToken` / `UnprotectToken` and the corresponding
`LicenseService` call sites, at the cost of the confidentiality guarantees
described above. It should only be considered if the shop persona measurably
dominates usage and the bench is a physically controlled environment. Until
then, the guidance to customers is documented in `README.md` and the in-app
`settings.aisecurity` localization string ("API keys stay on this PC (DPAPI)").

## Related code pointers

- `src/LaptopTesterPro.Core/Services/SettingsService.cs` — `ProtectToken` /
  `UnprotectToken`, `CurrentUser` scope, `DPAPI:` prefix migration.
- `src/LaptopTesterPro.Core/Services/LicenseService.cs` — license persistence
  built on DPAPI-derived keying material (same scope).
- CI: `src/LaptopTesterPro.Tests/UI/MainWindowAutomationTests.cs` and
  `AccessibilityAuditTests.cs` exercise the live UI; the DPAPI behavior itself
  is covered by existing unit tests that mock `ProtectedData` paths.
