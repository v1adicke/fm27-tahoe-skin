#!/usr/bin/env bash
# builds the plugin and runs the Core tests
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
DOTNET="${DOTNET:-$HERE/../../FM Exporter/.toolchain/dotnet/dotnet}"
"$DOTNET" test "$HERE/TahoeCompanion.Tests" --nologo -v q
"$DOTNET" build "$HERE/TahoeCompanion" -c Release --nologo -v q "$@"
ls -la "$HERE/TahoeCompanion/bin/Release/net6.0/TahoeCompanion.dll"
