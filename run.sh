#!/bin/bash
# Crusty-Engine bauen und starten.
#
#   ./run.sh            -> Release
#   ./run.sh Debug      -> Debug-Build
#
# Wichtig: 'dotnet run' im Repo-Root schlaegt fehl, weil dort nur die Solution
# liegt - deshalb explizit --project auf den Loader.
set -euo pipefail

cd "$(dirname "$0")"

CONFIG="${1:-Release}"

exec dotnet run --project Crusty.Loader/Crusty.Loader.csproj -c "$CONFIG"
