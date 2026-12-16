using BepInEx.Configuration;
using TahoeCompanion.Core;

namespace TahoeCompanion
{
    internal sealed class Settings
    {
        private readonly ConfigEntry<string> _inspectKey, _dumpKey, _selectorKey, _darkNames, _lightNames, _pastelScope, _selectOnStart;
        private readonly ConfigEntry<string> _skipHooks;
        private readonly ConfigEntry<bool> _coachingHook;
        private readonly ConfigEntry<bool> _inspector, _autoReload, _watchAny, _pastel, _perfLog, _safeReload, _quietFonts, _noUpper, _restartNotice, _rebind, _stadium, _resultCard, _clubAttr;
        private readonly ConfigEntry<int> _debounceMs;
        private readonly ConfigEntry<float> _chroma, _lightMinL, _darkMinL, _darkMaxL, _idLightL, _idLightC, _idDarkL, _idDarkC, _idK, _idNeutral;
        private readonly ConfigEntry<bool> _identity, _attrBands;
        private readonly ConfigEntry<string> _attrReps;

        public Settings(ConfigFile c)
        {
            _inspectKey = c.Bind("Keys", "Inspect", "F9", "Log the element under the mouse with its resolved style.");
            _dumpKey = c.Bind("Keys", "DumpPanel", "Shift+F9", "Write the whole visual tree of the panel under the mouse to a file.");
            _selectorKey = c.Bind("Keys", "Selector", "Ctrl+F9", "Write a USS selector for the element under the mouse.");
            _inspector = c.Bind("Inspector", "Enabled", true, "");
            _autoReload = c.Bind("AutoReload", "Enabled", true, "Reload the skin when a .uss file in its folder changes.");
            _quietFonts = c.Bind("Debug", "QuietFontWarnings", true, "Drop unity's per-text warning about skin fonts loaded from files.");
            _safeReload = c.Bind("AutoReload", "KeepOldFonts", true, "Don't destroy skin fonts on reload (the game crashes otherwise).");
            _debounceMs = c.Bind("AutoReload", "DebounceMs", 300, "");
            _watchAny = c.Bind("AutoReload", "WatchAnySkin", false, "Also reload skins that are not Tahoe Dark/Light.");
            _pastel = c.Bind("ClubColours", "Pastel", true, "Soften club colours while a Tahoe skin is active.");
            _pastelScope = c.Bind("ClubColours", "Scope", "ClubOnly", "ClubOnly or All.");
            _chroma = c.Bind("ClubColours", "Chroma", 0.55f, "Chroma multiplier.");
            _lightMinL = c.Bind("ClubColours", "LightMinL", 0.78f, "Minimum lightness in the light theme.");
            _darkMinL = c.Bind("ClubColours", "DarkMinL", 0.38f, "");
            _darkMaxL = c.Bind("ClubColours", "DarkMaxL", 0.50f, "");
            _identity = c.Bind("IdentitySurfaces", "Enabled", true, "Big club / competition / nation backgrounds (entity headers, news media) as a flat surface from the entity colours. Off = the game's gradients as before (restart).");
            _attrBands = c.Bind("AttributeBands", "Enabled", true, "Attribute colours by band: 1-5 low, 6-10 normal, 11-15 good, 16-20 high. Off by itself with the Custom colour scheme in Preferences (restart).");
            _attrReps = c.Bind("AttributeBands", "Representatives", "1,8,12,16", "Stock values whose colour each band takes (low, normal, good, high), for the game's default thresholds (grey 1-6, white 7-9, yellow 10-14, green 15-20; 16 has no top-value styling).");
            _idLightL = c.Bind("IdentitySurfaces", "LightL", 0.955f, "OKLCH lightness of the surface, light theme (same for every entity).");
            _idLightC = c.Bind("IdentitySurfaces", "LightMaxChroma", 0.025f, "");
            _idDarkL = c.Bind("IdentitySurfaces", "DarkL", 0.29f, "");
            _idDarkC = c.Bind("IdentitySurfaces", "DarkMaxChroma", 0.035f, "");
            _idK = c.Bind("IdentitySurfaces", "ChromaFactor", 0.35f, "Share of the entity's chroma kept, before the cap.");
            _idNeutral = c.Bind("IdentitySurfaces", "NeutralChroma", 0.03f, "Below this a colour counts as white/grey/black and gives no hue.");
            _darkNames = c.Bind("Themes", "DarkSkinNames", "Tahoe Dark", "Comma separated skin names treated as dark.");
            _lightNames = c.Bind("Themes", "LightSkinNames", "Tahoe Light", "");
            _selectOnStart = c.Bind("Themes", "SelectSkinOnStart", "", "Skin id (folder name) to select when the game starts; empty = leave as is.");
            _noUpper = c.Bind("Look", "NoUppercase", true, "Show uppercase labels (nav tabs, tile titles) in their normal case.");
            _rebind = c.Bind("Debug", "RebindOnSwitch", false, "After a skin switch without restart, bind the game's style setters again so colours set from code follow the new skin (experimental).");
            _stadium = c.Bind("Look", "StadiumPhotos", true, "Club info: show the stadium photo from a stadium pack in the graphics folder (sortitoutsi Stadium Backgrounds and packs with the same config.xml maps) as a card with the stadium details over it.");
            _clubAttr = c.Bind("Look", "ClubAttributeHighlights", true, "Player and staff pages: the key and preferable attribute rows take the club colour of the page header (white, grey and black clubs get a neutral grey). Off = neutral grey everywhere.");
            _resultCard = c.Bind("Look", "ResultCard", true, "After an instant result, open the game's match dialog (score, key events, player ratings) for the match, as other skins show a result panel.");
            _restartNotice = c.Bind("Themes", "RestartNotice", true, "After switching to or from a Tahoe skin without restarting, show a short notice asking for a restart.");
            _perfLog = c.Bind("Debug", "PerfLog", false, "Log timing of hooks and the inspector.");
            _coachingHook = c.Bind("Debug", "CoachingClassHook", false, "Old way to colour coaching words: a hook on every class change (heavy, off).");
            _skipHooks = c.Bind("Debug", "SkipHooks", "", "Comma separated Type.Method names (or parts of them) not to hook, to find a hook that breaks the game.");
        }

        private static Hotkey Key(string text, string fallback)
        {
            if (Hotkey.TryParse(text, out var k)) return k;
            Hotkey.TryParse(fallback, out k);
            return k;
        }

        public Hotkey InspectKey => Key(_inspectKey.Value, "F9");
        public Hotkey DumpKey => Key(_dumpKey.Value, "Shift+F9");
        public Hotkey SelectorKey => Key(_selectorKey.Value, "Ctrl+F9");
        public bool EnableInspector => _inspector.Value;
        public bool EnableAutoReload => _autoReload.Value;
        public bool SafeReload => _safeReload.Value;
        public bool QuietFontWarnings => _quietFonts.Value;
        public int ReloadDebounceMs => System.Math.Max(50, _debounceMs.Value);
        public bool WatchAnySkin => _watchAny.Value;
        public bool EnableClubPastel => _pastel.Value;
        public bool PastelAll => _pastelScope.Value.Trim().Equals("All", System.StringComparison.OrdinalIgnoreCase);
        public double PastelChroma => _chroma.Value;
        public double LightMinL => _lightMinL.Value;
        public double DarkMinL => _darkMinL.Value;
        public double DarkMaxL => _darkMaxL.Value;
        public bool IdentitySurfaces => _identity.Value;
        public bool AttributeBands => _attrBands.Value;
        public string AttributeBandRepresentatives => _attrReps.Value;
        public TahoeCompanion.Core.IdentityProfile IdentityProfile(bool light) => new(
            light ? _idLightL.Value : _idDarkL.Value, light ? _idLightC.Value : _idDarkC.Value, _idK.Value, _idNeutral.Value, 0.25);
        public string[] DarkSkinNames => Split(_darkNames.Value);
        public string[] LightSkinNames => Split(_lightNames.Value);
        public bool NoUppercase => _noUpper.Value;
        public bool RestartNotice => _restartNotice.Value;
        public bool RebindOnSwitch => _rebind.Value;
        public bool PerfLog => _perfLog.Value;
        public bool CoachingHook => _coachingHook.Value;
        public string[] SkipHooks => _skipHooks.Value.Trim().Length == 0 ? System.Array.Empty<string>() : Split(_skipHooks.Value);
        public bool StadiumPhotos => _stadium.Value;
        public bool ResultCard => _resultCard.Value;
        public bool ClubAttributeHighlights => _clubAttr.Value;
        public string SelectSkinOnStart => _selectOnStart.Value.Trim();

        private static string[] Split(string s)
        {
            var parts = s.Split(',');
            for (var i = 0; i < parts.Length; i++) parts[i] = parts[i].Trim();
            return parts;
        }
    }
}
