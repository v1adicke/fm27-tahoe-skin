#!/usr/bin/env bash
# rebuild tokens + one variant, install it and let the companion reload it
# FONTS=<set> tools/deploy.sh [variant]: another font set (skin/fonts-<set>.json) than Inter; tools/local.env
# can set FONTS for this machine
set -euo pipefail
cd "$(dirname "$0")/.."
[ -f tools/local.env ] && . tools/local.env
V="${1:-tahoe-dark}"
python3 tools/make_tokens.py >/dev/null
python3 tools/gen_tokens.py >/dev/null
.venv/bin/python tools/make_bold.py >/dev/null
.venv/bin/python tools/make_wallpaper.py >/dev/null
.venv/bin/python -I tools/make_icons.py >/dev/null
.venv/bin/python -I tools/make_goal_icons.py >/dev/null
python3 tools/build.py --variant "$V" --no-dryrun --fonts "${FONTS:-inter}" | tail -1
python3 tools/install.py --variant "$V" --apply >/dev/null
sleep 4
