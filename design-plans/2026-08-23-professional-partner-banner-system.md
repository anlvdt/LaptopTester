# Professional Partner Banner System

**Date:** 2026-08-23  
**Status:** Implemented as Advertising v2  
**Scope:** WPF client, Firebase campaign delivery, admin workflow, consent, privacy, security, measurement, and QA

**Implementation note:** The shipped control uses a responsive 112–176 px envelope and distinct footer placement IDs on Dashboard, Workflow, Hardware Hub, and Device Hub. A campaign can enable any subset; the same viewed campaign is globally frequency-capped so it does not follow the user across hubs. Manifests are session-cached for 10 minutes and support native text plus an optional one-to-three-image PNG/JPEG carousel. Images are immutable per revision, byte/pixel bounded, exact-host checked, SHA-256 verified, and rendered without WebView. Only the image crossfades for 320 ms every 10–30 seconds; hover, inactive windows, and reduced-motion settings pause it. Clicks use the validated `openAdvertisingDestinationV2` redirect. Final commercial policy: Free/Trial are always ad-supported and retain a neutral local placeholder when no campaign can render; Pro/Shop may explicitly allow or decline advertising and never retain an empty placeholder. This final policy supersedes the earlier consent and motion recommendations retained in the historical audit below.

## Outcome

Evolve the existing `PartnerOfferService` and `PartnerOfferBanner` into a first-party, native WPF campaign platform. Do not add a second advertising subsystem, third-party mobile ad SDK, remote HTML, JavaScript, or WebView-based creative.

The recommended commercial policy is:

- Partner campaigns are always enabled for Free and Trial.
- Pro and Shop may opt in or choose “No thanks”; paid-tier decline performs no advertising request or event.
- Ads never appear inside diagnostics, tests, reports, checkout, licensing, updates, warnings, or anti-counterfeit verdicts.
- Free/Trial do not use the advertising consent state to suppress delivery.
- For Pro/Shop, Unknown/Declined performs no campaign request or event; Accepted enables delivery.
- Empty, invalid, expired, dismissed, frequency-capped, or failed inventory shows a neutral local placeholder for Free/Trial and collapses for Pro/Shop.

## Existing product contract

LaptopTesterPro already communicates a clear design language:

- “Job first, brand second.” The primary task is inspection and trustworthy diagnostic interpretation.
- Emerald/success color communicates verified or healthy state; advertising must not borrow that meaning.
- One primary action per surface, 44 px minimum interactive targets, localized VI/EN copy, and compact cards.
- Paid tiers are ad-free.
- The app handles potentially sensitive hardware, serial, report, license, and shop data; none of it should enter advertising decisions or events.

The existing owner is already well placed:

- Core: `src/LaptopTesterPro.Core/Services/PartnerOfferService.cs`
- UI: `src/LaptopTesterPro.UI/Views/PartnerOfferBanner.xaml(.cs)`
- Settings: `AppSettings.PartnerOffersConsent`, `PartnerOfferDismissedUntilUtc`, and `PartnerOfferLastImpressionUtc`
- Delivery: `firebase/functions/partnerOffers.js` and `firebase/functions/index.js`
- Current hosts: Dashboard, Workflow Selection, Hardware Hub, and Device Hub

GitNexus reports LOW blast-radius risk: `PartnerOfferService` has four direct dependents; `PartnerOfferBanner` and `SettingsViewModel.PartnerOffersEnabled` have no indexed upstream symbol callers beyond declarative UI usage. Re-run impact analysis immediately before implementation because the index was stale relative to the working tree during this audit.

## Three verified findings

### 1. Consent and opt-out contract is broken

**Contract evidence**

- `AppSettings.PartnerOffersConsent` defaults to `unknown` and its comment says the app should ask before requesting a campaign.
- VI/EN localization already promises reviewed offers, no use of email/serial/hardware/test results, and the ability to disable offers in Settings.
- `SettingsViewModel.PartnerOffersEnabled` already persists accepted/declined state.

**Runtime evidence**

- `PartnerOfferService.GetOfferAsync()` checks only license eligibility and does not require `Consent == Accepted`.
- `PartnerOfferBanner_Loaded()` immediately shows a placeholder and requests an offer for Free/Trial.
- `SettingsView.xaml` does not expose `PartnerOffersEnabled`.
- Regression tests currently enforce the absence of the consent UI and consent gate.

**Correction**

- Gate fetch, creative download, and event delivery on explicit Accepted consent.
- Expose the existing Settings toggle with a privacy link and clear no-targeting copy.
- For Unknown, show a separate one-time consent card on Dashboard only; do not style it as an ad and do not make a partner request.
- For Declined, collapse all placements and clear cached partner creative/events.

### 2. Delivery and measurement cannot distinguish inventory or enforce exposure

**Contract evidence**

- Four different screens instantiate the banner, but all requests and events use the single hard-coded placement `dashboard_banner`.
- Settings already has dismissal and last-impression fields, and the Firebase event schema accepts `dismiss`.

**Runtime evidence**

- The same campaign is selected deterministically by priority for every eligible host.
- Impression is recorded from the control’s load path, not from viewability.
- `PartnerOfferDismissedUntilUtc` and `PartnerOfferLastImpressionUtc` are not used to suppress delivery.
- The event endpoint aggregates unauthenticated public requests and is explicitly unsuitable for CPM/CPC billing.

**Correction**

- Make placement an explicit input, use typed IDs, and record the actual host.
- Count one impression only after at least 50% of the rendered banner is in the viewport continuously for 1 second.
- Enforce one impression per campaign/placement/session and a 24-hour local frequency cap.
- Implement 7-day per-campaign dismissal using the existing dictionary.
- Add event IDs, campaign revisions, server deduplication, rate limiting, and bot-resistant directional metrics. Do not use these counters for invoicing until independent reconciliation exists.

### 3. The current visual and link safety model is not production-grade

**Contract evidence**

- Ads must be clearly distinguishable from diagnostic content and must not reduce trust in results.
- The payload already includes `Disclosure`.

**Runtime evidence**

- A 104 px “ADVERTISEMENT — Advertise with us” placeholder remains visible even when no campaign exists.
- The disclosure field is fetched but never rendered.
- Any absolute HTTPS landing URL passes client and server validation; the click opens it directly with `Process.Start`.
- No campaign-specific domain approval, revision archive, category policy, image integrity check, or landing-domain confirmation exists.

**Correction**

- Render only real, approved campaigns; otherwise remain `Collapsed`.
- Always render “QUẢNG CÁO / ADVERTISEMENT”, advertiser name, disclosure, and destination domain.
- Route clicks through a first-party redirect or a signed allowlisted destination and show a confirmation when leaving LaptopTesterPro.
- Use reviewed native text and an optional hash-verified image. Never render remote HTML/JS.

## Research-backed platform decision

Use direct-sold, first-party native campaigns.

- Microsoft Store policy requires ads to be truthful and clearly distinguishable, the app’s primary purpose cannot be ad clicks, and privacy controls must describe relevant data sharing and opt-out. See [Microsoft Store Policies 10.5 and 10.10](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies).
- Google documents its Mobile Ads SDK as Android/iOS only; Google Publisher Tags are for web inventory. There is no official native WPF delivery path to adopt here. See [Google Ad Manager setup guidance](https://support.google.com/admanager/answer/6013048?hl=en).
- Microsoft recommends treating all WebView2 content as insecure, validating origin, disabling unnecessary scripting/host access, and avoiding elevated WebView hosts. LaptopTesterPro may run elevated for diagnostic work, making a WebView ad surface an unnecessary risk. See [WebView2 security guidance](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/security).
- Vietnam’s amended Advertising Law 75/2025/QH15 took effect on 2026-01-01, and the consolidated advertising framework gives recipients the right to refuse advertising. See [Law 75/2025/QH15](https://congbao.chinhphu.vn/van-ban/luat-so-75-2025-qh15-45566.htm) and the [consolidated advertising law](https://congbao.chinhphu.vn/tai-ve-van-ban-so-88-vbhn-vpqh-45976-58538).
- Vietnam’s Personal Data Protection Law 91/2025/QH15 also took effect on 2026-01-01 and requires valid, informed consent where personal data is processed. See [Law 91/2025/QH15](https://congbao.chinhphu.vn/detail/tai-ve?id=45578&slug=91-2025-qh15).

This is product-design guidance, not a substitute for Vietnamese legal review before commercial launch.

## Target architecture

```text
Admin console
  -> validation + review + approval + immutable revision archive
  -> Firestore campaign documents / approved asset storage
  -> getPartnerPlacementV2 (ETag, cache policy, emergency kill)
  -> PartnerOfferService (consent + tier + placement + safety + cache)
  -> PartnerOfferBanner (native WPF only)
  -> SafeExternalLinkService -> first-party redirect -> approved advertiser host

PartnerOfferBanner
  -> ViewabilityTracker -> PartnerEventBuffer
  -> recordPartnerOfferEventV2 (event ID dedupe + rate limit)
  -> directional aggregate metrics
```

### Core contracts

Add these concepts while preserving `IPartnerOfferService` as the owner:

```csharp
public enum PartnerPlacementId
{
    DashboardFooter,
    WorkflowFooter,
    HardwareHubFooter,
    DeviceHubFooter
}

public sealed record PartnerCampaign(
    string CampaignId,
    int Revision,
    string AdvertiserId,
    string AdvertiserName,
    string SponsorLabel,
    string Headline,
    string Body,
    string CtaLabel,
    Uri LandingUri,
    string Disclosure,
    PartnerCreativeImage? Image,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    IReadOnlySet<PartnerPlacementId> Placements,
    IReadOnlySet<string> Locales,
    IReadOnlySet<string> Tiers,
    int FrequencyHours,
    string LegalReviewId);

public sealed record PartnerPlacementRequest(
    PartnerPlacementId Placement,
    string Locale,
    string Tier,
    Version AppVersion);
```

Do not include email, license key, serial number, model name, hardware configuration, test result, report ID, IP-derived location, Windows advertising ID, or persistent machine/user identifier.

### Campaign document

Required fields:

- Identity: `campaignId`, `revision`, `advertiserId`, `advertiserName`
- Governance: `status`, `legalReviewId`, `reviewedBy`, `approvedAt`, `createdAt`, `updatedAt`
- Flight: `startsAt`, `endsAt`, `priority`, `weight`, `emergencyKill`
- Eligibility: `placements[]`, `tiers[]`, `locales[]`, `minAppVersion`, optional `maxAppVersion`
- Creative per locale: `sponsorLabel`, `headline`, `body`, `ctaLabel`, `disclosure`, optional `image`
- Image: HTTPS URL on first-party asset host, SHA-256, byte length, pixel dimensions, alt text
- Destination: HTTPS URL, normalized host, approved redirect ID
- Policy: category, `frequencyHours` (default 24), `dismissDays` (default 7)

Campaign state machine:

```text
Draft -> In review -> Approved -> Scheduled -> Active -> Paused/Expired
                   \-> Rejected
```

Changing creative, destination, disclosure, targeting, or dates creates a new immutable revision and requires review again. The active revision must be archived with a screenshot and normalized payload.

### API v2

`GET /getPartnerPlacementV2`

- Inputs: `placement`, `tier`, `locale`, `appVersion`
- Response: one approved campaign revision or `204 No Content`
- Headers: `ETag`, `Cache-Control: private, max-age=21600`
- Maximum JSON: 32 KB
- Client timeout: 2 seconds
- Fail closed: invalid schema, time, tier, placement, URL, host, creative hash, or campaign state returns no placement

`POST /recordPartnerOfferEventV2`

- Fields: `eventId`, `campaignId`, `revision`, `placement`, `eventType`, `occurredAt`, `appVersion`
- Events: `impression`, `click`, `dismiss`
- Server verifies active/recently active revision, placement, and event type
- Deduplicate by event ID, reject stale timestamps, rate limit, and cap per campaign/placement bucket
- Store no hardware or user identifier; document retention and aggregation in the privacy policy
- Metrics remain directional until advertiser-side conversion reconciliation is implemented

### Client policy and state

Decision order must be deterministic:

1. If tier is Free or Trial: campaign delivery is enabled regardless of consent state.
2. If tier is Pro or Shop and consent is Declined: collapse; no request.
3. If tier is Pro or Shop and consent is Unknown: Dashboard may show one neutral consent card; all ad placements collapse; no request.
4. If tier is Pro or Shop and consent is Accepted: enable campaign delivery.
5. If screen/viewport is excluded: collapse; no request.
6. If campaign is dismissed, frequency-capped, invalid, or expired: collapse.
7. Return a valid session-cached campaign when inside its flight and cache window.
8. Fetch asynchronously; never block app startup, navigation, or diagnostic execution.
9. Validate payload, then atomically reveal the banner and start viewability tracking.

Cache only after delivery is allowed by the tier policy: always for Free/Trial, and only after Accepted consent for Pro/Shop. Clear the in-memory campaign cache when Pro/Shop consent is revoked.

## Placement policy

| Surface | Decision | Rule |
|---|---|---|
| Dashboard footer | Allow | After all primary diagnostic paths; one consent prompt may live here |
| Workflow Selection footer | Allow in phase 2 | Only when idle; never between workflow choice and confirmation |
| Hardware Hub footer | Allow in phase 2 | After tools; collapse below 820 px or when vertical space is constrained |
| Device Hub footer | Allow in phase 2 | Same as Hardware Hub |
| Any running test or progress screen | Never | Protect focus, performance, and result trust |
| Display/full-screen/input/audio/camera tests | Never | No visual/audio interference |
| Report, export, result verdict | Never | Avoid confusing sponsored claims with evidence |
| Anti-fake/provenance verdict | Never | Ads must not resemble authenticity evidence |
| Checkout, license, upgrade, update dialogs | Never | Avoid competing commercial actions and transaction confusion |
| Warning, recovery, failure, VM compatibility | Never | No ad next to safety or remediation guidance |

Launch only `DashboardFooter` in phase 1. Enable other placements individually after real viewability, dismissal, and UX data meet the guardrails.

## Native banner specification

### Visual hierarchy

```text
+------------------------------------------------------------------+
| QUẢNG CÁO · Advertiser name                         [Ẩn 7 ngày]  |
| [64x64 optional reviewed image]  Headline                         |
|                                  Body copy                        |
|                                  Disclosure / no endorsement      |
|                                  destination.example   [CTA 44px] |
+------------------------------------------------------------------+
```

- Use native XAML and existing typography/card primitives.
- Introduce semantic tokens `SponsoredSurface`, `SponsoredBorder`, and `SponsoredLabel` for dark/light themes.
- Use neutral or informational tones. Do not use `Success`, diagnostic emerald, pass icons, severity colors, or verified badges.
- Real campaign only: minimum height 88 px, maximum 120 px; optional image 64×64 or 96×64, never full bleed.
- CTA minimum height 44 px. Dismiss target minimum 44×44 px.
- Show `QUẢNG CÁO`/`ADVERTISEMENT` before the headline, not only in automation metadata.
- Show advertiser name, disclosure, and normalized destination domain.
- Include localized “Ưu đãi đối tác, không phải kết quả hoặc khuyến nghị chẩn đoán” where appropriate.
- Carousel is limited to three reviewed still images with a 10–30 second interval and a 320 ms opacity-only crossfade. No text movement, video, audio, countdown, flashing, hover takeover, or remote animation payload.
- Honor high contrast, keyboard focus, screen readers, and reduced-motion settings.
- At width below 820 px, stack content and CTA only if there is enough vertical space; otherwise collapse. Never reserve an empty 104 px block.

### Consent card

The consent card is shown only to Pro/Shop and is not an ad. It uses normal Settings/information styling, states exactly what is and is not sent, provides “Cho phép” and “Không, cảm ơn,” and appears until the user decides. Both actions have equal visual legitimacy; neither is preselected. Free/Trial do not receive this opt-out control.

## Safe click flow

1. Validate `https`, normalized host, revision, and redirect ID again at click time.
2. Show a compact confirmation: advertiser, destination host, and “You are leaving LaptopTesterPro.”
3. Track `click` only after the user confirms.
4. Open a first-party URL such as `https://laptoptester.io.vn/go/{campaignId}/{revision}` through a new `SafeExternalLinkService` that reuses the app’s non-elevated URL-opening strategy.
5. The redirect service looks up the immutable approved destination; it must not accept an arbitrary destination query parameter.
6. If validation or opening fails, do not fall back to an unreviewed URL; copy/show only the approved destination.

## Commercial and creative policy

Initial allowlist:

- Laptop accessories with clear compatibility and warranty claims
- Repair services and shop supplies
- Data backup/storage products that do not require risky downloads from the ad
- Warranty/insurance-like services only after legal review and precise terms

Initial denylist:

- Loans, speculative investment, crypto, gambling, alcohol, tobacco, adult content
- Fake antivirus, “driver updater,” remote-access utilities, credential tools, or unverified executables
- Medical/supplement claims
- Counterfeit parts, misleading “genuine/OEM” claims, or claims that contradict LaptopTesterPro test evidence
- Countdown scarcity, deceptive pricing, unsupported superlatives, or guaranteed diagnostic outcomes

Every advertiser must attest to rights for logos/images, accuracy of claims, Vietnamese localization, required licenses for regulated categories, privacy compliance on the landing page, and stable landing content for the campaign flight.

## Admin workflow

Extend the existing Firebase admin tools instead of creating another back office:

- Role-based campaign CRUD
- Mandatory locale preview at desktop and compact widths
- Validation for length, dates, image size/hash, approved category, and destination host
- Reviewer checklist and immutable audit log
- Two-person approval for destination or creative changes
- Schedule, pause, emergency kill, and expiration controls
- Revision archive with payload and screenshot
- Dashboard for eligible sessions, fill, viewable impressions, clicks, CTR, dismiss rate, and consent state totals
- Warning that metrics are directional and not billing-grade

## Implementation sequence

### Phase 0 — Contract repair

Files expected:

- `src/LaptopTesterPro.Core/Services/PartnerOfferService.cs`
- `src/LaptopTesterPro.Core/Services/SettingsService.cs`
- `src/LaptopTesterPro.UI/ViewModels/SettingsViewModel.cs`
- `src/LaptopTesterPro.UI/Views/SettingsView.xaml`
- `src/LaptopTesterPro.Tests/UI/PartnerOfferBannerBindingTests.cs`
- `src/LaptopTesterPro.Tests/Services/PartnerOfferServiceTests.cs`

Work:

- Gate all partner network activity on Accepted consent.
- Expose the existing Settings toggle and privacy entry.
- Enforce Free/Trial as ad-supported and Pro/Shop as optional.
- Replace tests that enforce the broken no-consent behavior.
- Clear cache and pending events on revocation.

### Phase 1 — Dashboard native campaign

Files expected:

- `PartnerOfferService.cs` and new campaign policy/cache abstractions in Core
- `PartnerOfferBanner.xaml(.cs)` or an MVVM-backed replacement
- `DashboardView.xaml`
- localized string resources and theme tokens
- Firebase `partnerOffers.js`, `index.js`, and tests
- Firebase admin tool campaign editor

Work:

- Typed Dashboard placement and API v2.
- Native banner, disclosure, destination domain, dismissal, and safe-click confirmation.
- Viewability-based event tracking and local cap.
- Collapse on no inventory/failure.
- Keep all existing non-Dashboard placements disabled during phase 1.

### Phase 2 — Governance and measured expansion

- Revision approval workflow, audit log, asset integrity, emergency kill.
- Event dedupe/rate limiting and metric dashboard.
- Enable one additional hub placement at a time behind remote kill switches.
- Add advertiser onboarding and creative policy documentation.

## Acceptance tests

### Privacy and eligibility

- Free/Trial request eligible campaigns even when the legacy/local consent value is Unknown or Declined.
- Pro/Shop Unknown/Declined causes zero partner HTTP requests and zero events.
- Pro/Shop Accepted may request, render, cache, and track reviewed campaigns.
- Requests and events contain none of the prohibited hardware/personal fields.

### Delivery and safety

- Invalid protocol, host, revision, date, locale, tier, placement, length, image size, or SHA-256 collapses the placement.
- A destination cannot be changed without a new approved revision.
- Redirect endpoint cannot be used as an open redirect.
- Timeout, offline, malformed JSON, 404/204/500, and asset failure never block navigation or tests.
- Emergency kill prevents fresh delivery and invalidates cached delivery on revalidation.

### UX and accessibility

- No placeholder or layout reservation when no campaign is available.
- `QUẢNG CÁO`/`ADVERTISEMENT`, advertiser, disclosure, and domain are visible in VI and EN.
- Banner never uses success/verified visual semantics.
- Keyboard order, screen-reader names, high contrast, 44 px targets, and 640×360 through 4K layouts pass.
- No impression before 50% visibility for 1 second; no duplicate impression in one session.
- Dismiss suppresses that campaign for 7 days; global decline suppresses all campaigns.
- No banner appears in excluded surfaces or while tests are running.

### Backend and operations

- Campaign state transitions and reviewer permissions are tested.
- Event ID replay is deduplicated; abusive bursts are rate limited.
- Revision archive matches the served payload.
- Admin preview matches native layout constraints for both locales.
- Kill switch and rollback are rehearsed before production launch.

## Release gates

Do not launch commercial campaigns until all are true:

- Privacy policy and in-app disclosure are updated and legally reviewed.
- Consent, opt-out, cache purge, and no-targeting tests pass.
- Redirect allowlist/open-redirect security tests pass.
- Dashboard-only beta shows no diagnostic-task interruption or material layout regression.
- Crash/startup/navigation telemetry shows the ad path is non-blocking.
- Creative review, revision archive, emergency kill, and incident owner are operational.
- Microsoft Store listing/certification notes accurately describe partner advertising where applicable.

## Explicit non-goals

- No behavioral or hardware-based targeting
- No Windows Advertising ID
- No third-party real-time bidding or ad exchange in the first release
- No remote HTML/JavaScript/WebView creative
- No interstitial, overlay, notification ad, auto-play, or full-screen takeover
- No ad-derived “recommended hardware” inside diagnostic results
- No billing from the current impression/click counters
