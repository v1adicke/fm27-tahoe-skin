using FM.Game;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace TahoeCompanion
{
    // fonts that a skin loads from a file have no source Font object, so unity warns
    // "FontAsset is invalid" with a full stack trace for every text it lays out (~90 per screen).
    // text renders fine, the stack traces are just wasted time, so drop those two messages
    internal static class LogFilter
    {
        private static int _dropped;
        public static int Dropped => _dropped;

        public static void Apply(Harmony harmony)
        {
            var m = AccessTools.Method(typeof(FMInitialiser.UnityLogHandler), "LogFormat",
                new[] { typeof(LogType), typeof(Object), typeof(string), typeof(Il2CppReferenceArray<Il2CppSystem.Object>) });
            Hooks.Patch(harmony, m, prefix: new HarmonyMethod(typeof(LogFilter), nameof(Prefix)));
        }

        private static bool Prefix(LogType logType, string format, Il2CppReferenceArray<Il2CppSystem.Object> args)
        {
            if (logType != LogType.Warning) return true;
            var text = format;
            if (args != null && args.Length > 0 && args[0] != null && format == "{0}") text = args[0].ToString();
            if (text == null) return true;
            if (!text.EndsWith("FontAsset is invalid. Please assign a Source Font File.") && !text.StartsWith("Unable to load font face for")) return true;
            if (++_dropped == 1 || _dropped % 1000 == 0) Plugin.Logger.LogInfo($"dropped {_dropped} skin font warnings");
            return false;
        }
    }
}
