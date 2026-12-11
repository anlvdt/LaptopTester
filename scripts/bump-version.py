#!/usr/bin/env python3
"""Sync app version across VERSION, csproj, UpdateService, and CHANGELOG.md."""
from __future__ import annotations

import re
import sys
from datetime import date
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent


def version_code(version: str) -> int:
    major, minor, patch = (int(x) for x in version.split("."))
    return major * 1_000_000 + minor * 1_000 + patch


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
    today = date.today().isoformat()
    lines = changelog or [f"Release v{version}"]
    previous = read_previous_version()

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
        r"<AssemblyVersion>[^<]+</AssemblyVersion>",
        f"<AssemblyVersion>{version}.0</AssemblyVersion>",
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
        r"public static readonly int CurrentVersionCode = [\d_]+;",
        f"public static readonly int CurrentVersionCode = {code};",
        update_text,
        count=1,
    )
    update_service.write_text(update_text, encoding="utf-8")

    prepend_changelog_md(version, lines, today)

    print(f"Bumped to v{version} (code {code})" + (f" from v{previous}" if previous else ""))
    print("Updated: VERSION, csproj, UpdateService, CHANGELOG.md")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        raise SystemExit("Usage: bump-version.py X.Y.Z [changelog line ...]")
    bump(sys.argv[1], sys.argv[2:])
