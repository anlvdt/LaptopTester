# USB License Hardening — Evidence Context

## Source identity

- Source root: `/Users/anle/Desktop/01_DEV_PROJECTS/MyApps/LaptopTesterPro`
- Git revision: `849d129f4e9720f70950d97dad559f168a6414aa`
- Source drift: present. The working tree already contains release work; notably
  `firebase/functions/index.js` and `firebase/admin-tools/admin.html` are modified.
- Evidence collection SHA-256: `f10c32d3f2e8017a7c576990c86196e28f83919fa58f8beef68e574ac5e26304`
- Analysis date: 2026-08-24

## Evidence inventory

| ID | Evidence | What it establishes |
| --- | --- | --- |
| E01 | `src/LaptopTesterPro.Core/Services/LicenseService.cs` | Portable `license.dat` is stored beside the executable, but Trial entitlement and clock state are still bound to a laptop machine ID and local Registry state. |
| E02 | `firebase/functions/machineBinding.js` and `firebase/functions/index.js` | Shop currently consumes `maxMachines` seats and issues a short-lived lease bound to a machine hash; Pro is not seat-bound. |
| E03 | `src/LaptopTesterPro.Core/Services/LicenseSignatureService.cs` and `firebase/functions/licenseLease.js` | The project already has ECDSA-signed static entitlements and seven-day Shop leases, providing a sound primitive for USB-bound leases. |
| E04 | `firebase/functions/index.js` Trial endpoints | Trial is limited by machine hash, email string, disposable-domain list and IP window. The email is not cryptographically verified before entitlement is granted. |
| E05 | `firebase/admin-tools/admin.html` | Admin creation signs `maxMachines=5` only for Shop and labels the plan `shop-5-machines`. |
| E06 | Microsoft storage APIs | Windows can map a volume to physical disk extents and query physical-disk bus/unique identifiers; USB is bus type 7. |
| E07 | Firebase App Check custom provider | Desktop/custom platforms may use a custom attestation provider; token TTL is configurable, but provider strength depends on the authenticity signal we can verify. |
| E08 | Firestore TTL policies | Ephemeral sessions, nonces and risk events can be expired automatically; deletion is asynchronous and must not be used as the entitlement revocation decision itself. |

## External primary sources

- Microsoft: https://learn.microsoft.com/en-us/windows/win32/api/winioctl/ni-winioctl-ioctl_volume_get_volume_disk_extents
- Microsoft: https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/ntddstor/ni-ntddstor-ioctl_storage_query_property
- Microsoft: https://learn.microsoft.com/en-us/windows-hardware/drivers/storage/msft-physicaldisk
- Firebase App Check custom provider: https://firebase.google.com/docs/app-check/custom-provider
- Firestore TTL: https://firebase.google.com/docs/firestore/ttl

## Evidence limitations

- No representative batch of physical USB devices was available, so identifier
  availability and stability have not been measured across vendors, formatting,
  hubs, USB-SATA bridges or Windows versions.
- A commodity USB drive normally has no non-exportable secure key. A hardware
  fingerprint plus a private key stored on the drive raises the cost of copying,
  but cannot make cloning cryptographically impossible.
- No production request-rate, offline-duration or license-transfer data was
  supplied. Lease and cooldown values are therefore design defaults to validate
  during staged rollout.
