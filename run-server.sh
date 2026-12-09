#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$HOME/.local/bin:$HOME/.dotnet:$PATH"
exec dotnet run --project src/ChenxianJi.Server/ChenxianJi.Server.csproj "$@"
