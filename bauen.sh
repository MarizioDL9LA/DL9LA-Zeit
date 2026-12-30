#!/bin/bash
# Baut Programm und Installer. Braucht dotnet-sdk-8.0 und nsis, läuft unter Linux und in Git Bash unter Windows.
set -euo pipefail
cd "$(dirname "$0")"
aus=${1:-fertig}; mkdir -p "$aus"; aus=$(realpath "$aus")
command -v cygpath >/dev/null && aus=$(cygpath -m "$aus")     # Git Bash unter Windows
export DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet build DL9LA-Zeit.csproj -c Release -o "$aus/exe" -v q
makensis -V2 -DQUELLE="$aus/exe" -DAUS="$aus/DL9LA-Zeit-1.2-Setup.exe" setup.nsi
ls -la "$aus"
