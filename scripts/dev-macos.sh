#!/usr/bin/env bash
# Local dev on macOS — builds Core/UI (no WPF runtime tests). Full test suite needs Windows.
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$REPO_ROOT"

export DOTNET_EnableWindowsTargeting=1

echo "→ Restore solution"
dotnet restore src/LaptopTesterPro.sln

echo "→ Build Core + UI (Release)"
dotnet build src/LaptopTesterPro.Core/LaptopTesterPro.Core.csproj -c Release --no-restore
dotnet build src/LaptopTesterPro.UI/LaptopTesterPro.UI.csproj -c Release --no-restore

echo "→ GitNexus analyze (optional embeddings from .gitnexusrc)"
if command -v gitnexus >/dev/null 2>&1; then
  gitnexus analyze || npx gitnexus analyze
else
  npx gitnexus analyze
fi

echo ""
echo "✓ macOS build OK. Publish Windows artifacts locally with dotnet publish."
