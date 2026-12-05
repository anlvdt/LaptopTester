# Security Hardening Review: USB-Based Licensing

## Evidence Basis

I inspected the current desktop entitlement cache, Firebase verification and
Trial endpoints, ECDSA claim/lease verifier, machine-seat logic and admin license
creation flow. The current design is portable for Pro, but Trial and Shop still
use the tested laptop as an authorization identity. That conflicts with the
product model: the USB should carry the right to test an unlimited number of
laptops.

The evidence set and its limitations are recorded in [context.md](context.md).

## Constraints

- Free, Trial, Pro and Shop may test unlimited laptops.
- Trial and Pro each authorize one USB; Shop authorizes up to five USBs.
- Removing or changing laptops must never consume or release a license seat.
- Trial duration must be server-authoritative and must not reset after reinstall,
  formatting a PC, deleting local files or changing the clock.
- Commodity USB compatibility is required; secure hardware may remain optional.
- Existing ECDSA signing and current licenses need a controlled migration path.
- No measured latency, device-compatibility or offline-availability budget was supplied.

## Opportunity Portfolio

| Opportunity | Evidence | Options | Recommendation | Proposal |
| --- | --- | --- | --- | --- |
| Replace machine seats with server-authoritative USB entitlements | Machine-bound Trial/Shop, portable signed entitlement and lease primitives (E01–E08) | 1. Rename/bind locally; 2. USB slots + signed leases + session control; 3. Secure hardware token | Option 2 under current cost and compatibility constraints | [USB seat entitlements](proposals/usb-seat-entitlements.md) |

## Recommendation Summary

I recommend Option 2: a versioned USB entitlement protocol in which the server
owns USB-slot allocation, the client proves the connected USB identity, and an
ECDSA-signed lease binds tier, USB slot, USB fingerprint, lease generation and
expiry. Machine IDs become short-lived risk telemetry only and never consume a
seat. Trial activation additionally requires verified email and server time.

The recommended product matrix is:

| Tier | Authorized USBs | Laptops tested | Offline lease | Transfer policy |
| --- | ---: | --- | --- | --- |
| Free | 0 required | Unlimited | Unlimited Free mode | Not applicable |
| Trial | 1 | Unlimited | 24 hours | No transfer; 7 days total from first server activation |
| Pro | 1 | Unlimited | 30 days + current 3-day grace | Verified-owner release; 72-hour cooldown; max 2 changes/90 days |
| Shop | 5 | Unlimited | 7 days | Per-slot verified-owner release; 72-hour cooldown; max 5 changes/30 days |

If no authorized USB is connected, the application should degrade to Free
without destroying license state. If a USB lacks a stable hardware identifier,
the safe compatibility path is an explicitly labeled online-only lease rather
than silently trusting the cloneable volume serial number.

## Next Decisions

- Approve Option 2 and the proposed Trial/Pro/Shop lease durations.
- Decide whether Pro/Shop owner verification uses Firebase email-link sign-in or
  a one-time email code delivered by the existing protected email backend.
- Decide whether low-confidence USB devices are supported in online-only mode or
  rejected with a recommendation to use another USB.
- After approval, create the implementation plan and migrate protocol, backend,
  admin UI, desktop client, localization and tests as one versioned change.
