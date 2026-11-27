using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace TahoeCompanion
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BasePlugin
    {
        public const string Guid = "tahoe.skin.companion";
        public const string Name = "Tahoe Companion";
        public const string Version = "0.3.0";

        internal static ManualLogSource Logger { get; private set; } = null!;
        internal static Settings Settings { get; private set; } = null!;

        public override void Load()
        {
            Logger = Log;
            Settings = new Settings(Config);
            Logger.LogInfo($"{Name} {Version} loaded. Game {Application.version}, Unity {Application.unityVersion}.");
            if (Settings.EnableClubPastel)
                Hooks.Feature("club colours", () => ClubColourPatches.Apply(new Harmony(Guid)));
            if (Settings.SafeReload)
                Hooks.Feature("safe reload", () => ReloadPatch.Apply(new Harmony(Guid + ".reload")));
            // light only features check the applied skin on every call, so they are installed whatever skin
            // the game starts with (the player picks the skin in the game's preferences)
            Hooks.Feature("light links", () => LinkColourPatch.Apply(new Harmony(Guid + ".links")));
            // coaching words are coloured by the skin now (doubled class selectors); the class change hook
            // fired thousands of times a frame and kept the plugin runtime collecting garbage
            if (Settings.CoachingHook)
                Hooks.Feature("coaching words", () => CoachingRatingPatch.Apply(new Harmony(Guid + ".coaching")));
            Hooks.Feature("chart team colours", () => ChartColourPatch.Apply(new Harmony(Guid + ".charts")));
            Hooks.Feature("foreground map", () => LightForegroundPatch.Apply(new Harmony(Guid + ".fg")));
            Hooks.Feature("chart labels", () => ChartLabelPatch.Apply(new Harmony(Guid + ".chart")));
            Hooks.Feature("career stats list", () => CareerList.Apply(new Harmony(Guid + ".career")));
            Hooks.Feature("attribute bands", () => AttributeBands.Apply(new Harmony(Guid + ".attrbands")));
            Hooks.Feature("no tile ticker", () => TileAutoScroll.Apply(new Harmony(Guid + ".ticker")));
            Hooks.Feature("result card", () => ResultCard.Apply(new Harmony(Guid + ".result")));
            if (Settings.QuietFontWarnings)
                Hooks.Feature("log filter", () => LogFilter.Apply(new Harmony(Guid + ".log")));
            if (Settings.NoUppercase)
                Hooks.Feature("no uppercase", () => CasePatch.Apply(new Harmony(Guid + ".case")));
            Hooks.Summary();
            AddComponent<CompanionBehaviour>();
        }
    }
}
