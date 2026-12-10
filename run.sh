#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
if command -v dotnet >/dev/null 2>&1; then SLOY_DOTNET="$(command -v dotnet)"; elif [ -x "../../work/dotnet/dotnet" ]; then SLOY_DOTNET="../../work/dotnet/dotnet"; else echo 'Нужен .NET SDK 10. Установите его с https://dotnet.microsoft.com/download/dotnet/10.0'; exit 1; fi
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
export DOTNET_CLI_HOME="${SLOY_CLI_HOME:-$PWD/.local/cli}"
if [ -d "../../work/nuget" ]; then SLOY_DEFAULT_PACKAGES="$PWD/../../work/nuget"; else SLOY_DEFAULT_PACKAGES="$PWD/.local/packages"; fi
export NUGET_PACKAGES="${SLOY_PACKAGES:-$SLOY_DEFAULT_PACKAGES}"
export ASPNETCORE_ENVIRONMENT=Development
exec "$SLOY_DOTNET" run --project Sloy.csproj --urls http://localhost:5180
