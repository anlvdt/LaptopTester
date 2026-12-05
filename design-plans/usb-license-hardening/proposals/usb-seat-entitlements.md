# Security Hardening Proposal: Server-Authoritative USB Seat Entitlements

## Decision

We need to replace laptop-machine seats with USB seats while preserving unlimited
laptop testing, portable offline operation and a migration path for existing
Trial, Pro and Shop users.

## Executive Recommendation

The complete option set is:

- **Option 1 — Minimal USB rebinding:** replace `machineId/maxMachines` with a
  locally derived `usbId/maxUsbDevices` and reuse the current endpoint shape.
- **Option 2 — Server USB slots, signed leases and session control:** introduce a
  versioned entitlement protocol, layered USB identity, verified owner actions,
  server-authoritative time and bounded offline leases.
- **Option 3 — Secure hardware token:** require a USB device with a non-exportable
  cryptographic key and bind every lease to that key.

I recommend Option 2. It fits ordinary USB hardware and reuses the project's ECDSA
foundation while materially reducing clone, Trial-reset, seat-sharing and clock
rollback abuse. Option 3 becomes preferable if the business is willing to ship or
mandate branded secure tokens. Option 1 is acceptable only as a short migration
bridge, not as the final security boundary.

## Evidence

| Evidence | Finding or document | What it establishes |
| --- | --- | --- |
| `E01` | Portable desktop entitlement cache | `license.dat` travels with the executable, but Trial validity and local recovery still depend on the current laptop and Registry. |
| `E02` | Firebase machine-seat enforcement | Shop binds up to `maxMachines`; Pro bypasses seat binding. The tested laptop therefore owns Shop capacity. |
| `E03` | Existing ECDSA entitlement and Shop lease | The client already rejects unsigned claims and can verify a short-lived signed lease. |
| `E04` | Trial registration endpoints | Trial is server-recorded, but activation uses an unverified email string plus machine/IP limits. |
| `E05` | Admin license creation | Signed Shop claims and plan labels encode five machines rather than five USB devices. |
| `E06` | Microsoft storage identity APIs | Windows exposes volume-to-disk mapping, storage descriptors, bus type and the highest available physical-disk unique identifier. |
| `E07` | Firebase custom App Check provider | Desktop platforms can mint short-lived App Check tokens from a custom authenticity service, but the custom proof still needs a trustworthy signal. |
| `E08` | Firestore TTL | Session/nonces and risk events can be retained for bounded periods; TTL cleanup is asynchronous. |

I inspected the source paths behind E01–E05. E02 and E04 most strongly drive
the diagnosis: the backend is authoritative, but it authorizes the wrong physical
object and treats an email string as stronger evidence than it is.

## Current Design And Failure Mode

The current Shop path hashes CPU/baseboard/BIOS information, stores it under
`boundMachines`, limits the count to five and signs a seven-day lease containing
that machine hash. This prevents copying Shop state to a sixth laptop, but a shop
whose business is testing laptops naturally encounters unlimited laptops. The
control therefore limits legitimate use instead of the licensed operator tools.

Trial has the same identity mismatch. Local Registry state protects against a
fresh download on one laptop, while the server keys Trial by machine hash and
email. Moving the legitimate Trial USB to another laptop looks like abuse. In the
opposite direction, a determined user can present new client-controlled machine
identifiers and new email addresses. The current IP window slows this down but
does not prove ownership of either the USB or email.

Pro is portable because it has no seat binding, but `license.dat` is encrypted
with application-known material and can be copied. The signed entitlement cannot
be forged, which is good, but nothing in the signed Pro claim identifies the one
authorized USB.

## Desired Invariants

- A license seat is consumed only by enrolling a USB device, never by testing a laptop.
- Free, Trial, Pro and Shop can test unlimited laptops.
- Trial and Pro have at most one active USB; Shop has at most five active USBs.
- A lease grants premium access only while its enrolled USB is connected and its
  signed fingerprint, slot, tier, generation and expiry all match.
- Trial start/end time comes from the server and cannot be extended by reinstall,
  PC Registry deletion, local clock changes or moving the USB.
- Trial is one per verified email and one per USB identity for the lifetime of the product.
- Copying only the executable, `license.dat` or enrollment file to another USB
  does not create another valid seat.
- Releasing, replacing, disabling or revoking a USB increments a server-owned
  lease generation; old offline leases expire within the tier's bounded window.
- Machine identity is not authorization data. If retained for abuse detection, it
  is pseudonymous, TTL-limited and cannot block routine unlimited-laptop testing.
- Absence of the licensed USB downgrades to Free without deleting entitlement state.

## Constraints And Non-Goals

We retain ordinary commodity USB compatibility and the existing Firebase/ECDSA
stack. We do not promise clone-proof security for USB devices without secure
elements. We also do not count simultaneous tests per license as a purchased
quantity; concurrency is only a signal that one USB identity may have been cloned.

The executable may run from the registered USB or from local storage, but premium
access requires that a matching enrolled USB is physically connected. VM/CI
bypasses must exist only in signed development builds, not in production flags.

## Before Architecture

[Before architecture](../diagrams/usb-seat-entitlements-before.mmd)

The current trust boundary mixes the tested laptop's hardware identity with the
operator entitlement. Trial Registry data is also scattered across every laptop
the USB touches. We want the physical USB and server slot to become the stable
authorization boundary instead.

## Options

### Option 1: Minimal USB rebinding

This option preserves almost all current code. We would add a `UsbIdentityService`,
rename `maxMachines` to `maxUsbDevices`, store `boundUsbDevices`, and place the
USB fingerprint into the existing Shop lease. Trial would be keyed by USB hash
instead of machine hash; Pro would gain one USB binding.

The attractive part is delivery speed and a small protocol delta. The concern is
that it repeats the current identity mistake at a different layer if the client
uses only a volume serial or clonable file. It also leaves Trial email unverified,
lacks a consistent release policy for Pro and cannot detect concurrent copies of
one enrolled USB. This is a reasonable compatibility bridge while Option 2 is
built, provided newly created licenses are not permanently locked to this schema.

[Option 1 architecture](../diagrams/usb-seat-entitlements-local-usb-after.mmd)

| Change | Before | After | Security consequence | Cost |
| --- | --- | --- | --- | --- |
| Seat identity | Laptop machine hash | Client USB hash | Aligns capacity with product, but trusts client identity quality | Low–medium implementation work |
| Trial state | Machine + email string | USB + email string | Portable Trial, but email/USB cloning risk remains | Backend/client migration |
| Lease | Shop machine lease | USB lease | Stops naïve copy to a different reported USB | Lease schema update |
| Sessions | None | None | Concurrent clones remain undetected | No runtime cost |

Rollback is straightforward: keep dual-read fields and route existing licenses
back through the current machine protocol. That reversibility is this option's
strongest operational argument.

### Option 2: Server USB slots, signed leases and session control

This option introduces a versioned `usb_v2` entitlement boundary. On enrollment,
the client maps the selected volume to its physical disk with
`IOCTL_VOLUME_GET_VOLUME_DISK_EXTENTS`, checks that the underlying bus is USB, and
queries the best available device identifiers through storage descriptors and
`MSFT_PhysicalDisk`. It canonicalizes only stable fields: unique ID or device
serial where available, vendor/product identity and capacity as supporting
attributes. A filesystem volume serial is never sufficient by itself.

The client also creates an ECDSA enrollment key pair on the USB. The server stores
the public key and an HMAC/peppered form of the hardware fingerprint; the private
key proves possession of the enrolled files in a nonce challenge. We should be
honest that the private key is exportable on commodity USB media. Its role is
layering: copying only `license.dat` is insufficient, while the hardware
fingerprint makes copying the complete enrollment directory to a different USB
fail. A secure token can later replace this key without changing the lease model.

The server owns `maxUsbDevices`, slot state, `leaseGeneration`, owner verification,
release cooldown and session state. It signs a canonical lease containing license
ID, tier, slot ID, USB fingerprint hash, enrollment-key thumbprint, generation,
issued time, expiry and protocol version. The client grants premium access only
after signature, connected-USB identity and generation checks pass.

At startup, the app requests a session when online and heartbeats every 15 minutes.
Each USB slot has one current session nonce. A new machine may take over after the
previous session is explicitly closed or stale for ten minutes; that supports
normal physical movement without counting machines. Repeated overlapping sessions
from different machine pseudonyms become a risk event and can require owner
verification, but a single laptop change never consumes a seat.

Offline operation uses the signed lease: 24 hours for Trial, 30 days plus the
existing three-day grace for Pro, and seven days for Shop. A release or revocation
cannot invalidate an already offline client instantly, so those windows are the
explicit residual exposure. Trial remains exactly 7 days from first server
activation and requires verified email before the lease is issued.

[Option 2 architecture](../diagrams/usb-seat-entitlements-server-slots-after.mmd)

| Change | Before | After | Security consequence | Cost |
| --- | --- | --- | --- | --- |
| USB identity | None | Layered physical-disk identity + enrollment key | Resists simple file and volume-serial cloning; commodity hardware spoofing remains possible | Native Windows interop and compatibility QA |
| Authorization owner | Machine/local cache split | Server USB-slot state | One policy point for all tiers and transfers | New versioned API/schema |
| Trial | Machine/Registry + unverified email | Verified email + USB lifetime record + server time | Prevents PC reinstall/clock reset and casual disposable-email farming | Email verification dependency |
| Lease | Pro static cache; Shop machine lease | Tiered signed USB lease with generation | Bounded offline abuse and revocation lag | Lease migration and signing updates |
| Concurrent clone signal | None | One live session nonce per USB slot | Detects simultaneous copies without limiting laptop count | Heartbeats, TTL data, alerting |
| Machine data | Entitlement/seat input | TTL risk pseudonym only | Removes false denial on legitimate tested laptops | Telemetry schema/privacy review |

This option adds a network control plane but keeps the critical offline decision
local and signature-based. Firestore transactions serialize slot enrollment and
lease generation. TTL may clean session/nonces and risk events, but authorization
must always compare explicit expiry/generation because Firestore TTL deletion is
not immediate.

Rollback should disable creation of `usb_v2` licenses, keep the old endpoint for
unmigrated licenses and preserve a signed migration marker. Licenses already
migrated should not silently fall back to machine binding, because that would
reopen capacity beyond the purchased USB count; an admin-controlled rollback
would instead issue short compatibility leases.

### Option 3: Secure hardware token

This option keeps the server slot and lease model from Option 2 but replaces the
exportable USB enrollment key with a non-exportable key in a FIDO2, smart-card or
branded secure USB token. The server sends a nonce and accepts only a signature
from the registered token public key. Copying the app and all files no longer
copies the credential.

This is the strongest design and the only option here that can make credential
cloning cryptographically difficult on the client side. What gives me pause is
the product and support cost: customers need approved hardware, lost-device
recovery becomes a fulfillment process, VM pass-through and driver compatibility
must be tested, and Shop needs up to five tokens. It becomes the right choice for
a future Enterprise tier or branded Shop kit, not as the default for current users.

[Option 3 architecture](../diagrams/usb-seat-entitlements-secure-token-after.mmd)

| Change | Before | After | Security consequence | Cost |
| --- | --- | --- | --- | --- |
| Device credential | Cloneable local state | Non-exportable hardware key | Strong challenge-response and clone resistance | Hardware procurement and lifecycle |
| Compatibility | Any USB storage | Approved token/secure USB | Smaller supported device surface | User friction and support burden |
| Recovery | Admin reset/local reactivation | Verified replacement token issuance | Auditable recovery with stronger ownership | Fulfillment and inventory operations |
| Protocol | Machine/commodity USB lease | Token public-key lease | Stable cryptographic identity across laptops | Client token integration |

Rollback requires owner-authorized conversion from secure-token slots to Option 2
slots. It should never export or emulate the non-exportable key.

## Comparison

| Dimension | Option 1: Minimal | Option 2: Server USB slots | Option 3: Secure token |
| --- | --- | --- | --- |
| Security | Improves product alignment; clone and Trial-farming gaps remain | Strong layered deterrence, bounded offline risk, concurrent-clone signal | Strongest credential clone resistance |
| Performance | One identity scan at startup; otherwise neutral | Identity scan + online session request; 15-minute lightweight heartbeat | Challenge signing plus token I/O |
| Memory | Neutral; bounded identity values | Small cached lease/session state | Small token/session state |
| Reliability | Similar to current; weak identifier edge cases | Signed offline leases preserve operation during backend outages | Adds token availability/driver failure mode |
| Operability | Minimal new telemetry | Slot admin UI, session/risk metrics, email verification, migration dashboard | Adds hardware inventory, replacement and support processes |
| Migration | Lowest effort; easiest rollback | Medium/high coordinated protocol and data migration | Highest product and customer migration cost |

These directions are source-derived or hypothetical, not measured. Option 2 adds
one startup network round trip and periodic small heartbeats; we should benchmark
startup p95 and Firestore writes before selecting final intervals. No option
should enumerate or hash every connected laptop component on the premium fast path.

## Recommendation

I recommend Option 2 under the stated balance of security, ordinary-USB
compatibility and operational cost. It corrects the authorization object rather
than renaming fields, and it reuses the strongest primitive already present:
server-signed ECDSA claims. The recommendation depends on accepting bounded
offline exposure and supporting a clear online-only compatibility mode for USBs
without stable identifiers.

We should choose Option 3 instead if clone resistance is more important than
commodity USB compatibility and the business can supply secure tokens. We should
choose Option 1 only if release timing requires an interim schema and we commit to
its removal date.

## Evidence Coverage And Residual Risk

| Evidence | Option 1 | Option 2 | Option 3 | Tactical work still required |
| --- | --- | --- | --- | --- |
| E01 — Portable cache vs machine Trial | Mitigates | Addresses | Addresses | Remove Registry/machine entitlement checks after migration |
| E02 — Shop machine seats | Addresses field semantics | Addresses policy and protocol | Addresses | Version endpoint and migrate existing seats |
| E03 — Signed claims/leases | Reuses | Extends | Extends | Canonical schema/version and cross-language vectors |
| E04 — Unverified Trial identity | Unaffected | Addresses with verified email/server time | Addresses | Email verification, lifetime records and abuse tests |
| E05 — Admin maxMachines schema | Addresses label/field | Addresses full slot operations | Addresses | Admin UI, signing and audit migration |
| E06 — Windows storage identity | Partially uses | Uses layered identity | Supplemental only | Measure real USB identifier quality |
| E07 — App Check custom provider | Unaffected | Mitigates API abuse | Mitigates API abuse | Treat as defense-in-depth, not entitlement proof |
| E08 — Firestore TTL | Unaffected | Uses for ephemeral records | Uses for ephemeral records | Explicit expiry checks remain mandatory |

Residual risks remain even with Option 2: firmware-level identifier spoofing,
complete commodity-USB cloning, patched clients, stolen license keys, email-account
takeover and use of valid offline leases after revocation. Server signature checks,
owner verification, short Trial/Shop leases, generation counters and anomaly
review bound these risks but do not eliminate them.

## Migration And Rollout

The migration should be versioned and fail closed rather than repurposing the old
`verifyLicense` response in place:

- Add `licenseSchemaVersion=2`, `bindingMode=usb_v2`, `maxUsbDevices` and a
  `usbDevices` subcollection. Keep `maxMachines/boundMachines` read-only for legacy clients.
- Create `enrollUsbV2`, `verifyUsbLeaseV2`, `releaseUsbV2`, `startUsbTrialV2` and
  session endpoints. Old clients receive `CLIENT_UPDATE_REQUIRED` for `usb_v2` licenses.
- New licenses use v2 only: Trial/Pro `maxUsbDevices=1`, Shop `maxUsbDevices=5`.
- Existing Pro binds its first USB at migration. Existing Shop owners enroll up
  to five USBs; old machine seats do not convert to USB seats because there is no
  trustworthy mapping.
- An active legacy Trial may migrate its original server start/end date to one
  USB. Migration must never issue a fresh 7-day period, and the existing
  `trialUsers` lifetime record must remain authoritative.
- After the adoption window, increment entitlement generation, expire old Shop
  machine leases and remove machine-seat release UI. Retain audit records under
  the privacy retention policy.
- Roll out in monitor-only, optional enrollment, default-v2 and enforced-v2
  stages. Every stage needs a server switch that stops new enrollments without
  invalidating already signed leases.

## Validation Plan

- Collect at least 30 USB devices across vendors, flash drives, USB SSDs,
  USB-SATA bridges, hubs and Windows 10/11. Measure stable-ID availability before
  and after reboot, drive-letter change, format and movement across three PCs.
- Require identity confidence tests: high-confidence IDs remain stable; volume
  serial alone never grants offline paid access; low-confidence devices enter
  online-only mode with a clear explanation.
- Cross-language golden tests must prove identical canonical lease bytes and
  ECDSA verification in Node and .NET, including duplicate/unknown fields,
  generation rollback, expiry boundaries and wrong USB/key cases.
- Trial abuse tests: reinstall, delete Registry, delete/clone `license.dat`, format
  tested laptop, clock rollback, new laptop, same USB/new email, new USB/same
  verified email, concurrent clones and expired offline lease.
- Seat tests: Pro second USB rejected; Shop first five accepted and sixth rejected;
  unlimited laptop changes do not alter slot count; release cooldown and owner
  verification are transactional under concurrent requests.
- Reliability tests: Firebase unavailable, DNS timeout, email delay, expired App
  Check token, stale session, app crash during USB move and server signing-key outage.
- Performance gate: compare startup p50/p95 and WMI/IOCTL duration with current
  build; target no more than 500 ms median local identity overhead and one online
  entitlement round trip outside retry paths.
- Privacy/operations: confirm no raw disk serial, email, machine hardware ID or
  private enrollment key appears in logs; TTL and index exemptions are deployed
  for ephemeral collections.

## Implementation Work Packages

These packages define scope but are not yet an implementation plan:

- USB identity and confidence model, Windows interop and device-selection UX.
- Versioned entitlement/lease schemas and Node/.NET signature vectors.
- Firestore USB-slot transactions, session control, cooldowns and audit retention.
- Verified-email Trial activation and owner-authorized Pro/Shop replacement.
- Desktop entitlement state machine, Free fallback and offline lease handling.
- Admin panel license creation, USB-slot visibility, revoke/replace and migration tools.
- Dual-protocol migration, localization, telemetry privacy and release documentation.
- Unit, emulator, integration, physical-USB and VMware regression coverage.

## Open Questions

- Should low-confidence USB devices be allowed in online-only mode, or rejected?
- Is 30-day Pro offline use required, or can it be shortened to reduce clone exposure?
- Should Shop slot rotation limits be configurable per customer rather than fixed
  at five changes per 30 days?
- Will owner verification use Firebase Auth email links or one-time codes?
- Is a secure-token Enterprise/Shop Kit tier commercially desirable later?
