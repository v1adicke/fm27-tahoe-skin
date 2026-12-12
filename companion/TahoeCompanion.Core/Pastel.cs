using System;
using System.Globalization;

namespace TahoeCompanion.Core
{
    public sealed record PastelProfile(double ChromaScale, double MinL, double MaxL)
    {
        public static PastelProfile Light => new(0.55, 0.78, 1.0);
        public static PastelProfile Dark => new(0.55, 0.38, 0.50);
    }

    public static class Pastel
    {
        public static Rgb Apply(Rgb c, PastelProfile p)
        {
            var (l, chroma, h) = Oklch.FromRgb(c);
            l = Math.Clamp(l, p.MinL, p.MaxL);
            return Oklch.ToRgb(l, chroma * p.ChromaScale, h);
        }

        public static bool TryParseHex(string? text, out Rgb rgb, out byte alpha)
        {
            rgb = default; alpha = 255;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var s = text!.Trim().TrimStart('#');
            if (s.Length == 3 || s.Length == 4)
            {
                var e = "";
                foreach (var ch in s) e += new string(ch, 2);
                s = e;
            }
            if (s.Length != 6 && s.Length != 8) return false;
            if (!int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _)) return false;
            byte P(int i) => byte.Parse(s.Substring(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            rgb = new Rgb(P(0), P(2), P(4));
            if (s.Length == 8) alpha = P(6);
            return true;
        }

        public static string ToHex(Rgb rgb, byte alpha) => $"#{rgb.R:X2}{rgb.G:X2}{rgb.B:X2}{alpha:X2}";
    }

    // which elements get the pastel treatment when the scope is "ClubOnly"
    public static class PastelScope
    {
        private static readonly string[] Names = { "Club", "Nation", "PrimaryNavigationBarClubColours", "HomeColour", "AwayColour", "ClubGradient", "NationGradient", "ClubGradientTdd", "EntityGradient" };
        private static readonly string[] Classes = { "clubcolours-border", "navigation-core-clubname-kit", "fm-club-primary-color", "fm-club-secondary-color", "navigation-header-gradient" };

        public static bool Matches(System.Collections.Generic.IReadOnlyList<string> names, System.Collections.Generic.IReadOnlyList<string> classes)
        {
            foreach (var n in names)
                foreach (var w in Names)
                    if (string.Equals(n, w, StringComparison.Ordinal)) return true;
            foreach (var c in classes)
                foreach (var w in Classes)
                    if (string.Equals(c, w, StringComparison.Ordinal)) return true;
            return false;
        }
    }
}
