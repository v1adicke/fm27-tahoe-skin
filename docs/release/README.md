# Tahoe for Football Manager 27

A dark and a light skin for Football Manager 27: **Tahoe Dark** and **Tahoe Light**. Monochrome
graphite chrome, capsule controls, hairline cards, soft pastel club colours and a clean sans-serif typeface
(Inter). Built and tested on FM27 **27.2.0** (Steam, Windows; December 2026).

Tahoe Dark works on its own. **Tahoe Light needs the companion plugin** (BepInEx): the game writes player and
club names in hard-coded white, and only the companion can recolour them on a light background. The companion
also adds what a skin file can't reach: colours the game sets from code, normal-case labels, a result card
after an instant result, stadium photos and more (list below).

## What's inside

```
skins/tahoe-dark/          the dark skin (default)
skins/tahoe-light/         the light skin
game/                      BepInEx 6 be.793 + the companion plugin (optional) + the club -> stadium table
LICENSE.txt, THIRD-PARTY-NOTICES.txt
```

## Install the skin

1. Close the game.
2. Copy `skins/tahoe-dark` and `skins/tahoe-light` into
   `Documents\Sports Interactive\Football Manager 27\skins` (create `skins` if it isn't there).
3. Start FM27: Preferences → Interface → Skin → **Tahoe Dark** or **Tahoe Light** → Confirm, then restart the
   game (some colours only refresh after a restart).

## Install the companion (needed for Tahoe Light, recommended for Dark)

1. Steam → right click Football Manager 27 → Manage → Browse local files (the folder with `fm.exe`).
2. Copy everything in `game/` into that folder, next to `fm.exe` (`BepInEx`, `dotnet`, `winhttp.dll`,
   `doorstop_config.ini`, `.doorstop_version`).
3. Start the game. The first start takes 1-3 minutes longer on the splash screen: BepInEx prepares its files
   once.

The companion selects Tahoe Dark at every start. To start on Tahoe Light, open
`BepInEx\config\tahoe.skin.companion.cfg` and set `SelectSkinOnStart = tahoe-light`; leave it empty to pick
the skin in Preferences yourself. It does nothing while another skin is selected.

Already using BepInEx 6 (be.793 or newer) for other mods? Copy only `BepInEx\plugins\TahoeCompanion` and
`BepInEx\config\tahoe.skin.companion.cfg`.

`winhttp.dll` is how BepInEx loads; some antivirus tools flag it. It is the unchanged file from the official
BepInEx build (link in THIRD-PARTY-NOTICES.txt).

### What the companion adds

- Club colours softened to pastels; colours the game paints from code (attribute numbers, charts, match
  panels) follow the theme.
- Key and preferable attributes of the player's role are highlighted in the club's colour (Arsenal red,
  Brighton blue); white and black clubs, and pages without a club header, get a neutral grey.
- Normal case instead of UPPERCASE labels.
- Plain page backgrounds: since 27.2 the game paints its background art (thin white lines) behind every
  player, club and report page in a way a skin file can't switch off; the companion keeps the plain fill.
- **Result card**: after an instant result, a result panel in the spirit of FM24's (score, key events,
  shots, possession, corners, xG, player ratings).
- Tiles no longer scroll by themselves.
- **Stadium photo card** on Club Profile and Club Info, when a stadium graphics pack is installed in
  `graphics` (see below).

Every option is in `BepInEx\config\tahoe.skin.companion.cfg`.

### Stadium photos

The card shows the club's stadium from a pack in your `graphics` folder:

- **Club-keyed packs** (stadium pictures mapped to clubs, like the converted Kojuro Stadium Pack) work as they
  are.
- **sortitoutsi Stadium Backgrounds** is keyed by stadium, and the game doesn't tell which stadium a club
  plays in, so the companion looks it up in a club → stadium table (`BepInEx\plugins\TahoeCompanion\team_map.txt`).
  That table comes from the **FM27 Comeback Skin** by FM Extra Time (credit below).

No pack: no card, the screen stays as the game made it.

## Uninstall

Delete `tahoe-dark` and `tahoe-light` from the skins folder and pick another skin. For the companion, delete
`BepInEx`, `dotnet`, `winhttp.dll`, `doorstop_config.ini` and `.doorstop_version` from the game folder (or just
rename `winhttp.dll` to switch all BepInEx mods off).

## Known limits

- Tahoe Light without the companion: player and club names are white on white (the game hard-codes that
  colour). The companion runs on Windows, and on Linux through Proton; elsewhere use Tahoe Dark.
- The skin restyles; it doesn't move tiles or panels around (that needs edits to the game's files).
- Switching between Dark and Light while the game runs leaves a few old colours until a restart.
- Coloured game icons (hearts, morale faces) stay as the game draws them.
- Without the companion, FM27 27.2 shows its background art (thin white lines) behind player, club and
  report pages.
- A game update can break the companion before a new version is out: rename `winhttp.dll` to play on, the
  skin itself keeps working.

## Licence and credits

- Tahoe: MIT licence (LICENSE.txt).
- Club → stadium table (`team_map.txt`): from the **FM27 Comeback Skin** by FM Extra Time,
  https://fmextratime.com/downloads/comeback-skin/ — thank you. It stays theirs; the MIT licence doesn't
  cover it.
- Inter by Rasmus Andersson and the Inter project authors (SIL Open Font License 1.1).
- BepInEx: https://github.com/BepInEx/BepInEx (LGPL 2.1).
- Not affiliated with or endorsed by Sports Interactive. Football Manager is a trademark of Sports
  Interactive.
