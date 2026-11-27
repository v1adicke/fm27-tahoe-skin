using System;
using System.Text;
using TahoeCompanion.Core;
using FM.Graphics.Utility;
using HarmonyLib;
using SI.Core;

namespace TahoeCompanion
{
    // attribute colours by band (Core/AttributeScale): the game's colour functions for an attribute value
    // (text, background) get a representative value of the wanted band instead. a new TypedValue is
    // passed, the caller's value object (also used for the number text) is never touched
    internal static class AttributeBands
    {
        private static bool _inside;
        private static int[]? _reps;
        public static long Calls, Changed;

        public static void Apply(Harmony harmony)
        {
            _reps = AttributeScale.ParseReps(Plugin.Settings.AttributeBandRepresentatives);
            if (!Plugin.Settings.AttributeBands || _reps == null)
            {
                Plugin.Logger.LogInfo("attribute bands off");
                return;
            }
            var t = typeof(UIColourPresetsDataHandler);
            var pre = new HarmonyMethod(typeof(AttributeBands), nameof(Prefix));
            // text and background follow the bands; the border is the game's extra mark for its top values and
            // keeps the real number, so a representative never adds or removes that mark
            // the text colour itself is ours (postfix): the stock colour of a band depends on the game's preset
            Hooks.Patch(harmony, AccessTools.Method(t, nameof(UIColourPresetsDataHandler.GetTextColourForAttribute), new[] { typeof(TypedValue) }),
                prefix: pre, postfix: new HarmonyMethod(typeof(AttributeBands), nameof(TextPostfix)));
            Hooks.Patch(harmony, AccessTools.Method(t, nameof(UIColourPresetsDataHandler.GetBackgroundColourForAttribute), new[] { typeof(TypedValue) }),
                prefix: pre, postfix: new HarmonyMethod(typeof(AttributeBands), nameof(BackgroundPostfix)));
            Plugin.Logger.LogInfo("attribute bands on: 1-5 / 6-10 / 11-15 / 16-20 -> " + string.Join(",", _reps));
        }

        private static readonly UnityEngine.Color?[,] Palette = new UnityEngine.Color?[2, 4];

        // value is the representative the prefix put in, so its band is the band of the real number
        private static void TextPostfix(TypedValue value, ref TypedValue __result)
        {
            if (_inside || _reps == null || value == null || __result == null) return;
            if (ThemeState.SkinId?.StartsWith("apple", StringComparison.Ordinal) != true) return;
            var n = Number(value);
            if (n != null && IsBoxed(n.Value)) { __result = Untouchable(__result); return; }
            var band = n == null ? null : AttributeScale.Band(n.Value);
            if (band == null) return;
            try
            {
                var theme = ThemeState.IsLight ? 1 : 0;
                var col = Palette[theme, band.Value] ??= Hex(AttributeScale.TextColour(band.Value, ThemeState.IsLight));
                // a copy: the returned value can be the preset's own object
                var copy = TypedValue.CreateCopyFrom(__result);
                var typed = copy?.TryCast<TypedValue<UnityEngine.Color>>();
                if (typed == null) return;
                typed.Value = col;
                __result = copy!;
            }
            catch (Exception ex)
            {
                if (!_warned) Plugin.Logger.LogWarning($"attribute text colour: {ex.GetType().Name}: {ex.Message}");
                _warned = true;
            }
        }

        private static bool _warned;

        // the player's colour preset can draw values on a coloured box (white on black, black on yellow...). a value
        // with a box keeps the preset's colours: no band, no own palette, and the colours are nudged off the exact
        // values the foreground / background maps would catch (white text would turn dark in light). values without
        // a box get the skin's own scale. checked per value, presets mix both
        private static readonly bool[] Opaque = new bool[21];
        private static float _opaqueAt = -10f;
        private static int _boxedCount = -1;

        private static bool IsBoxed(int v)
        {
            if (v < 1 || v > 20) return false;
            var now = UnityEngine.Time.realtimeSinceStartup;
            if (now - _opaqueAt >= 3f)
            {
                _opaqueAt = now;
                var count = 0;
                _inside = true;
                try
                {
                    for (var i = 1; i <= 20; i++)
                    {
                        var bg = UIColourPresetsDataHandler.GetBackgroundColourForAttribute(TypedValue.Create(i))?.TryCast<TypedValue<UnityEngine.Color>>();
                        Opaque[i] = bg != null && bg.Value.a > 0.1f;
                        if (Opaque[i]) count++;
                    }
                }
                catch { Array.Clear(Opaque, 0, Opaque.Length); count = 0; }
                finally { _inside = false; }
                if (count != _boxedCount) Plugin.Logger.LogInfo($"attribute colours: {count} of 20 values boxed by the player's preset (left as they are)");
                _boxedCount = count;
            }
            return Opaque[v];
        }

        private static TypedValue Untouchable(TypedValue t)
        {
            try
            {
                var copy = TypedValue.CreateCopyFrom(t);
                var typed = copy?.TryCast<TypedValue<UnityEngine.Color>>();
                if (typed == null) return t;
                var c = typed.Value;
                c.b = c.b > 0.5f ? c.b - 1f / 255f : c.b + 1f / 255f;
                typed.Value = c;
                return copy!;
            }
            catch { return t; }
        }

        private static void BackgroundPostfix(TypedValue value, ref TypedValue __result)
        {
            if (_inside || __result == null || value == null) return;
            if (ThemeState.SkinId?.StartsWith("apple", StringComparison.Ordinal) != true) return;
            var n = Number(value);
            if (n != null && IsBoxed(n.Value)) __result = Untouchable(__result);
        }

        private static UnityEngine.Color Hex(string hex)
        {
            var v = Convert.ToInt32(hex.TrimStart('#'), 16);
            return new UnityEngine.Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, 1f);
        }

        private static void Prefix(ref TypedValue value)
        {
            if (_inside || _reps == null || value == null) return;
            if (ThemeState.SkinId?.StartsWith("apple", StringComparison.Ordinal) != true) return;
            Calls++;
            var n = Number(value);
            if (n == null || IsBoxed(n.Value)) return;
            var rep = AttributeScale.Representative(n.Value, _reps);
            // a representative with a box of its own would bring that box onto an unboxed value
            if (rep == null || IsBoxed(rep.Value)) return;
            value = TypedValue.Create(rep.Value);
            Changed++;
        }

        // the value as a whole number, or null when it isn't a plain number (ranges, text, unknown)
        private static int? Number(TypedValue v)
        {
            var num = v.TryCast<NumericTypedValue>();
            if (num == null) return null;
            var d = num.Value;
            var kind = d.Kind.ToString();
            if (kind.Contains("Float") || kind.Contains("Double"))
            {
                var f = d.GetDouble();
                if (Math.Abs(f - Math.Round(f)) > 1e-6) return null;
                return (int)Math.Round(f);
            }
            return d.GetInt(0);
        }

        // "attrprefs": the stock colour the game gives each value 1-20, with and without the bands
        public static string Dump()
        {
            var sb = new StringBuilder();
            sb.Append($"bands {(_reps == null ? "off" : string.Join(",", _reps))}  calls {Calls}  changed {Changed}\n");
            for (var v = 1; v <= 20; v++)
            {
                _inside = true;
                var stock = Describe(UIColourPresetsDataHandler.GetTextColourForAttribute(TypedValue.Create(v)));
                var stockBg = Describe(UIColourPresetsDataHandler.GetBackgroundColourForAttribute(TypedValue.Create(v)));
                var border = Describe(UIColourPresetsDataHandler.GetBorderColourForAttribute(TypedValue.Create(v)));
                _inside = false;
                var banded = Describe(UIColourPresetsDataHandler.GetTextColourForAttribute(TypedValue.Create(v)));
                var bandedBg = Describe(UIColourPresetsDataHandler.GetBackgroundColourForAttribute(TypedValue.Create(v)));
                sb.Append($"{v,2}  text {stock} -> {banded}   background {stockBg} -> {bandedBg}   border {border} (kept)\n");
            }
            return sb.ToString();
        }

        private static string Describe(TypedValue? t)
        {
            if (t == null) return "null";
            try
            {
                var c = t.TryCast<TypedValue<UnityEngine.Color>>();
                if (c != null)
                {
                    var col = c.Value;
                    return $"#{(int)Math.Round(col.r * 255):X2}{(int)Math.Round(col.g * 255):X2}{(int)Math.Round(col.b * 255):X2}/{col.a:0.00}";
                }
            }
            catch (Exception ex) { return "?" + ex.GetType().Name; }
            return t.ToString() ?? "?";
        }
    }
}
