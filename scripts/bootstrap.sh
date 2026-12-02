#!/usr/bin/env bash
# Zero-Python bootstrap: provision the pinned .NET SDK, restore packages, and run C# requirement/StrictDoc checks.
set -euo pipefail
cd "$(dirname "$0")/.."
browser=false
for option in "$@"; do
  case "$option" in
    --browser) browser=true ;;
    *) echo "Usage: bash scripts/bootstrap.sh [--browser]" >&2; exit 2 ;;
  esac
done
mkdir -p .tools
sdk_version=$(sed -n 's/.*"version"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' global.json | head -n 1)
if [[ -x "$PWD/.tools/dotnet/dotnet" ]]; then
  export DOTNET_ROOT="$PWD/.tools/dotnet"
  export PATH="$DOTNET_ROOT:$PATH"
fi
if ! command -v dotnet >/dev/null || ! dotnet --version >/dev/null 2>&1; then
  command -v curl >/dev/null || { echo "curl is required to download .NET." >&2; exit 1; }
  echo "Installing SDK $sdk_version into .tools/dotnet"
  curl --fail --silent --show-error --location https://dot.net/v1/dotnet-install.sh -o .tools/dotnet-install.sh
  bash .tools/dotnet-install.sh --version "$sdk_version" --install-dir "$PWD/.tools/dotnet"
  export DOTNET_ROOT="$PWD/.tools/dotnet"
  export PATH="$DOTNET_ROOT:$PATH"
fi
dotnet --info
dotnet tool restore
for project in src/*/*.csproj tests/*/*.csproj examples/*/*.csproj tools/*/*.csproj; do
  if [[ -f "$project" ]]; then dotnet restore "$project"; fi
done
dotnet run --project tools/BenchForge.Checks/BenchForge.Checks.csproj -c Release -- requirements
dotnet run --project tools/BenchForge.Checks/BenchForge.Checks.csproj -c Release -- strictdoc --output build/requirements/index.html
dotnet run --project tools/BenchForge.Checks/BenchForge.Checks.csproj -c Release -- scoreboard
if command -v g++ >/dev/null 2>&1; then
  mkdir -p .tools/fast-audit
  g++ -O3 -std=c++20 -pthread tools/BenchForge.FastAudit/fast_audit.cpp -o .tools/fast-audit/benchforge-fast-audit
fi
if [[ "$browser" == true ]]; then
  dotnet run --project tools/BenchForge.BrowserSetup -- install chromium
fi
echo "Zero-Python setup complete. Make automatically uses .tools/dotnet when present."
