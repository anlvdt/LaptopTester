# LaptopTester Release Security Policy

LaptopTester is currently distributed as an unsigned portable Windows app. Every public release must follow all controls below.

## Official distribution

- Publish binaries only on `https://laptoptester.io.vn` (served canonically as `https://www.laptoptester.io.vn`) and `https://github.com/anlvdt/LaptopTester/releases`.
- Keep the LaptopTester publisher name, official domains, repositories, and asset naming stable.
- Never instruct users to disable Microsoft Defender or another endpoint-security product.
- Explain the unsigned SmartScreen `Unknown publisher` warning and tell users to stop if the file name or source is different.

## Required evidence for every version

- Generate SHA-256 for every public ZIP and publish `SHA256SUMS.txt` with the release.
- Scan the exact release folders and ZIP files with the pinned official ClamAV portable scanner after updating official signatures.
- Publish the full `MALWARE_SCAN_REPORT.txt` with the release.
- Expose scan status, scanner version, scan time, report URL, and checksum URL through `firebase/public/version.json` and the landing page.
- Retain the scan evidence as a GitHub Actions artifact for 90 days.
- Reset the malware-review status for every new version. A result or exception
  from an older hash must never carry over to a newly built file.

## Fail-closed rules

The release must stop before uploading public binaries when any of these conditions occurs:

- Scanner download SHA-256 does not match the pinned official digest.
- Signature database update fails.
- Scanner reports malware or potentially infected files.
- Scanner exits with an error or does not produce evidence.
- Release ZIPs or checksums are missing.

`CLEAN` means the pinned scanner found zero detections with the signature database recorded in the report. It is not a guarantee that a file can never contain unknown malware, so source provenance, stable distribution and user-side endpoint protection remain required.

## False-positive handling

An antivirus alert must never be silently ignored or converted to `CLEAN`.

- `REVIEWED_FALSE_POSITIVE` is allowed only when the raw detection is published,
  an independent Microsoft Defender scan reports zero threats, and the same
  ClamAV signature is reproduced on a minimal clean control built from the
  corresponding official runtime/toolchain.
- The review is bound to the exact SHA-256 values of that version. A later build
  is blocked until it independently passes or is reviewed again.
- Do not add a global signature ignore. A hash-specific exception may be used
  only after the evidence above is recorded and reviewed.
- Submit the minimal clean control to the scanner vendor when practical, then
  rescan after updated signatures are available.
- `BLOCKED` means a detection or scanner error is unresolved. Do not describe a
  blocked build as safe and do not ask users to disable Microsoft Defender.
