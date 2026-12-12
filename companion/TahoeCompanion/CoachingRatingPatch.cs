using HarmonyLib;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    // coaching ability words (coach assignments, staff profiles): a deeper sheet gives the text a literal
    // colour, white 65 % ("competent") or lime ("good"), invisible or neon on white. the text hooks don't
    // see these, so the colour goes on when the rating class is added. light only
    internal static class CoachingRatingPatch
    {
        private const string Prefix = "coaching-rating-";
        private static bool _logged;

        public static void Apply(Harmony harmony)
        {
            var post = new HarmonyMethod(typeof(CoachingRatingPatch), nameof(Added));
            Hooks.Patch(harmony, AccessTools.Method(typeof(VisualElement), nameof(VisualElement.AddToClassList), new[] { typeof(string) }), postfix: post);
            Hooks.Patch(harmony, AccessTools.Method(typeof(VisualElement), nameof(VisualElement.EnableInClassList), new[] { typeof(string), typeof(bool) }),
                postfix: new HarmonyMethod(typeof(CoachingRatingPatch), nameof(Enabled)));
        }

        private static void Enabled(VisualElement __instance, string className, bool enable)
        {
            if (enable) Added(__instance, className);
        }

        private static void Added(VisualElement __instance, string className)
        {
            if (!ThemeState.IsLight || className == null || !className.StartsWith(Prefix, System.StringComparison.Ordinal)) return;
            var rgb = className.Substring(Prefix.Length) switch
            {
                "unsuited" => 0xC93400u,
                "average" or "competent" or "reasonable" => 0x3A3A3Cu,
                "good" => 0x3DA958u,
                "very-good" => 0x22A04Bu,
                "outstanding" => 0x0E8F3Eu,
                "elite" => 0x007A33u,
                _ => 0u,
            };
            if (rgb == 0) return;
            if (!_logged) { _logged = true; Plugin.Logger.LogInfo("coaching rating colour via class: " + className); }
            __instance.style.color = new StyleColor(new UnityEngine.Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, 1f));
        }
    }
}
