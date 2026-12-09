#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$HOME/.local/bin:$HOME/.dotnet:$PATH"
if [ ! -d src/ChenxianJi.Client/.godot/imported ]; then
  godot --headless --path src/ChenxianJi.Client --import >/dev/null 2>&1 || true
fi
dotnet build src/ChenxianJi.Client/ChenxianJi.Client.csproj -v minimal
exec godot --path src/ChenxianJi.Client "$@"
