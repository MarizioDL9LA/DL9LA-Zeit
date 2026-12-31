#!/bin/bash
# Baut Programm und Installer. Braucht dotnet-sdk-8.0 und nsis, läuft unter Linux und in Git Bash unter Windows.
set -euo pipefail
cd "$(dirname "$0")"
aus=${1:-fertig}; mkdir -p "$aus"; aus=$(realpath "$aus")
command -v cygpath >/dev/null && aus=$(cygpath -m "$aus")     # Git Bash unter Windows
export DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet build DL9LA-Zeit.csproj -c Release -o "$aus/exe" -v q
exe="$aus/exe" setup="$aus/DL9LA-Zeit-1.2-Setup.exe"
# makensis unter Windows findet Dateien nur mit umgekehrten Schrägstrichen
if command -v cygpath >/dev/null; then exe=$(cygpath -w "$exe"); setup=$(cygpath -w "$setup"); fi
makensis -V2 -DQUELLE="$exe" -DAUS="$setup" setup.nsi
ls -la "$aus"
