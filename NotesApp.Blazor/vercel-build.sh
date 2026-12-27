#!/usr/bin/env bash
# Build do front na Vercel (chamado pelo vercel.json). A imagem de build não traz o .NET:
# o script oficial da Microsoft instala o SDK só para este build.
set -euo pipefail

export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$DOTNET_ROOT:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
# Sem ICU na imagem
export DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1

curl -fsSL --retry 3 https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh
bash /tmp/dotnet-install.sh --channel 10.0 --install-dir "$DOTNET_ROOT" --no-path

dotnet publish NotesApp.Blazor.csproj -c Release -o publish

# A Vercel comprime os arquivos ao entregar: as cópias .br e .gz do publish não são usadas
find publish/wwwroot -type f \( -name '*.br' -o -name '*.gz' \) -delete
