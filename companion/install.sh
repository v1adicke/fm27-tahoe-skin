#!/usr/bin/env bash
# copies the built dll into the game's BepInEx/plugins folder
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
DRY=0; GAME=""
while [ $# -gt 0 ]; do case "$1" in --dry-run) DRY=1;; --game) GAME="$2"; shift;; esac; shift; done
if [ -z "$GAME" ]; then
  for r in "$HOME/.var/app/com.valvesoftware.Steam/.local/share/Steam" "$HOME/.local/share/Steam" "$HOME/.steam/steam"; do
    vdf="$r/steamapps/libraryfolders.vdf"; [ -f "$vdf" ] || continue
    while IFS= read -r lib; do d="$lib/steamapps/common/Football Manager 27"; [ -f "$d/fm.exe" ] && GAME="$d" && break 2; done < <(grep -oP '"path"\s+"\K[^"]+' "$vdf")
  done
fi
[ -f "$GAME/fm.exe" ] || { echo "game not found, pass --game <dir with fm.exe>" >&2; exit 1; }
SRC="$HERE/TahoeCompanion/bin/Release/net6.0/TahoeCompanion.dll"
DST="$GAME/BepInEx/plugins/TahoeCompanion"
echo "$SRC -> $DST/"
[ "$DRY" = 1 ] && exit 0
mkdir -p "$DST" && cp "$SRC" "$DST/TahoeCompanion.dll.new" && mv -f "$DST/TahoeCompanion.dll.new" "$DST/TahoeCompanion.dll"
