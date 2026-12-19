#!/bin/bash
# Crusty-Engine bauen und starten.
#
#   ./run.sh            -> Release
#   ./run.sh Debug      -> Debug-Build
#
# Hinweise:
#  - 'dotnet run' im Repo-Root schlaegt fehl, weil dort nur die Solution liegt
#    -> deshalb explizit --project auf den Loader.
#  - Die Engine laedt ihre Dateien (Data/Shaders, Data/Texture, ...) relativ zum
#    Arbeitsverzeichnis -> deshalb wird im Output-Ordner gestartet.
set -euo pipefail

cd "$(dirname "$0")"

CONFIG="${1:-Release}"

dotnet build Crusty.Loader/Crusty.Loader.csproj -c "$CONFIG" -v quiet --nologo

OUT=$(ls -d Crusty.Loader/bin/"$CONFIG"/*/ 2>/dev/null | head -1)
if [ -z "$OUT" ]; then
	echo "Build-Output nicht gefunden (Crusty.Loader/bin/$CONFIG)" >&2
	exit 1
fi

cd "$OUT"
exec dotnet OpenWorld.Loader.dll
