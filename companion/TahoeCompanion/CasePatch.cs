using HarmonyLib;
using SI.Bindable;

namespace TahoeCompanion
{
    // nav tabs and tile titles are uppercased by SIText.TextCase from the uxml, the strings themselves
    // are mixed case. the skin doesn't shout, so uppercase becomes unchanged.
    // the uxml loader writes the field directly, so the flag is cleared right before the text is set
    internal static class CasePatch
    {
        public static void Apply(Harmony harmony)
        {
            var t = typeof(SIText);
            var prefix = new HarmonyMethod(typeof(CasePatch), nameof(Prefix));
            Hooks.Patch(harmony, AccessTools.Method(t, nameof(SIText.SetText), new[] { typeof(string) }), prefix: prefix);
            Hooks.Patch(harmony, AccessTools.PropertySetter(t, nameof(SIText.text)), prefix: prefix);
            // bound titles (instruction tiles) get their string through the private ApplyText, not the setter
            Hooks.Patch(harmony, AccessTools.Method(t, "ApplyText", new[] { typeof(string) }), prefix: prefix);
            Plugin.Logger.LogInfo("text case hook installed");
        }

        private const string Was = "tahoe-was-uppercase";

        private static void Prefix(SIText __instance)
        {
            if (!ThemeState.IsTahoe) return;
            if (__instance.TextCase != SIText.TextCaseType.UpperCase) return;
            __instance.TextCase = SIText.TextCaseType.Unchanged;
            // marked, so another skin picked later gets its uppercase back (no uss rule uses the class)
            __instance.AddToClassList(Was);
        }

        // after a skin switch without restart: true when the text needs setting again
        internal static bool Recase(SIText t, bool leftTahoe, bool enteredTahoe)
        {
            if (leftTahoe && t.ClassListContains(Was))
            {
                t.RemoveFromClassList(Was);
                t.TextCase = SIText.TextCaseType.UpperCase;
                return true;
            }
            if (!enteredTahoe || t.TextCase != SIText.TextCaseType.UpperCase) return false;
            t.TextCase = SIText.TextCaseType.Unchanged;
            t.AddToClassList(Was);
            return true;
        }
    }
}
