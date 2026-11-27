using System;
using TahoeCompanion.Core;
using FM.Lattice;
using SI.Core;

namespace TahoeCompanion
{
    // which pastel profile applies right now: null when the active skin is not one of ours
    internal static class ThemeState
    {
        public static PastelProfile? Current { get; private set; }
        public static string? SkinName { get; private set; }
        public static string? SkinId { get; private set; }
        public static event Action? Changed;
        public static bool IsLight { get; private set; }

        // true only while Tahoe Light or Tahoe Dark is the applied skin: every feature checks this at call
        // time, so with any other skin the companion changes nothing
        public static bool IsApple => Current != null;

        private static LatticeSubsystem? _lattice;

        public static bool Ready => _lattice != null;

        // returns false while the game has not registered the subsystem yet
        public static bool Init()
        {
            try
            {
                if (!GameSubsystems.TryGet<LatticeSubsystem>(out var lattice) || lattice == null)
                    return false;
                _lattice = lattice;
                _lattice.SkinsChanged += (Action)Refresh;
                var skins = _lattice.Skins?.Skins;
                var count = skins?.TryCast<Il2CppSystem.Collections.Generic.IReadOnlyCollection<SkinCatalog.Skin>>()?.Count ?? 0;
                for (var i = 0; i < count; i++)
                    Plugin.Logger.LogInfo($"skin available: id={skins![i].Id} name={skins[i].DisplayName}");
                var want = Plugin.Settings.SelectSkinOnStart;
                // "stock": the game's own skin, for side by side checks against the default look
                if (string.Equals(want, "stock", StringComparison.OrdinalIgnoreCase))
                {
                    Plugin.Logger.LogInfo("selecting the stock skin");
                    _lattice.SelectSkin("");
                    _lattice.ApplySelectedSkin();
                }
                else if (want.Length > 0 && !string.Equals(_lattice.AppliedSkin?.Id, want, StringComparison.OrdinalIgnoreCase))
                {
                    Plugin.Logger.LogInfo("selecting skin " + want);
                    _lattice.SelectSkin(want);
                    _lattice.ApplySelectedSkin();
                }
                Refresh();
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning("ThemeState init failed: " + ex.Message);
                return true; // don't retry forever on a real error
            }
        }

        public static LatticeSubsystem? Lattice => _lattice;

        // what the game's own reload hotkey does (ReloadSkins is private)
        public static void ReloadSkin()
        {
            if (_lattice == null) return;
            _lattice.Reload();
            _lattice.Skins?.Rescan();
            _lattice.ApplySelectedSkin();
        }

        public static void Refresh()
        {
            try
            {
                var skin = _lattice?.AppliedSkin;
                SkinName = skin?.DisplayName;
                SkinId = skin?.Id;
                var s = Plugin.Settings;
                Current = null;
                IsLight = false;
                if (SkinName != null)
                {
                    foreach (var n in s.DarkSkinNames)
                        if (string.Equals(n, SkinName, StringComparison.OrdinalIgnoreCase))
                            Current = new PastelProfile(s.PastelChroma, s.DarkMinL, s.DarkMaxL);
                    foreach (var n in s.LightSkinNames)
                        if (string.Equals(n, SkinName, StringComparison.OrdinalIgnoreCase))
                        {
                            Current = new PastelProfile(s.PastelChroma, s.LightMinL, 1.0);
                            IsLight = true;
                        }
                }
                Plugin.Logger.LogInfo($"Skin: {SkinName ?? "(default)"} [{SkinId}] -> pastel {(Current == null ? "off" : Current.MinL >= 0.7 ? "light" : "dark")}");
                Changed?.Invoke();
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning("ThemeState refresh failed: " + ex.Message);
            }
        }
    }
}
