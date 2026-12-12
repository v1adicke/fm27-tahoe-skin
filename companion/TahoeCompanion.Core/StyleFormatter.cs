using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TahoeCompanion.Core
{
    public static class StyleFormatter
    {
        public static string Color(float r, float g, float b, float a)
        {
            static int B(float v) => Math.Clamp((int)Math.Round(v * 255), 0, 255);
            var hex = $"#{B(r):X2}{B(g):X2}{B(b):X2}";
            return a >= 0.995f ? hex : hex + " a=" + a.ToString("0.00", CultureInfo.InvariantCulture);
        }

        public static string Line(string typeName, string? name, IReadOnlyList<string> classes)
        {
            var sb = new StringBuilder(typeName);
            if (!string.IsNullOrEmpty(name)) sb.Append('#').Append(name);
            foreach (var c in classes) sb.Append('.').Append(c);
            return sb.ToString();
        }
    }

    public static class SelectorCandidate
    {
        private static readonly string[] Utility = { "align-", "margin-", "padding-", "flex-", "row-direction", "column-direction", "justify-", "width-", "height-", "content-", "base-template", "no_", "no-" };

        public static string Build(string typeName, string? name, IReadOnlyList<string> classes)
        {
            if (!string.IsNullOrEmpty(name)) return "#" + name;
            var sb = new StringBuilder(typeName);
            var used = 0;
            foreach (var c in classes)
            {
                var skip = false;
                foreach (var u in Utility)
                    if (c.StartsWith(u, StringComparison.Ordinal)) { skip = true; break; }
                if (skip) continue;
                sb.Append('.').Append(c);
                if (++used == 2) break;
            }
            return sb.ToString();
        }
    }
}
