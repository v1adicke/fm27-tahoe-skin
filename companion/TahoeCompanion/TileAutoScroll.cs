using System;
using HarmonyLib;
using SI.Bindable;

namespace TahoeCompanion
{
    // a tile whose content is taller than the tile scrolls by itself, down and back up like a ticker (SI
    // AutoScroller in vertical mode, e.g. the Stages list next to the competition fixtures). nothing in a mac app
    // moves on its own, so in the apple skins the vertical ticker step is skipped and the list stays where the
    // user leaves it. the horizontal mode (a long name sliding along on hover) is left alone. the step is
    // OnValueChanged, run every 16 ms by the schedule ScrollBarUpdate sets up (seen in the disassembly: it reads
    // the clock, counts down the pause at the ends and moves the offset). skipping ScrollBarUpdate instead made
    // the list jump faster, its clock stayed old
    internal static class TileAutoScroll
    {
        public static void Apply(Harmony harmony)
        {
            Hooks.Patch(harmony, AccessTools.Method(typeof(AutoScroller), nameof(AutoScroller.OnValueChanged)),
                prefix: new HarmonyMethod(typeof(TileAutoScroll), nameof(Prefix)));
        }

        private static bool Prefix(AutoScroller __instance)
        {
            try
            {
                return !(ThemeState.IsApple && __instance.ScrollerMode == AutoScroller.AutoScrollViewMode.Vertical);
            }
            catch (Exception)
            {
                return true;
            }
        }
    }
}
