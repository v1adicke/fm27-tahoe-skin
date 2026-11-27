using System;
using System.Collections.Generic;
using System.Diagnostics;
using TahoeCompanion.Core;
using HarmonyLib;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    // softens club colours before the game paints them
    internal static class ClubColourPatches
    {
        private static readonly Dictionary<uint, Rgb> Cache = new Dictionary<uint, Rgb>(256);
        private static PastelProfile? _cachedFor;
        private static readonly Stopwatch Perf = new Stopwatch();
        private static long _calls, _ticks, _total, _scopeTicks;

        public static void Apply(Harmony harmony)
        {
            var g = typeof(SIGradient);
            Hooks.Patch(harmony, AccessTools.Method(g, nameof(SIGradient.ApplyColours), new[] { typeof(Color), typeof(Color) }),
                prefix: new HarmonyMethod(typeof(ClubColourPatches), nameof(GradientColours)));
            Hooks.Patch(harmony, AccessTools.Method(g, nameof(SIGradient.ApplyColours), new[] { typeof(Color32), typeof(Color32) }),
                prefix: new HarmonyMethod(typeof(ClubColourPatches), nameof(GradientColours32)));
            Hooks.Patch(harmony, AccessTools.Method(g, nameof(SIGradient.ApplyRGBFromColourString), new[] { typeof(string), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(ClubColourPatches), nameof(GradientString)));
            Hooks.Patch(harmony, AccessTools.Method(g, nameof(SIGradient.ApplyRGBFromColourStringWithAlpha), new[] { typeof(string), typeof(float), typeof(float) }),
                prefix: new HarmonyMethod(typeof(ClubColourPatches), nameof(GradientStringAlpha)));
            Hooks.Patch(harmony, AccessTools.Method(g, nameof(SIGradient.ApplyColoursFrom2ColourStrings), new[] { typeof(string), typeof(string) }),
                prefix: new HarmonyMethod(typeof(ClubColourPatches), nameof(GradientTwoStrings)));
            var i = typeof(SIImage);
            Hooks.Patch(harmony, AccessTools.Method(i, nameof(SIImage.ApplyRGBColour), new[] { typeof(Color) }),
                prefix: new HarmonyMethod(typeof(ClubColourPatches), nameof(ImageColour)));
            Hooks.Patch(harmony, AccessTools.Method(i, nameof(SIImage.ApplyRGBColour32), new[] { typeof(Color32) }),
                prefix: new HarmonyMethod(typeof(ClubColourPatches), nameof(ImageColour32)));
            Hooks.Patch(harmony, AccessTools.Method(i, nameof(SIImage.ApplyRGBFromColourString), new[] { typeof(string) }),
                prefix: new HarmonyMethod(typeof(ClubColourPatches), nameof(ImageString)));
            // bindings write m_startColour/m_endColour directly and then call SetColours, so hook that too
            Hooks.Patch(harmony, AccessTools.Method(g, "SetColours"), prefix: new HarmonyMethod(typeof(ClubColourPatches), nameof(SetColoursPrefix)));
            ThemeState.Changed += () => { lock (Cache) Cache.Clear(); Last.Clear(); IdentitySurfaces.Reset(); };
        }

        // what we wrote last time per gradient, so a re-run of SetColours doesn't soften twice
        private static readonly Dictionary<System.IntPtr, (Color s, Color e)> Last = new Dictionary<System.IntPtr, (Color, Color)>();

        static void SetColoursPrefix(SIGradient __instance)
        {
            if (GradDump.Tracing) GradDump.Record(__instance, "SetColours", GradDump.C(__instance.m_startColour) + " " + GradDump.C(__instance.m_endColour));
            if (TacticsHeader(__instance)) return;
            if (IdentitySurfaces.Apply(__instance)) return;
            if (!Begin(__instance, out var p)) return;
            var a = __instance.m_startColour;
            var b = __instance.m_endColour;
            if (Last.TryGetValue(__instance.Pointer, out var prev) && prev.s == a && prev.e == b) { End(); return; }
            var sa = Soft(a, p);
            var sb = Soft(b, p);
            __instance.m_startColour = sa;
            __instance.m_endColour = sb;
            if (Last.Count > 2048) Last.Clear();
            Last[__instance.Pointer] = (sa, sb);
            End();
        }

        // the tactics header bar is a teal gradient with a teal 2px frame (literal, deeper sheet). on our skins
        // it becomes the plain group surface with a hairline, like every other box
        private static bool TacticsHeader(SIGradient g)
        {
            if (ThemeState.SkinId?.StartsWith("apple", StringComparison.Ordinal) != true) return false;
            if (!g.ClassListContains("frame-tactics-nav-menu")) return false;
            var c = ThemeState.IsLight ? new Color(1f, 1f, 1f, 1f) : new Color(0.165f, 0.165f, 0.165f, 1f);
            g.m_startColour = c;
            g.m_endColour = c;
            var line = ThemeState.IsLight ? new Color(0f, 0f, 0f, 0.10f) : new Color(1f, 1f, 1f, 0.08f);
            g.style.borderTopColor = line; g.style.borderBottomColor = line;
            g.style.borderLeftColor = line; g.style.borderRightColor = line;
            g.style.borderTopWidth = 1; g.style.borderBottomWidth = 1; g.style.borderLeftWidth = 1; g.style.borderRightWidth = 1;
            g.style.borderTopLeftRadius = 12; g.style.borderTopRightRadius = 12;
            g.style.borderBottomLeftRadius = 12; g.style.borderBottomRightRadius = 12;
            return true;
        }

        // elements keep their names/classes, so the scope answer is cached per element
        private static readonly Dictionary<System.IntPtr, bool> ScopeCache = new Dictionary<System.IntPtr, bool>(1024);

        private static bool InScope(VisualElement e)
        {
            if (Plugin.Settings.PastelAll) return true;
            if (ScopeCache.TryGetValue(e.Pointer, out var known)) return known;
            if (ScopeCache.Count > 8192) ScopeCache.Clear();
            return ScopeCache[e.Pointer] = InScopeSlow(e);
        }

        private static bool InScopeSlow(VisualElement e)
        {
            var names = new List<string>(5);
            var classes = new List<string>(8);
            var x = e;
            for (var depth = 0; x != null && depth < 5; depth++, x = x.parent)
            {
                if (!string.IsNullOrEmpty(x.name)) names.Add(x.name);
                var cl = x.GetClassesForIteration();
                for (var k = 0; cl != null && k < cl.Count; k++) classes.Add(cl[k]);
            }
            return PastelScope.Matches(names, classes);
        }

        private static Rgb Soften(Rgb c, PastelProfile p)
        {
            var key = (uint)(c.R << 16 | c.G << 8 | c.B);
            lock (Cache)
            {
                if (!ReferenceEquals(_cachedFor, p)) { Cache.Clear(); _cachedFor = p; }
                if (Cache.TryGetValue(key, out var hit)) return hit;
                var r = Pastel.Apply(c, p);
                if (Cache.Count > 256) Cache.Clear();
                Cache[key] = r;
                return r;
            }
        }

        private static bool Begin(VisualElement e, out PastelProfile profile)
        {
            profile = ThemeState.Current!;
            if (profile == null || !Plugin.Settings.EnableClubPastel) return false;
            if (!Plugin.Settings.PerfLog) return InScope(e);
            Perf.Restart();
            var ok = InScope(e);
            _scopeTicks += Perf.ElapsedTicks;
            if (++_total % 200 == 0)
                Plugin.Logger.LogInfo($"pastel hooks: {_total} calls, {_calls} in scope, scope check avg {_scopeTicks * 1_000_000.0 / Stopwatch.Frequency / _total:0.0} us");
            return ok;
        }

        private static void End()
        {
            if (!Plugin.Settings.PerfLog) return;
            _ticks += Perf.ElapsedTicks; _calls++;
            if (_calls % 200 == 0)
                Plugin.Logger.LogInfo($"pastel hook: {_calls} calls, avg {_ticks * 1_000_000.0 / Stopwatch.Frequency / _calls:0.0} us");
        }

        private static Color Soft(Color c, PastelProfile p)
        {
            var r = Soften(new Rgb((byte)Mathf.Clamp(c.r * 255, 0, 255), (byte)Mathf.Clamp(c.g * 255, 0, 255), (byte)Mathf.Clamp(c.b * 255, 0, 255)), p);
            return new Color(r.R / 255f, r.G / 255f, r.B / 255f, c.a);
        }

        private static Color32 Soft32(Color32 c, PastelProfile p)
        {
            var r = Soften(new Rgb(c.r, c.g, c.b), p);
            return new Color32(r.R, r.G, r.B, c.a);
        }

        private static string SoftHex(string s, PastelProfile p)
        {
            if (!Pastel.TryParseHex(s, out var rgb, out var a)) return s;
            var r = Soften(rgb, p);
            return s.TrimStart('#').Length == 8 ? Pastel.ToHex(r, a) : Pastel.ToHex(r, a).Substring(0, 7);
        }

        static void GradientColours(SIGradient __instance, ref Color startColour, ref Color endColour)
        {
            if (GradDump.Tracing) GradDump.Record(__instance, "ApplyColours", GradDump.C(startColour) + " " + GradDump.C(endColour));
            if (!Begin(__instance, out var p)) return;
            startColour = Soft(startColour, p); endColour = Soft(endColour, p); End();
        }

        static void GradientColours32(SIGradient __instance, ref Color32 startColour, ref Color32 endColour)
        {
            if (GradDump.Tracing) GradDump.Record(__instance, "ApplyColours32", GradDump.C(startColour) + " " + GradDump.C(endColour));
            if (!Begin(__instance, out var p)) return;
            startColour = Soft32(startColour, p); endColour = Soft32(endColour, p); End();
        }

        static void GradientString(SIGradient __instance, ref string colour)
        {
            if (GradDump.Tracing) GradDump.Record(__instance, "ApplyRGBFromColourString", colour ?? "null");
            if (!Begin(__instance, out var p)) return;
            colour = SoftHex(colour, p); End();
        }

        static void GradientStringAlpha(SIGradient __instance, ref string colour)
        {
            if (GradDump.Tracing) GradDump.Record(__instance, "ApplyRGBFromColourStringWithAlpha", colour ?? "null");
            if (!Begin(__instance, out var p)) return;
            colour = SoftHex(colour, p); End();
        }

        static void GradientTwoStrings(SIGradient __instance, ref string startColour, ref string endColour)
        {
            if (GradDump.Tracing) GradDump.Record(__instance, "ApplyColoursFrom2ColourStrings", (startColour ?? "null") + " " + (endColour ?? "null"));
            if (!Begin(__instance, out var p)) return;
            startColour = SoftHex(startColour, p); endColour = SoftHex(endColour, p); End();
        }

        static void ImageColour(SIImage __instance, ref Color colour)
        {
            if (!Begin(__instance, out var p)) return;
            colour = Soft(colour, p); End();
        }

        static void ImageColour32(SIImage __instance, ref Color32 colour)
        {
            if (!Begin(__instance, out var p)) return;
            colour = Soft32(colour, p); End();
        }

        static void ImageString(SIImage __instance, ref string colourString)
        {
            if (!Begin(__instance, out var p)) return;
            colourString = SoftHex(colourString, p); End();
        }
    }
}
