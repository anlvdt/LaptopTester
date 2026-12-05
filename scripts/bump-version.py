#!/usr/bin/env python3
"""Sync app version across csproj, UpdateService, landing, changelog, and version.json.

Also keeps marketing pages and CHANGELOG.md aligned so release.yml can deploy
a consistent site without a separate manual pass.
"""
from __future__ import annotations

import json
import re
import sys
from datetime import date
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent


def version_code(version: str) -> int:
    major, minor, patch = (int(x) for x in version.split("."))
    return major * 100 + minor * 10 + patch


def short_version(version: str) -> str:
    major, minor, _patch = version.split(".")
    return f"{major}.{minor}"


def slug_version(version: str) -> str:
    """3.5.3 -> v3-5-3 for HTML anchors."""
    return "v" + version.replace(".", "-")


def bump_semver_display(text: str, version: str, previous: str | None = None) -> str:
    """Point marketing download CTAs at the new version without rewriting history.

    Avoids global vX.Y.Z replacement (which used to turn every changelog heading
    into the latest release). Only full GitHub download/tag URLs and known CTA
    labels for the previous version are updated.
    """
    # Update only anchors explicitly marked as latest-download CTAs. Historical
    # changelog links intentionally have no data-download-* marker and must keep
    # pointing to their original release.
    def rewrite_latest_download(match: re.Match[str]) -> str:
        tag = match.group(0)
        architecture = "arm64" if "data-download-arm64" in tag else "x64"
        url = (
            f"https://github.com/anlvdt/LaptopTester/releases/download/v{version}/"
            f"LaptopTester-v{version}-win-{architecture}.zip"
        )
        return re.sub(r'href="[^"]*"', f'href="{url}"', tag, count=1)

    text = re.sub(
        r'<a\b(?=[^>]*\bdata-download-(?:link|arm64)\b)[^>]*>',
        rewrite_latest_download,
        text,
        flags=re.DOTALL,
    )
    text = re.sub(
        r"https://github\.com/anlvdt/LaptopTester/releases/tag/v[\d.]+",
        f"https://github.com/anlvdt/LaptopTester/releases/tag/v{version}",
        text,
    )
    text = re.sub(
        r'("softwareVersion"\s*:\s*")[^"]+("\s*,)',
        rf'\g<1>{version}\g<2>',
        text,
    )
    text = re.sub(
        r'("downloadUrl"\s*:\s*")[^"]+("\s*,)',
        rf'\g<1>https://github.com/anlvdt/LaptopTester/releases/download/v{version}/LaptopTester-v{version}-win-x64.zip\g<2>',
        text,
    )
    text = re.sub(
        r'(changelog\.html#)v\d+-\d+-\d+',
        rf'\g<1>{slug_version(version)}',
        text,
    )
    text = re.sub(
        r'(data-version-label="badge">)v[\d.]+',
        rf'\g<1>v{version}',
        text,
    )
    text = re.sub(
        r'(data-version-label="whatsNew">Có gì mới trong v)[\d.]+',
        rf'\g<1>{version}',
        text,
    )
    text = re.sub(
        r"('hero\.whatsNew': \{ vi: 'Có gì mới trong v)[\d.]+",
        rf'\g<1>{version}',
        text,
    )
    text = re.sub(
        r"('hero\.whatsNew': \{ vi: 'Có gì mới trong v[\d.]+\?', en: \"What's new in v)[\d.]+",
        rf'\g<1>{version}',
        text,
    )
    text = re.sub(
        r"('footer\.downloadBtn': \{ vi: 'Tải v[\d.]+', en: 'Download v)[\d.]+",
        rf'\g<1>{version}',
        text,
    )

    if previous and previous != version:
        targeted_replacements = [
            (
                f"'nav.download': {{ vi: 'Tải v{previous}', en: 'Get v{previous}' }}",
                f"'nav.download': {{ vi: 'Tải v{version}', en: 'Get v{version}' }}",
            ),
            (
                f"'hero.cta1': {{ vi: 'Tải Pro v{previous}', en: 'Download Pro v{previous}' }}",
                f"'hero.cta1': {{ vi: 'Tải Windows v{version}', en: 'Download Windows v{version}' }}",
            ),
            (
                f"'hero.cta1': {{ vi: 'Tải Windows v{previous}', en: 'Download Windows v{previous}' }}",
                f"'hero.cta1': {{ vi: 'Tải Windows v{version}', en: 'Download Windows v{version}' }}",
            ),
            (
                f"'footer.downloadBtn': {{ vi: 'Tải v{previous}', en: 'Download v{previous}' }}",
                f"'footer.downloadBtn': {{ vi: 'Tải v{version}', en: 'Download v{version}' }}",
            ),
            (
                f"'cta.download': {{ vi: 'Tải Pro v{previous}', en: 'Download Pro v{previous}' }}",
                f"'cta.download': {{ vi: 'Tải Windows v{version}', en: 'Download Windows v{version}' }}",
            ),
            (
                f"'cta.download': {{ vi: 'Tải Windows v{previous}', en: 'Download Windows v{previous}' }}",
                f"'cta.download': {{ vi: 'Tải Windows v{version}', en: 'Download Windows v{version}' }}",
            ),
            (f">Tải Pro v{previous}<", f">Tải Windows v{version}<"),
            (f">Tải Windows v{previous}<", f">Tải Windows v{version}<"),
            (f">Tải LaptopTester v{previous}<", f">Tải LaptopTester v{version}<"),
            (f">Tải v{previous}<", f">Tải v{version}<"),
        ]
        for old, new in targeted_replacements:
            text = text.replace(old, new)

        replacements = [
            (f"đồng bộ v{previous}", f"đồng bộ v{version}"),
            (f"aligned on v{previous}", f"aligned on v{version}"),
            (f"Mới trong v{previous.rsplit('.', 1)[0]}", f"Mới trong v{short_version(version)}"),
            (f"New in v{previous.rsplit('.', 1)[0]}", f"New in v{short_version(version)}"),
        ]
        for old, new in replacements:
            text = text.replace(old, new)
    return text


def prepend_changelog_md(version: str, lines: list[str], today: str) -> None:
    path = ROOT / "CHANGELOG.md"
    if not path.exists():
        body = f"# Changelog\n\n## v{version} ({today})\n\n"
        for line in lines:
            body += f"- {line}\n"
        path.write_text(body + "\n", encoding="utf-8")
        return

    text = path.read_text(encoding="utf-8")
    if f"## v{version}" in text:
        return  # already present

    entry = f"## v{version} ({today})\n\n"
    for line in lines:
        entry += f"- {line}\n"
    entry += "\n"

    if text.startswith("# Changelog"):
        # insert after title
        parts = text.split("\n", 1)
        rest = parts[1] if len(parts) > 1 else ""
        text = f"# Changelog\n\n{entry}{rest.lstrip()}"
    else:
        text = entry + text
    path.write_text(text, encoding="utf-8")


def read_previous_version() -> str | None:
    path = ROOT / "VERSION"
    if not path.exists():
        return None
    raw = path.read_text(encoding="utf-8").strip()
    return raw or None


def bump(version: str, changelog: list[str] | None = None) -> None:
    code = version_code(version)
    short = short_version(version)
    today = date.today().isoformat()
    lines = changelog or [f"Release v{version}"]
    previous = read_previous_version()
    download_url = (
        f"https://github.com/anlvdt/LaptopTester/releases/download/v{version}/"
        f"LaptopTester-v{version}-win-x64.zip"
    )
    arm64_download_url = (
        f"https://github.com/anlvdt/LaptopTester/releases/download/v{version}/"
        f"LaptopTester-v{version}-win-arm64.zip"
    )

    (ROOT / "VERSION").write_text(f"{version}\n", encoding="utf-8")

    csproj = ROOT / "src/LaptopTesterPro.UI/LaptopTesterPro.UI.csproj"
    csproj_text = csproj.read_text(encoding="utf-8")
    csproj_text = re.sub(
        r"<Version>[^<]+</Version>",
        f"<Version>{version}</Version>",
        csproj_text,
        count=1,
    )
    csproj_text = re.sub(
        r"<FileVersion>[^<]+</FileVersion>",
        f"<FileVersion>{version}.0</FileVersion>",
        csproj_text,
        count=1,
    )
    csproj_text = re.sub(
        r"<InformationalVersion>[^<]+</InformationalVersion>",
        f"<InformationalVersion>{version}</InformationalVersion>",
        csproj_text,
        count=1,
    )
    csproj.write_text(csproj_text, encoding="utf-8")

    update_service = ROOT / "src/LaptopTesterPro.UI/Services/UpdateService.cs"
    update_text = update_service.read_text(encoding="utf-8")
    update_text = re.sub(
        r'public static readonly string CurrentVersion = "[^"]+";',
        f'public static readonly string CurrentVersion = "{version}";',
        update_text,
        count=1,
    )
    update_text = re.sub(
        r"public static readonly int CurrentVersionCode = \d+;",
        f"public static readonly int CurrentVersionCode = {code};",
        update_text,
        count=1,
    )
    update_service.write_text(update_text, encoding="utf-8")

    version_json_path = ROOT / "firebase/public/version.json"
    version_data = {
        "version": version,
        "version_code": code,
        "official_site_url": "https://www.laptoptester.io.vn/",
        "release_url": f"https://github.com/anlvdt/LaptopTester/releases/tag/v{version}",
        "download_url": download_url,
        "arm64_download_url": arm64_download_url,
        "release_date": today,
        "changelog": lines,
        "min_version": "3.0.0",
        "force_update": False,
    }
    version_json_path.write_text(
        json.dumps(version_data, indent=2, ensure_ascii=False) + "\n",
        encoding="utf-8",
    )

    # Marketing HTML: landing + changelog
    html_paths = [
        ROOT / "firebase/public/index.html",
        ROOT / "firebase/public/changelog.html",
    ]
    for html_path in html_paths:
        if not html_path.exists():
            continue
        text = html_path.read_text(encoding="utf-8")
        text = bump_semver_display(text, version, previous)
        # Short form "v3.5" marketing line (not patch) when present
        text = re.sub(
            r"(data-i18n=\"feat\.new\">Mới\s+trong v)\d+\.\d+",
            rf"\g<1>{short}",
            text,
        )
        text = re.sub(
            r"('feat\.new': \{ vi: 'Mới trong v)\d+\.\d+",
            rf"\g<1>{short}",
            text,
        )
        text = re.sub(
            r"('feat\.new': \{ vi: 'Mới trong v\d+\.\d+', en: 'New in v)\d+\.\d+",
            rf"\g<1>{short}",
            text,
        )
        # hero badge styles like "v3.5.3 — ..."
        text = re.sub(
            r"(data-i18n=\"hero\.badge\">)v[\d.]+",
            rf"\g<1>v{version}",
            text,
        )
        text = re.sub(
            r"('hero\.badge': \{ vi: ')v[\d.]+",
            rf"\g<1>v{version}",
            text,
        )
        text = re.sub(
            r"('hero\.badge': \{ vi: 'v[\d.]+ — [^']*', en: ')v[\d.]+",
            rf"\g<1>v{version}",
            text,
        )
        html_path.write_text(text, encoding="utf-8")

    prepend_changelog_md(version, lines, today)

    print(f"Bumped to v{version} (code {code})" + (f" from v{previous}" if previous else ""))
    print("Updated: VERSION, csproj, UpdateService, version.json, landing, changelog.html, CHANGELOG.md")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        raise SystemExit("Usage: bump-version.py X.Y.Z [changelog line ...]")
    lines = sys.argv[2:] if len(sys.argv) > 2 else None
    bump(sys.argv[1], lines)
