using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    // 27.1 templates (match scoreboard, goal popup, match squad strip, pre-match panels) carry literal colours in
    // their inline styles, and an inline style beats every skin rule. those literals live in each template's
    // inline style sheet, so they are swapped there, once per template, before elements get cloned. the swap
    // lives in memory for the whole session, so the stock colours are kept and put back whenever the applied
    // skin changes (another skin must see the game as it was; light and dark use different maps)
    internal static class InlineSheets
    {
        private static readonly Dictionary<uint, uint> LightMap = new Dictionary<uint, uint>
        {
            { 0x232735u, 0xFFFFFFu }, // midnight slots and panels -> card surface
            { 0x0F1025u, 0xEDEDF0u }, // twilight headers -> grouped grey
            { 0x0A0F1Eu, 0xFFFFFFu }, // midnight washes (squad strip cells)
            { 0xD2D2E4u, 0xF2F2F7u }, // lavender team box on the scoreboard
            { 0x131727u, 0xE5E5EAu }, // role half of the rating pill on match formation widgets
            { 0x0C433Au, 0xE5E5EAu }, // tactics pitch green behind formation blocks (team report, last played)
        };

        // dark: the same navy panels as the graphite card, the twilight headers a step up
        private static readonly Dictionary<uint, uint> DarkMap = new Dictionary<uint, uint>
        {
            { 0x232735u, 0x2B2B2Bu },
            { 0x0F1025u, 0x3A3A3Cu },
            { 0x0A0F1Eu, 0x1E1E1Eu },
            { 0x131727u, 0x3A3A3Cu },
            { 0x0C433Au, 0x262626u },
        };

        // templates laid out entirely with inline styles (figma exports) that the skin needs to lay out itself:
        // these inline properties are taken off the template, so the uss rules for it apply. (property, value)
        // with a null value drops the property whatever its value
        private static readonly Dictionary<string, (string Prop, string? Value)[]> Strip = new Dictionary<string, (string, string?)[]>
        {
            // player profile career stats tile: label over value columns 48 px wide, 12 px gaps and a list that
            // doesn't grow left room for one club row. CareerList gives the list every season; 50-players.uss puts
            // the summary on one line and lets the list fill the tile
            { "CareerStatsTile_4x2", new (string, string?)[] { ("flex-direction", "column"), ("margin-bottom", null), ("flex-grow", "0"), ("width", "48Pixel") } },
        };

        private static readonly HashSet<IntPtr> Done = new HashSet<IntPtr>();
        // every rule we took properties off, with its stock properties
        private static readonly List<(StyleRule Rule, Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<StyleProperty> Stock)> Stripped =
            new List<(StyleRule, Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<StyleProperty>)>();
        // every colour we changed: the sheet and its index, with the stock value
        private static readonly List<(StyleSheet Sheet, int Index, Color Stock)> Changes = new List<(StyleSheet, int, Color)>();
        private static float _next;
        private static bool _subscribed;
        public static int Sheets, Swapped;

        private static void OnSkinChanged()
        {
            try
            {
                var n = 0;
                foreach (var (sheet, index, stock) in Changes)
                {
                    if (sheet == null) continue;
                    var cols = sheet.colors;
                    if (cols == null || index >= cols.Length) continue;
                    cols[index] = stock;
                    n++;
                }
                if (n > 0) Plugin.Logger.LogInfo($"inline sheets: {n} stock colours restored (skin changed)");
                foreach (var (rule, stock) in Stripped)
                    if (rule != null) rule.m_Properties = stock;
                if (Stripped.Count > 0) Plugin.Logger.LogInfo($"inline sheets: {Stripped.Count} stripped rules restored (skin changed)");
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"inline sheets restore: {ex.GetType().Name}: {ex.Message}");
            }
            Changes.Clear();
            Stripped.Clear();
            Done.Clear();
            Sheets = Swapped = 0;
            _next = 0;
        }

        // cheap enough every few seconds: templates come in with bundles (match ui at the first match)
        public static void Tick()
        {
            if (!_subscribed && ThemeState.Ready)
            {
                ThemeState.Changed += OnSkinChanged;
                _subscribed = true;
            }
            if (!ThemeState.Ready || !ThemeState.IsApple) return;
            if (Time.realtimeSinceStartup < _next) return;
            _next = Time.realtimeSinceStartup + 5f;
            try { Run(); }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"inline sheets: {ex.GetType().Name}: {ex.Message}");
                _next = float.MaxValue;
            }
        }

        private static void Run()
        {
            var all = Resources.FindObjectsOfTypeAll<VisualTreeAsset>();
            var before = Swapped;
            for (var i = 0; i < all.Length; i++)
            {
                var vta = all[i];
                if (vta == null || !Done.Add(vta.Pointer)) continue;
                // broadcast scoreboards keep their own navy / lavender graphics (text colours share the values)
                if (vta.name != null && vta.name.IndexOf("Scoreboard", StringComparison.Ordinal) >= 0) continue;
                var map = ThemeState.IsLight ? LightMap : DarkMap;
                var sheet = vta.inlineSheet;
                if (sheet == null) continue;
                if (vta.name != null && Strip.TryGetValue(vta.name, out var drop)) StripRules(vta.name, sheet, drop);
                var cols = sheet.colors;
                if (cols == null) continue;
                var hit = false;
                for (var c = 0; c < cols.Length; c++)
                {
                    Color32 col = cols[c];
                    var key = ((uint)col.r << 16) | ((uint)col.g << 8) | col.b;
                    if (!map.TryGetValue(key, out var to)) continue;
                    Changes.Add((sheet, c, cols[c]));
                    cols[c] = new Color32((byte)(to >> 16), (byte)(to >> 8), (byte)to, col.a);
                    Swapped++;
                    hit = true;
                }
                if (hit) Sheets++;
            }
            if (Swapped != before)
            {
                Plugin.Logger.LogInfo($"inline sheets: {Swapped} colours in {Sheets} templates swapped ({Done.Count} seen)");
                FixLive(ThemeState.IsLight ? LightMap : DarkMap);
            }
        }

        // a template cloned in the seconds before its sheet was swapped (the pass runs every 5 s; the pre-match
        // team news panel is built the moment the match bundle loads) keeps the stock colours inline. after a
        // pass that swapped something, live elements whose inline background is one of the stock literals get the
        // mapped colour. scoreboards are left alone, as in the sheet pass. runs only after such a pass (a few
        // times a session); the colours set here stay until a restart, like the swapped sheets
        private static void FixLive(Dictionary<uint, uint> map)
        {
            var n = 0;
            void Walk(VisualElement e)
            {
                if (e.ClassListContains("fm-scoreboard") || (e.name != null && e.name.IndexOf("Scoreboard", StringComparison.OrdinalIgnoreCase) >= 0)) return;
                var bg = e.style.backgroundColor;
                if (bg.keyword == StyleKeyword.Undefined)
                {
                    Color32 col = bg.value;
                    var key = ((uint)col.r << 16) | ((uint)col.g << 8) | col.b;
                    if (col.a > 0 && map.TryGetValue(key, out var to))
                    {
                        e.style.backgroundColor = (Color)new Color32((byte)(to >> 16), (byte)(to >> 8), (byte)to, col.a);
                        n++;
                    }
                }
                for (var i = 0; i < e.hierarchy.childCount; i++) Walk(e.hierarchy[i]);
            }
            try
            {
                foreach (var root in Ui.PanelRoots()) Walk(root);
                if (n > 0) Plugin.Logger.LogInfo($"inline sheets: {n} live elements cloned before the swap recoloured");
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"inline sheets live pass: {ex.GetType().Name}: {ex.Message}"); }
        }

        private static void StripRules(string name, StyleSheet sheet, (string Prop, string? Value)[] drop)
        {
            var rules = sheet.rules;
            var n = 0;
            for (var r = 0; rules != null && r < rules.Length; r++)
            {
                var rule = rules[r];
                var props = rule?.properties;
                if (props == null) continue;
                var keep = new List<StyleProperty>();
                for (var i = 0; i < props.Length; i++)
                {
                    var pr = props[i];
                    if (Matches(sheet, pr, drop)) n++;
                    else keep.Add(pr);
                }
                if (keep.Count == props.Length) continue;
                Stripped.Add((rule!, props));
                rule!.m_Properties = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<StyleProperty>(keep.ToArray());
            }
            if (n > 0) Plugin.Logger.LogInfo($"inline sheets: {n} inline properties taken off {name}");
        }

        private static bool Matches(StyleSheet sheet, StyleProperty pr, (string Prop, string? Value)[] drop)
        {
            foreach (var (prop, value) in drop)
            {
                if (pr.name != prop) continue;
                if (value == null) return true;
                var vals = pr.values;
                if (vals == null || vals.Length != 1) continue;
                var h = vals[0];
                var text = h.valueType.ToString() switch
                {
                    "Enum" => sheet.strings[h.valueIndex],
                    "Float" => sheet.floats[h.valueIndex].ToString(System.Globalization.CultureInfo.InvariantCulture),
                    "Dimension" => sheet.dimensions[h.valueIndex].value.ToString(System.Globalization.CultureInfo.InvariantCulture) + sheet.dimensions[h.valueIndex].unit,
                    _ => null
                };
                if (text == value) return true;
            }
            return false;
        }
    }
}
