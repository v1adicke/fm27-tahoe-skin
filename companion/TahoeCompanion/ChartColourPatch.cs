using HarmonyLib;
using SI.Bindable.Charts;
using UnityEngine;

namespace TahoeCompanion
{
    // match charts (momentum, xg story) draw each team in its kit colour. a white kit (brighton away, most
    // second colours) draws white bars and lines on the white card in light. near white becomes a mid grey
    internal static class ChartColourPatch
    {
        private static int _calls;

        public static void Apply(Harmony harmony)
        {
            var t = typeof(SITwoTeamMatchChart);
            var pre = new HarmonyMethod(typeof(ChartColourPatch), nameof(Prefix));
            Hooks.Patch(harmony, AccessTools.PropertySetter(t, "HomeTeamColour"), prefix: pre);
            Hooks.Patch(harmony, AccessTools.PropertySetter(t, "AwayTeamColour"), prefix: pre);
            // the setters are inlined in the native build; the overrides that receive the colour are not
            var on = new HarmonyMethod(typeof(ChartColourPatch), nameof(OnColour));
            var post = new HarmonyMethod(typeof(ChartColourPatch), nameof(Stored));
            Hooks.Patch(harmony, AccessTools.Method(typeof(FM.UI.FMMatchMomentumChart), "OnTeamColourChanged"), prefix: on, postfix: post);
            Hooks.Patch(harmony, AccessTools.Method(typeof(FM.UI.FMXGMatchStoryChart), "OnTeamColourChanged"), prefix: on, postfix: post);
        }

        private static void OnColour(ref Color colour) => Prefix(ref colour);

        private static readonly System.Reflection.PropertyInfo? Home =
            typeof(SITwoTeamMatchChart).GetProperty("HomeTeamColour", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        private static readonly System.Reflection.PropertyInfo? Away =
            typeof(SITwoTeamMatchChart).GetProperty("AwayTeamColour", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

        // the base stored the kit colour before the override got it; the drawing reads that stored copy
        private static void Stored(SITwoTeamMatchChart __instance, bool isHome, Color colour)
        {
            if (ThemeState.SkinId?.StartsWith("apple", System.StringComparison.Ordinal) != true || __instance == null) return;
            try
            {
                (isHome ? Home : Away)?.SetValue(__instance, colour);
                __instance.MarkDirtyRepaint();
            }
            catch (System.Exception ex)
            {
                if (_calls < 1000) Plugin.Logger.LogWarning($"chart colour store: {ex.GetType().Name}: {ex.Message}");
                _calls = 1000;
            }
        }

        // light: near white -> grey; dark: near black -> grey (the same problem on the dark card)
        private static void Prefix(ref Color value)
        {
            if (ThemeState.SkinId?.StartsWith("apple", System.StringComparison.Ordinal) != true) return;
            if (++_calls == 1) Plugin.Logger.LogInfo($"chart team colour hook fired: {value}");
            if (ThemeState.IsLight)
            {
                if (value.r > 0.88f && value.g > 0.88f && value.b > 0.88f)
                    value = new Color(0.682f, 0.682f, 0.698f, value.a);
            }
            else if (value.r < 0.14f && value.g < 0.14f && value.b < 0.14f)
                value = new Color(0.557f, 0.557f, 0.576f, value.a);
        }
    }
}
