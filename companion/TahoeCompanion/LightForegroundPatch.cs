using System.Collections.Generic;
using HarmonyLib;
using SI.Bindable;
using UnityEngine;

namespace TahoeCompanion
{
    // native code colours numbers (attributes, ratings) with the stock "on dark" scale; on the light theme
    // swap them for a darker scale that reads on white (the stock "on light" one was muddy olive in the
    // middle), and plain white text for the label colour
    internal static class LightForegroundPatch
    {
        private static readonly Dictionary<uint, uint> Map = new Dictionary<uint, uint>
        {
            { 0xFD5353u, 0xD70015u },
            { 0xF96A2Fu, 0xE0301Eu },
            { 0xF58207u, 0xE05300u },
            { 0xF8A20Bu, 0xD06E00u },
            // the yellow middle went olive and brown on white: amber, then plain label colour for average
            { 0xFCD110u, 0xCC7A00u },
            { 0xEDF419u, 0x3A3A3Cu },
            // greens get stronger with the value
            { 0xD4F021u, 0x3DA958u },
            { 0xB5ED28u, 0x22A04Bu },
            { 0x89EC32u, 0x0E8F3Eu },
            { 0x4EEB3Du, 0x007A33u },
            { 0xFFFFFFu, 0x1D1D1Fu },
            // the low band (1-5 with AttributeBands, the game alone gives it to 1-6) is a flat A6A6A6 that read as
            // disabled; secondary label grey, 4.5:1
            { 0xA6A6A6u, 0x6E6E73u },
            // position familiarity legend (natural .. makeshift), neon on white
            { 0x65E53Au, 0x0E8F3Eu },
            { 0xC2E028u, 0x3DA958u },
            { 0xF6CF0Cu, 0xCC7A00u },
            { 0xF58610u, 0xE05300u },
            { 0xF46919u, 0xE0301Eu },
            // transfer / loan status ("not set" lime)
            { 0xAED431u, 0x4F7A00u },
            // "air" white set from code with 60 % alpha (set piece wizard step labels and subtitle): label colour,
            // the alpha makes it a secondary grey
            { 0xF1F1FFu, 0x1D1D1Fu }
        };

        // dark theme: the same stock scale is neon on the dark groups; our dark palette instead
        private static readonly Dictionary<uint, uint> DarkMap = new Dictionary<uint, uint>
        {
            { 0xFD5353u, 0xFF453Au },
            { 0xF96A2Fu, 0xFF6A3Du },
            { 0xF58207u, 0xFF8C1Au },
            { 0xF8A20Bu, 0xFFA626u },
            { 0xFCD110u, 0xFFD60Au },
            { 0xEDF419u, 0xE6DC3Cu },
            { 0xD4F021u, 0xC4DC4Bu },
            { 0xB5ED28u, 0x9FD957u },
            { 0x89EC32u, 0x6BD560u },
            { 0x4EEB3Du, 0x30D158u },
            { 0xA6A6A6u, 0x9A9AA0u }
        };

        public static void Apply(Harmony harmony)
        {
            // 27.2 moved the setter's work into SIStyleSetterCore, shared with the new SIStyleSetterComponent
            // (the position pitch dots, among others, come through that one and missed the element's hooks).
            // both are hooked: the element may do the work inline, and a colour mapped twice stays the same as
            // no mapped colour is also a key
            Patch(harmony, typeof(SIStyleSetter));
            Patch(harmony, typeof(SIStyleSetterCore));
        }

        private static void Patch(Harmony harmony, System.Type t)
        {
            Hooks.Patch(harmony, AccessTools.Method(t, nameof(SIStyleSetter.BindColorToForeground), new[] { typeof(Color), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(LightForegroundPatch), nameof(Fg)));
            Hooks.Patch(harmony, AccessTools.Method(t, nameof(SIStyleSetter.BindColorToForeground32), new[] { typeof(Color32), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(LightForegroundPatch), nameof(Fg32)));
            Hooks.Patch(harmony, AccessTools.Method(t, nameof(SIStyleSetter.SetElementBackgroundColor), new[] { typeof(Color), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(LightForegroundPatch), nameof(Bg)));
            Hooks.Patch(harmony, AccessTools.Method(t, nameof(SIStyleSetter.SetElementBorderColor), new[] { typeof(Color), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(LightForegroundPatch), nameof(Bg)));
            // the Color32 twins: 27.1 paints the match day panels and the squad strip through these
            Hooks.Patch(harmony, AccessTools.Method(t, nameof(SIStyleSetter.SetElementBackgroundColor32), new[] { typeof(Color32), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(LightForegroundPatch), nameof(Bg32)));
            Hooks.Patch(harmony, AccessTools.Method(t, nameof(SIStyleSetter.BindColorToTint), new[] { typeof(Color), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(LightForegroundPatch), nameof(Tint)));
            Hooks.Patch(harmony, AccessTools.Method(t, nameof(SIStyleSetter.BindColorToTint32), new[] { typeof(Color32), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(LightForegroundPatch), nameof(Tint32)));
        }

        // icon tints set from code, light only (the "can respond" speech bubble is a pale blue)
        private static readonly Dictionary<uint, uint> TintMap = new Dictionary<uint, uint>();

        // which colours come through the new hooks, first few of each, to fill the maps
        private static readonly HashSet<string> Seen = new HashSet<string>();

        private static void Note(string kind, Color32 c)
        {
            if (Seen.Count > 60) return;
            var k = $"{kind} #{c.r:X2}{c.g:X2}{c.b:X2} a{c.a}";
            if (Seen.Add(k)) Plugin.Logger.LogInfo("colour from code: " + k);
        }

        private static void Bg32(ref Color32 color)
        {
            var key = ((uint)color.r << 16) | ((uint)color.g << 8) | color.b;
            uint to;
            if (ThemeState.IsLight) { if (!BgMap.TryGetValue(key, out to)) { Note("bg32", color); return; } }
            else if (!ThemeState.IsTahoe || !DarkBgMap.TryGetValue(key, out to)) return;
            color = new Color32((byte)(to >> 16), (byte)(to >> 8), (byte)to, color.a);
        }

        private static void Tint(ref Color color)
        {
            Color32 c = color;
            Tint32(ref c);
            color = c;
        }

        private static void Tint32(ref Color32 color)
        {
            if (!ThemeState.IsLight) return;
            var key = ((uint)color.r << 16) | ((uint)color.g << 8) | color.b;
            if (!TintMap.TryGetValue(key, out var to)) { Note("tint", color); return; }
            color = new Color32((byte)(to >> 16), (byte)(to >> 8), (byte)to, color.a);
        }

        // the "unsuitable" dots on the position pitch are near black, made for the dark green stock pitch.
        // only these exact colours, so club colours keep whatever they are
        // the natural position dot is a neon 65E53A in both themes: our green instead
        private static readonly Dictionary<uint, uint> BgMap = new Dictionary<uint, uint>
        {
            { 0x2A2424u, 0xD1D1D6u },
            { 0x2A1E1Eu, 0xC7C7CCu },
            { 0x65E53Au, 0x34C759u },
            // 27.1 pre-match team news: midnight panels and the twilight team sheet header, set from code
            { 0x232735u, 0xFFFFFFu },
            { 0x0F1025u, 0xEDEDF0u },
            // match squad strip cells: a 39 % navy wash from code
            { 0x0A0F1Eu, 0xFFFFFFu },
            // match formation widgets: the role half of the rating pill
            { 0x131727u, 0xE5E5EAu },
            // white kit colour in the match stats comparison bars, invisible on the white card
            { 0xF8F8F8u, 0xAEAEB2u }
        };

        // dark: the same near black dots vanished on the graphite pitch (they read as dark burgundy),
        // a mid grey that sits below the lines
        private static readonly Dictionary<uint, uint> DarkBgMap = new Dictionary<uint, uint>
        {
            { 0x2A2424u, 0x58585Cu },
            { 0x2A1E1Eu, 0x4A4A4Eu },
            { 0x65E53Au, 0x30D158u },
            // a black kit colour in the match stats comparison bars, invisible on the dark card
            { 0x080808u, 0x8E8E93u },
            // match squad strip cells: a 39 % navy wash from code, the strip's own grey instead
            { 0x0A0F1Eu, 0x1E1E1Eu }
        };

        private static void Bg(ref Color color)
        {
            Color32 c = color;
            var key = ((uint)c.r << 16) | ((uint)c.g << 8) | c.b;
            uint to;
            if (ThemeState.IsLight) { if (!BgMap.TryGetValue(key, out to)) { Note("bg", c); return; } }
            else if (!ThemeState.IsTahoe || !DarkBgMap.TryGetValue(key, out to)) return;
            color = new Color32((byte)(to >> 16), (byte)(to >> 8), (byte)to, c.a);
        }

        private static bool TryMap(byte r, byte g, byte b, out uint to)
        {
            to = 0;
            var key = ((uint)r << 16) | ((uint)g << 8) | b;
            if (ThemeState.IsLight) return Map.TryGetValue(key, out to);
            return ThemeState.IsTahoe && DarkMap.TryGetValue(key, out to);
        }

        private static void Fg(ref Color color)
        {
            Color32 c = color;
            if (!TryMap(c.r, c.g, c.b, out var to)) return;
            color = new Color32((byte)(to >> 16), (byte)(to >> 8), (byte)to, c.a);
        }

        private static void Fg32(ref Color32 color)
        {
            if (!TryMap(color.r, color.g, color.b, out var to)) return;
            color = new Color32((byte)(to >> 16), (byte)(to >> 8), (byte)to, color.a);
        }
    }
}
