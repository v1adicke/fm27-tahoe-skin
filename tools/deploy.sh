#!/usr/bin/env bash
# rebuild tokens + one variant, install it and let the companion reload it
# FONTS=inter tools/deploy.sh [variant]: the release fonts (Inter) instead of the Apple ones
set -euo pipefail
cd "$(dirname "$0")/.."
V="${1:-tahoe-dark}"
python3 tools/make_tokens.py >/dev/null
python3 tools/gen_tokens.py >/dev/null
.venv/bin/python tools/make_bold.py >/dev/null
.venv/bin/python tools/make_wallpaper.py >/dev/null
.venv/bin/python -I tools/make_icons.py >/dev/null
.venv/bin/python -I tools/make_goal_icons.py >/dev/null
python3 tools/build.py --variant "$V" --no-dryrun --fonts "${FONTS:-sf}" | tail -1
python3 tools/install.py --variant "$V" --apply >/dev/null
sleep 4
