using FM.Lattice;
using HarmonyLib;

namespace TahoeCompanion
{
    // skin reload releases the old sheet and destroys its fonts while text jobs still use them,
    // and the game crashes in native code. DestroyLoadedFont is inlined, so skip Release itself.
    // the old sheet and fonts leak until a restart, a few mb per reload
    internal static class ReloadPatch
    {
        private static int _kept;

        public static void Apply(Harmony harmony)
        {
            var m = AccessTools.Method(typeof(StyleSheetLocalResourceProvider), nameof(StyleSheetLocalResourceProvider.Release));
            Hooks.Patch(harmony, m, prefix: new HarmonyMethod(typeof(ReloadPatch), nameof(Keep)));
        }

        private static bool Keep()
        {
            if (++_kept % 10 == 1) Plugin.Logger.LogInfo($"kept {_kept} old skin sheets alive");
            return false;
        }
    }
}
