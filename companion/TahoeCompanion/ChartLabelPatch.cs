using HarmonyLib;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    // league history: twenty season labels ("06/07") on ~24px steps overlap, and the chart sizes them
    // itself (an inline font size didn't stick on all of them). shorten them to the year the season ends,
    // "'07", like the year labels in apple's charts. the string check comes first, so the hook costs
    // nothing for every other text
    internal static class ChartLabelPatch
    {
        public static void Apply(Harmony harmony)
        {
            var m = AccessTools.PropertySetter(typeof(TextElement), nameof(TextElement.text));
            Hooks.Patch(harmony, m, prefix: new HarmonyMethod(typeof(ChartLabelPatch), nameof(Prefix)));
        }

        private static void Prefix(TextElement __instance, ref string value)
        {
            if (Perf.On) Perf.TextSets++;
            if (value == null) return;
            if (value.Length > 5 && ThemeState.IsLight) TacticsHeading(__instance);
            if (value.Length < 24) FfpStatus(__instance);
            if (value.Length != 5 || value[2] != '/') return;
            var p = __instance.parent;
            if (p == null || !p.ClassListContains("fm-league-history-chart")) return;
            value = "’" + value.Substring(3);
        }

        // ffp tile: "compliant" / "non-compliant" carry a neon lime / red inline in the uxml. apple's green and
        // red for the theme instead, found by the tick / cross container they sit in
        private static void FfpStatus(TextElement t)
        {
            var box = t.parent?.parent;
            if (box == null) return;
            var n = box.name;
            bool ok = n == "ui-tick_small_compliant", bad = n == "ui-cross_small_non-compliant";
            if (!ok && !bad) return;
            var light = ThemeState.IsLight;
            var c = ok ? (light ? new UnityEngine.Color32(0x24, 0x8A, 0x3D, 255) : new UnityEngine.Color32(0x30, 0xD1, 0x58, 255))
                       : (light ? new UnityEngine.Color32(0xD7, 0x00, 0x15, 255) : new UnityEngine.Color32(0xFF, 0x45, 0x3A, 255));
            t.style.color = new StyleColor(c);
        }

        // tactics wizard: the empty panel heading has a near white colour inline in the uxml, which beats
        // any uss. an inline colour from code beats that one
        private static void TacticsHeading(TextElement t)
        {
            if (t.name != "text" || !t.ClassListContains("heading-md")) return;
            var gp = t.parent?.parent;
            if (gp == null || (gp.name != "empty-state" && gp.parent?.name != "empty-states")) return;
            t.style.color = new StyleColor(new UnityEngine.Color(0.11f, 0.11f, 0.12f, 1f));
        }
    }
}
