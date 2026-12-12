#!/usr/bin/env bash
# public release of Tahoe: both skins with Inter, the companion with BepInEx, readme, licence
# usage: tools/make_release.sh [version]  -> release/Tahoe-<version>.zip and release/Tahoe-<version>-screenshots/
# screenshots: release/screens-raw/<NN>-<screen>-<dark|light>.png (shot in game with the Inter build); they go
# next to the zip for the download pages, not into it
# the club -> stadium table (team_map.txt) is the Comeback skin's (FM Extra Time), shipped with credit in the
# readme and notices; SKIP_TEAM_MAP=1 leaves it out
set -euo pipefail
cd "$(dirname "$0")/.."
ROOT="$PWD"
VERSION="${1:-1.0}"
NAME="Tahoe-$VERSION"
OUT="$ROOT/release/$NAME"
# machine paths come from the environment or tools/local.env (not in git):
#   BEPINEX_ZIP  BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793 zip from https://builds.bepinex.dev/projects/bepinex_be
#   DOTNET       dotnet (default: the one on PATH)
#   INTEROP      the game's BepInEx/interop to build the companion against (default: the csproj's)
#   TEAM_MAP     the Comeback skin's clubpics/team_map.txt
[ -f tools/local.env ] && . tools/local.env
BEPINEX_ZIP="${BEPINEX_ZIP:-}"
DOTNET="${DOTNET:-dotnet}"
INTEROP="${INTEROP:-}"
TEAM_MAP="${TEAM_MAP:-}"

[ -f "$BEPINEX_ZIP" ] || { echo "missing BepInEx zip (BEPINEX_ZIP=...)" >&2; exit 1; }
if [ -z "${SKIP_TEAM_MAP:-}" ] && [ ! -f "$TEAM_MAP" ]; then echo "missing team_map.txt (TEAM_MAP=... or SKIP_TEAM_MAP=1)" >&2; exit 1; fi

echo "== build skins (Inter) and companion"
python3 tools/make_tokens.py >/dev/null
python3 tools/gen_tokens.py >/dev/null
.venv/bin/python tools/make_bold.py >/dev/null
.venv/bin/python tools/make_wallpaper.py >/dev/null
.venv/bin/python -I tools/make_icons.py >/dev/null
.venv/bin/python -I tools/make_goal_icons.py >/dev/null
for v in tahoe-light tahoe-dark; do python3 tools/build.py --variant "$v" --no-dryrun --fonts inter --out "$OUT.build" | tail -1; done
if find "$OUT.build" -path "*/fonts/*" ! -name "Inter*" | grep -q .; then echo "a font outside the Inter set got in" >&2; exit 1; fi
"$DOTNET" build companion/TahoeCompanion -c Release --nologo -v q ${INTEROP:+"-p:Interop=$INTEROP"} 2>&1 | grep -E "Error\(s\)"
"$DOTNET" build-server shutdown >/dev/null 2>&1 || true

echo "== stage $OUT"
rm -rf "$OUT" "$OUT.zip"
mkdir -p "$OUT/skins" "$OUT/game"
mv "$OUT.build/tahoe-light" "$OUT.build/tahoe-dark" "$OUT/skins/"
rm -rf "$OUT.build"

unzip -q "$BEPINEX_ZIP" -d "$OUT/game"
rm -f "$OUT/game/changelog.txt"
P="$OUT/game/BepInEx/plugins/TahoeCompanion"
mkdir -p "$P" "$OUT/game/BepInEx/config"
cp companion/TahoeCompanion/bin/Release/net6.0/TahoeCompanion.dll "$P/"
if [ -z "${SKIP_TEAM_MAP:-}" ]; then cp "$TEAM_MAP" "$P/team_map.txt"; fi
sed 's/\r*$/\r/' docs/release/tahoe.skin.companion.cfg > "$OUT/game/BepInEx/config/tahoe.skin.companion.cfg"

cp docs/release/README.md "$OUT/README.md"
sed 's/$/\r/' docs/release/README.md > "$OUT/README.txt"
sed 's/$/\r/' docs/release/THIRD-PARTY-NOTICES.txt > "$OUT/THIRD-PARTY-NOTICES.txt"
sed 's/$/\r/' LICENSE > "$OUT/LICENSE.txt"

SHOTS="$ROOT/release/$NAME-screenshots"
rm -rf "$SHOTS"
if ls release/screens-raw/*.png >/dev/null 2>&1; then
    mkdir -p "$SHOTS"
    cp release/screens-raw/*.png "$SHOTS/"
fi

python3 - "$ROOT/release" "$NAME" <<'PY'
import os, sys, zipfile
base, name = sys.argv[1], sys.argv[2]
with zipfile.ZipFile(os.path.join(base, name + ".zip"), "w", zipfile.ZIP_DEFLATED) as z:
    for d, _, files in os.walk(os.path.join(base, name)):
        for f in sorted(files):
            full = os.path.join(d, f)
            z.write(full, os.path.relpath(full, base))
PY
echo "== $(du -h "$OUT.zip" | cut -f1)  $OUT.zip"
