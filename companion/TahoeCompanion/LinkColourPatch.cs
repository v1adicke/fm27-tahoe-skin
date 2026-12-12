using System.Collections.Generic;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    // entity links inside texts (club and player names) get a hardcoded white <color> from native code,
    // invisible in the light theme. swap it for the label colour when the text is set. other bright
    // colours meant for a dark background (pink injured names...) get darker with the same hue.
    // only installed when the game starts on a light skin. hooking SIText.ApplyStylingToEmbeddedDataString
    // corrupts its by-value struct argument under il2cpp, and TextComposition.ApplyCase crashed the game
    internal static class LinkColourPatch
    {
        private static readonly Regex White = new Regex("<color=\"?#FFFFFF(FF)?\"?>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex Any = new Regex("<color=\"?#([0-9A-Fa-f]{6})([0-9A-Fa-f]{2})?\"?>", RegexOptions.Compiled);

        public static void Apply(Harmony harmony)
        {
            var m = AccessTools.PropertySetter(typeof(TextElement), nameof(TextElement.text));
            Hooks.Patch(harmony, m, prefix: new HarmonyMethod(typeof(LinkColourPatch), nameof(Prefix)));
            Plugin.Logger.LogInfo("light link colour hook installed");
        }

        private static void Prefix(ref string value)
        {
            if (!ThemeState.IsLight || value == null || value.Length < 16 || value.IndexOf("<color=", System.StringComparison.Ordinal) < 0) return;
            value = White.Replace(value, "<color=#000000D9>");
            value = Any.Replace(value, m =>
            {
                if (Darker(m.Groups[1].Value) is not string d) return m.Value;
                lock (Produced) Produced[d.ToUpperInvariant()] = m.Groups[1].Value;
                return "<color=#" + d + m.Groups[2].Value + ">";
            });
        }

        // darker colour -> the game's colour, to give texts their colours back when the light skin is left
        private static readonly Dictionary<string, string> Produced = new Dictionary<string, string>();
        private static readonly Regex Ours = new Regex("<color=#([0-9A-Fa-f]{6})([0-9A-Fa-f]{2})?>", RegexOptions.Compiled);

        internal static string Restore(string text) => Ours.Replace(text, m =>
        {
            var hex = m.Groups[1].Value.ToUpperInvariant();
            if (hex == "000000" && m.Groups[2].Value.ToUpperInvariant() == "D9") return "<color=#FFFFFF>";
            lock (Produced) return Produced.TryGetValue(hex, out var stock) ? "<color=#" + stock + m.Groups[2].Value + ">" : m.Value;
        });

        // hex of a readable version on white, or null when the colour is already fine (dark or grey). judged by
        // contrast, not hsl lightness: the women's football green #15C168 has lightness 0.42 but only 2.3:1 on
        // white. the hue stays, the lightness goes down until the text reaches 4.5:1
        internal static string? Darker(string hex)
        {
            var rgb = System.Convert.ToInt32(hex, 16);
            float r = (rgb >> 16 & 255) / 255f, g = (rgb >> 8 & 255) / 255f, b = (rgb & 255) / 255f;
            float max = System.Math.Max(r, System.Math.Max(g, b)), min = System.Math.Min(r, System.Math.Min(g, b));
            float l = (max + min) / 2, d = max - min;
            if (d < 0.15f || Luminance(r, g, b) <= MaxLuminance) return null;
            float sat = d / (1 - System.Math.Abs(2 * l - 1));
            float h = max == r ? (g - b) / d % 6 : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
            h = (h * 60 + 360) % 360;
            float ns = System.Math.Min(sat, 0.85f);
            for (var nl = System.Math.Min(l, 0.5f); nl > 0.15f; nl -= 0.02f)
            {
                Hsl(h, ns, nl, out var rr, out var gg, out var bb);
                if (Luminance(rr, gg, bb) > MaxLuminance) continue;
                int To(float v) => (int)System.Math.Round(v * 255);
                return $"{To(rr):X2}{To(gg):X2}{To(bb):X2}";
            }
            return null;
        }

        // 4.5:1 against white
        private const float MaxLuminance = 0.183f;

        private static float Luminance(float r, float g, float b)
        {
            static float Lin(float c) => c <= 0.03928f ? c / 12.92f : (float)System.Math.Pow((c + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * Lin(r) + 0.7152f * Lin(g) + 0.0722f * Lin(b);
        }

        private static void Hsl(float h, float s, float l, out float r, out float g, out float b)
        {
            float c = (1 - System.Math.Abs(2 * l - 1)) * s, x = c * (1 - System.Math.Abs(h / 60 % 2 - 1)), m = l - c / 2;
            float rr, gg, bb;
            if (h < 60) { rr = c; gg = x; bb = 0; } else if (h < 120) { rr = x; gg = c; bb = 0; }
            else if (h < 180) { rr = 0; gg = c; bb = x; } else if (h < 240) { rr = 0; gg = x; bb = c; }
            else if (h < 300) { rr = x; gg = 0; bb = c; } else { rr = c; gg = 0; bb = x; }
            r = rr + m; g = gg + m; b = bb + m;
        }
    }
}
