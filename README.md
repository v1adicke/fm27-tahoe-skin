# Tahoe — a skin for Football Manager 27

![Tahoe Dark and Tahoe Light](docs/screenshots/00-dark-and-light.jpg)

**Tahoe Dark** and **Tahoe Light** restyle the whole FM27 interface: graphite
chrome, capsule controls, hairline cards, calm typography and soft pastel club colours instead of the
stock neon. A companion plugin (BepInEx) reaches what a skin file can't; Tahoe Light needs it, because the
game writes player and club names in hard-coded white.

**Download:** [Releases](../../releases) · built for FM27 27.2.0 (Steam, Windows)

## What you get

- Two complete skins, dark (default) and light, built from one token set.
- Inter as the typeface (SIL OFL), shipped with the skin.
- Companion plugin (needed for Tahoe Light, recommended for Dark):
  - club colours softened to pastels, colours the game sets from code follow the theme
  - the role's key and preferable attributes highlighted in the club's colour
  - normal case instead of UPPERCASE labels
  - plain page backgrounds (27.2 paints its background art behind every page in a way a skin can't hide)
  - a result card after an instant result, in the spirit of FM24's (score, key events, shots, possession,
    corners, xG, player ratings)
  - a stadium photo card on Club Profile and Club Info with a stadium graphics pack
  - tiles that don't scroll by themselves

## Screenshots

| | |
|---|---|
| ![Portal](docs/screenshots/01-portal-dark.jpg) | ![Squad](docs/screenshots/02-squad-light.jpg) |
| ![Player profile, dark](docs/screenshots/03-player-profile-dark.jpg) | ![Player profile, light](docs/screenshots/03-player-profile-light.jpg) |
| ![Tactics](docs/screenshots/04-tactics-light.jpg) | ![Training](docs/screenshots/05-training-dark.jpg) |
| ![Club profile with stadium photo](docs/screenshots/06-club-profile-light.jpg) | ![Team news](docs/screenshots/08-team-news-dark.jpg) |
| ![Match](docs/screenshots/10-match-dark.jpg) | ![Result card](docs/screenshots/11-result-card-light.jpg) |

## Install

Everything is in the release zip with its own [README](docs/release/README.md): copy the two skin folders to
`Documents\Sports Interactive\Football Manager 27\skins`, pick Tahoe Dark or Tahoe Light in Preferences, and
optionally copy the `game` folder (BepInEx + companion) next to `fm.exe`.

## Repository

```
skin/            the skin sources: tokens (skin/tokens/tahoe.tokens.json), one .uss module per area, images
tools/           token generator, build, icon and picture generators, release script
companion/       the BepInEx plugin (C#, net6.0) and its tests
fonts-inter/     the Inter files the release uses
docs/release/    the readme, notices and preset config that go into the release zip
```

Building needs things this repository can't contain because they come from the game: a decompiled copy of
FM27's stock style sheets (the build checks every selector and variable against them) and the BepInEx
interop assemblies that BepInEx generates on the first start of the game. The [releases](../../releases) have
ready builds. With those in place:

```
python3 tools/make_tokens.py && python3 tools/gen_tokens.py
python3 tools/build.py                         # -> dist/tahoe-dark, dist/tahoe-light (Inter)
dotnet build companion/TahoeCompanion -c Release -p:BepCore=<game>/BepInEx/core -p:Interop=<game>/BepInEx/interop
tools/make_release.sh 1.0                     # release zip (paths in tools/local.env)
```

Another typeface: add `skin/fonts-<name>.json` (copy `fonts-inter.json`, point each slot at a TTF file; FM27
loads TrueType only, `tools/otf2ttf.py` converts) and build with `--fonts <name>`.

## Known limits

- Tahoe Light without the companion shows player and club names white on white. The companion runs on
  Windows, and on Linux through Proton; elsewhere use Tahoe Dark.
- The skin restyles; it doesn't move tiles or panels around (that would need edits to the game's files).
- Switching between Dark and Light while the game runs leaves a few old colours until a restart.
- A game update can break the companion before a new version is out; the skin itself keeps working.

## Licence and credits

MIT for this repository (see [LICENSE](LICENSE)). Inter: SIL Open Font License 1.1. BepInEx (release zip
only): LGPL 2.1. The club → stadium table in the release zip comes from the
[FM27 Comeback Skin](https://fmextratime.com/downloads/comeback-skin/) by FM Extra Time — thank you; it stays
theirs.

Not affiliated with or endorsed by Sports Interactive. Football Manager is a trademark of Sports Interactive.
