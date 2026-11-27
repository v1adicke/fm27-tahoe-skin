using System;
using System.Collections.Generic;
using System.Text;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    // "grad" remote command: every big SIGradient on screen with its name, classes, ancestors, the colours it
    // holds, direction, opacity and which hook last gave it a colour (raw, before any softening).
    // read only, for finding the layers the identity surfaces apply to
    internal static class GradDump
    {
        // last colour call per gradient: hook name and the raw arguments
        private static readonly Dictionary<IntPtr, string> Last = new Dictionary<IntPtr, string>();
        // off until the first "grad" command, so normal play doesn't format strings on every colour call
        public static bool Tracing;

        public static void Record(VisualElement e, string hook, string raw)
        {
            if (!Tracing) return;
            if (Last.Count > 4096) Last.Clear();
            Last[e.Pointer] = hook + " " + raw;
        }

        public static string C(Color c) => $"#{(int)(c.r * 255):X2}{(int)(c.g * 255):X2}{(int)(c.b * 255):X2}/{c.a:0.00}";

        public static string Dump(float minW, float minH)
        {
            Tracing = true;
            var sb = new StringBuilder();
            foreach (var root in Ui.PanelRoots())
                Walk(root, sb, minW, minH);
            return sb.ToString();
        }

        private static void Walk(VisualElement e, StringBuilder sb, float minW, float minH)
        {
            if (e.resolvedStyle.display == DisplayStyle.None) return;
            var g = e.TryCast<SIGradient>();
            if (g != null)
            {
                var b = e.worldBound;
                if (b.width >= minW && b.height >= minH)
                {
                    sb.Append($"{Inspector.Selector(e)}  {b.width:0}x{b.height:0}@{b.x:0},{b.y:0}\n");
                    sb.Append($"    start {C(g.m_startColour)}  end {C(g.m_endColour)}  dir {g.GradientDirection}  custom {g.m_useCustomStyles}  inverted {g.m_isGradientInverted}  opacity {e.resolvedStyle.opacity:0.00}\n");
                    var up = new List<string>();
                    var x = e.parent;
                    for (var i = 0; x != null && i < 6; i++, x = x.parent)
                        up.Add(Ui.TypeName(x) + (string.IsNullOrEmpty(x.name) ? "" : "#" + x.name) + (i < 2 ? "." + string.Join(".", Ui.Classes(x)) : ""));
                    sb.Append("    up " + string.Join(" < ", up) + "\n");
                    var src = IdentitySurfaces.SourceOf(e);
                    if (src != null) sb.Append("    " + src + "\n");
                    sb.Append("    last " + (Last.TryGetValue(e.Pointer, out var l) ? l : "(no hooked call seen)") + "\n");
                }
            }
            var h = e.hierarchy;
            for (var i = 0; i < h.childCount; i++) Walk(h[i], sb, minW, minH);
        }
    }
}
