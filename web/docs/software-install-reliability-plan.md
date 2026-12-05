# Software Install Reliability Plan

Status: draft  
Last updated: 2026-06-06

## Problem

Laptopia's software page generated install commands from static package maps. In
practice, several selected apps could not be installed because package IDs drift,
some apps are not present in WinGet/Homebrew, and some installers do not support
silent installation.

## Research Findings

- WinGet's own install documentation says users should identify packages with
  `winget search`, inspect with `winget show`, and disambiguate using `--id`,
  `--exact`, and `--source` when needed. It also documents that `--silent`
  suppresses UI but is not the default install path.
- WinGet source documentation lists the default sources as `msstore`, `winget`,
  and `winget-font`, and notes that source agreements can block commands until
  accepted.
- Microsoft Learn says WinGet is delivered as App Installer on modern Windows
  desktop versions, but it may not be immediately available before the first
  user registration step on fresh systems.
- Homebrew documentation says Homebrew installs to supported prefixes and does
  not require `sudo` after initial installation for normal package installs.
- Homebrew's Formulae API exposes current cask/formula JSON, so Homebrew tokens
  can be validated before running `brew install`.
- Homebrew casks can be deprecated. For example, `evkey` exists today but is
  already marked deprecated with a future disable date, so tokens must be treated
  as live metadata, not permanent truth.

## Source Notes

- Microsoft Learn: WinGet overview and App Installer availability:
  https://learn.microsoft.com/windows/package-manager/winget/
- Microsoft Learn: WinGet install command behavior and `--silent` option:
  https://learn.microsoft.com/windows/package-manager/winget/install
- Microsoft Learn: WinGet search and show commands:
  https://learn.microsoft.com/windows/package-manager/winget/search
  and https://learn.microsoft.com/windows/package-manager/winget/show
- Microsoft Learn: WinGet sources and source agreements:
  https://learn.microsoft.com/windows/package-manager/winget/source
- Homebrew installation documentation:
  https://docs.brew.sh/Installation.html
- Homebrew Formulae/Cask JSON API entry point:
  https://formulae.brew.sh/cask/
- Homebrew deprecation, disable, and removal policy:
  https://docs.brew.sh/Deprecating-Disabling-and-Removing

## Chosen Strategy

The most reliable product behavior is not to promise "one command installs
everything". Instead:

1. Use official homepage links as the universal fallback.
2. Generate package-manager scripts only for apps with a mapped package token.
3. In the generated script, validate each package against the package manager
   before attempting install.
4. Do not use silent mode by default; interactive/default installers are more
   compatible with package EULAs, UAC prompts, optional components, and vendor
   installers.
5. Continue the batch when one package fails, and print an explicit skipped or
   failed list at the end.
6. Keep Windows and macOS separate. Do not infer Windows/Linux installability
   from Homebrew Cask search data.

## Implementation Plan

### P0

- Rewrite WinGet generator to:
  - check `winget` exists;
  - run `winget source update --name winget`;
  - validate each ID using `winget show --id <id> --exact --source winget`;
  - install/upgrade with `--id`, `--exact`, and `--source winget`;
  - skip unknown IDs without aborting the whole script;
  - remove default `--silent`.
- Rewrite Homebrew generator to:
  - check `brew` exists;
  - run `brew update`;
  - validate casks/formulae with `brew info`;
  - skip missing/deprecated-unavailable tokens without aborting;
  - install or upgrade each package independently.
- Fix obvious incorrect package IDs only when verified from a primary source or
  a strong current package index signal.

### P1

- Move package maps into a separate data file with source notes and last checked
  dates.
- Add a small local regression test that asserts generated scripts contain
  validation, fallback, and no default `--silent`.
- Show package status labels in UI: verified package, package-manager candidate,
  homepage-only.

### P2

- Add server-side package lookup endpoints:
  - Homebrew: use Formulae API for live token validation.
  - WinGet: prefer official WinGet source/manifest data when a stable public
    lookup path is available; otherwise keep WinGet validation client-side.
- Add optional Ninite links for the small set of Windows apps Ninite officially
  supports, as a convenience path separate from WinGet.

## Non-Goals

- Laptopia will not host installer files.
- Laptopia will not provide cracks, keys, or repackaged installers.
- Laptopia will not claim package-manager availability unless it can validate or
  safely skip at runtime.
