using System;
using System.Text;
using TahoeCompanion.Core;
using FM.Graphics.Utility;
using FM.UI;
using HarmonyLib;
using Il2CppInterop.Runtime;
using SI.Core;
using UnityEngine;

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

        private static readonly Color?[,] Palette = new Color?[2, 4];

        // value is the representative the prefix put in, so its band is the band of the real number
        private static void TextPostfix(TypedValue value, ref TypedValue __result)
        {
            if (_inside || _reps == null || value == null || __result == null) return;
            if (!ThemeState.IsTahoe) return;
            var n = Number(value);
            if (n != null && IsBoxed(n.Value)) { __result = Untouchable(__result); return; }
            if (IsCustom()) return;
            var band = n == null ? null : AttributeScale.Band(n.Value);
            if (band == null) return;
            try
            {
                var theme = ThemeState.IsLight ? 1 : 0;
                var col = Palette[theme, band.Value] ??= Hex(AttributeScale.TextColour(band.Value, ThemeState.IsLight));
                // a copy: the returned value can be the preset's own object
                var copy = TypedValue.CreateCopyFrom(__result);
                var typed = copy?.TryCast<TypedValue<Color>>();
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
        private static readonly bool[] Boxed = new bool[21];
        // the scheme "Custom" from Preferences, the only one whose colours and thresholds can be edited: what the
        // player set there is what they get. not nudged, so the stock neon shades still get their theme version
        // (and white text stays readable in light)
        private static bool _custom;
        private static float _readAt = -10f;
        private static int _version;
        private static string _state = "";

        private static bool IsBoxed(int v)
        {
            if (v < 1 || v > 20) return false;
            Refresh();
            return Boxed[v];
        }

        private static bool IsCustom()
        {
            Refresh();
            return _custom;
        }

        // every 3 s, and at once when the game reports a change in its colour preferences
        private static void Refresh()
        {
            var now = Time.realtimeSinceStartup;
            if (now - _readAt < 3f && Scheme.Version == _version) return;
            _readAt = now;
            _custom = Scheme.ReadCustom();
            _version = Scheme.Version;
            var count = 0;
            _inside = true;
            try
            {
                for (var i = 1; i <= 20; i++)
                {
                    var bg = UIColourPresetsDataHandler.GetBackgroundColourForAttribute(TypedValue.Create(i))?.TryCast<TypedValue<Color>>();
                    Boxed[i] = bg != null && bg.Value.a > 0.1f;
                    if (Boxed[i]) count++;
                }
            }
            catch { Array.Clear(Boxed, 0, Boxed.Length); count = 0; }
            finally { _inside = false; }
            var state = $"{(_custom ? "custom" : "stock")} scheme, {count} of 20 values boxed (left as they are)";
            if (state != _state) Plugin.Logger.LogInfo("attribute colours: " + state);
            _state = state;
        }

        // the colour scheme picked in Preferences
        private static class Scheme
        {
            private static UIColourPresetsDataHandler? _handler;
            private static int _versionOffset;
            private static bool _failed;

            public static bool ReadCustom()
            {
                if (_failed) return false;
                try
                {
                    if (_versionOffset == 0) _versionOffset = Offset("Version");
                    var manager = ManualSingleton<UIColourPresetsManager>.Instance;
                    _handler = manager == null ? null : manager.ColourPresetDataHandler;
                    // "Custom" is the last one in the list
                    return _handler != null && _handler.m_selectedScheme == _handler.m_presets.Length - 1;
                }
                catch (Exception ex)
                {
                    _failed = true;
                    _handler = null;
                    Plugin.Logger.LogWarning($"attribute colours: can't read the game's scheme ({ex.GetType().Name}: {ex.Message}), custom colours won't be kept");
                    return false;
                }
            }

            // counts up with every change. a ValueWithChangeNotify<int>, a struct whose first member is the value
            public static unsafe int Version => _handler == null ? 0 : *(int*)(_handler.Pointer + _versionOffset);

            private static int Offset(string name)
            {
                var field = IL2CPP.il2cpp_class_get_field_from_name(Il2CppClassPointerStore<UIColourPresetsDataHandler>.NativeClassPtr, name);
                if (field == IntPtr.Zero) throw new MissingFieldException(nameof(UIColourPresetsDataHandler), name);
                return (int)IL2CPP.il2cpp_field_get_offset(field);
            }
        }

        private static TypedValue Untouchable(TypedValue t)
        {
            try
            {
                var copy = TypedValue.CreateCopyFrom(t);
                var typed = copy?.TryCast<TypedValue<Color>>();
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
            if (!ThemeState.IsTahoe) return;
            var n = Number(value);
            if (n != null && IsBoxed(n.Value)) __result = Untouchable(__result);
        }

        private static Color Hex(string hex)
        {
            var v = Convert.ToInt32(hex.TrimStart('#'), 16);
            return new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, 1f);
        }

        private static void Prefix(ref TypedValue value)
        {
            if (_inside || _reps == null || value == null) return;
            if (!ThemeState.IsTahoe) return;
            Calls++;
            var n = Number(value);
            if (n == null || IsBoxed(n.Value) || IsCustom()) return;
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
                var c = t.TryCast<TypedValue<Color>>();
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
