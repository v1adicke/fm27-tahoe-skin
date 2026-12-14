using System;
using System.Collections.Generic;

namespace TahoeCompanion.Core
{
    // attribute highlights on a person report take the hue of the report's header (the club): one class per
    // 15 degree step on the report card, the skin holds the colours of every step for both themes
    // (tahoe-accent-<n>). no hue (white, grey, black clubs, no club) -> the neutral class
    public static class ClubAccent
    {
        public const int Steps = 24;
        public const string Prefix = "tahoe-accent-";
        public const string Neutral = Prefix + "neutral";

        public static readonly IReadOnlyList<string> All = Build();

        public static string ClassFor(double? hue)
        {
            if (hue is not double h || double.IsNaN(h) || double.IsInfinity(h)) return Neutral;
            h = (h % 360 + 360) % 360;
            var n = (int)Math.Round(h / (360.0 / Steps), MidpointRounding.AwayFromZero) % Steps;
            return Prefix + n;
        }

        private static string[] Build()
        {
            var a = new string[Steps + 1];
            for (var i = 0; i < Steps; i++) a[i] = Prefix + i;
            a[Steps] = Neutral;
            return a;
        }
    }
}
