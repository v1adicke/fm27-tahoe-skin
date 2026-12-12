using System;
using System.IO;
using System.Text;
using TahoeCompanion.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    // describes the element under the mouse: names, classes and resolved style
    internal static class Inspector
    {
        public static VisualElement? UnderPointer(out VisualElement? root)
        {
            root = null;
            if (!Pointer.TryGetClientPosition(out var x, out var y, out var clientWidth))
                return null;
            foreach (var r in Ui.PanelRoots())
            {
                var panel = r.panel;
                if (panel == null) continue;
                var rootWidth = r.worldBound.width;
                var scale = rootWidth > 1f && clientWidth > 0 ? clientWidth / rootWidth : 1f;
                var picked = panel.Pick(new Vector2(x / scale, y / scale));
                if (picked != null)
                {
                    root = r;
                    return picked;
                }
            }
            return null;
        }

        public static string Describe(VisualElement e, int ancestors = 8)
        {
            var sb = new StringBuilder();
            var x = e;
            for (var depth = 0; x != null && depth <= ancestors; depth++, x = x.parent)
            {
                sb.Append(depth == 0 ? "> " : "  ".PadLeft(depth * 2) + "^ ");
                sb.AppendLine(StyleFormatter.Line(Ui.TypeName(x), x.name, Ui.Classes(x)));
                sb.Append(new string(' ', depth * 2 + 4)).AppendLine(Style(x));
            }
            return sb.ToString();
        }

        private static string Style(VisualElement e)
        {
            var s = e.resolvedStyle;
            var sb = new StringBuilder();
            var r = e.worldBound;
            sb.Append($"{r.width:0}x{r.height:0}@{r.x:0},{r.y:0} ");
            sb.Append("bg ").Append(Col(s.backgroundColor)).Append(' ');
            sb.Append("color ").Append(Col(s.color)).Append(' ');
            if (s.borderTopWidth > 0 || s.borderBottomWidth > 0 || s.borderLeftWidth > 0)
                sb.Append($"border {s.borderTopWidth:0.#}/{s.borderRightWidth:0.#}/{s.borderBottomWidth:0.#}/{s.borderLeftWidth:0.#} ").Append(Col(s.borderTopColor)).Append(' ')
                  .Append(s.borderBottomWidth > 0 && s.borderBottomColor != s.borderTopColor ? "bottom " + Col(s.borderBottomColor) + " " : "");
            if (s.borderTopLeftRadius > 0 || s.borderBottomRightRadius > 0)
                sb.Append($"radius {s.borderTopLeftRadius:0.#} ");
            sb.Append($"font {s.fontSize:0.#}px ");
            try
            {
                var fd = s.unityFontDefinition;
                var fa = fd.fontAsset;
                if (fa != null) sb.Append(fa.name).Append(' ');
                else if (fd.font != null) sb.Append(fd.font.name).Append(' ');
            }
            catch { }
            if (s.unityFontStyleAndWeight != FontStyle.Normal) sb.Append(s.unityFontStyleAndWeight).Append(' ');
            var inl = e.style.unityFontStyleAndWeight;
            if (inl.keyword == StyleKeyword.Undefined) sb.Append("(inline ").Append(inl.value).Append(") ");
            var ic = e.style.color;
            if (ic.keyword == StyleKeyword.Undefined) sb.Append("(inline color ").Append(Col(ic.value)).Append(") ");
            if (Math.Abs(s.letterSpacing) > 0.001f) sb.Append($"tracking {s.letterSpacing:0.##} ");
            if (s.opacity < 0.999f) sb.Append($"opacity {s.opacity:0.##} ");
            if (s.display == DisplayStyle.None) sb.Append("display:none ");
            if (s.visibility == Visibility.Hidden) sb.Append("hidden ");
            sb.Append($"pad {s.paddingTop:0}/{s.paddingRight:0}/{s.paddingBottom:0}/{s.paddingLeft:0}");
            if (e is TextElement te && !string.IsNullOrEmpty(te.text))
                sb.Append(" text \"").Append(te.text.Length > 80 ? te.text.Substring(0, 80) : te.text).Append('"');
            return sb.ToString();
        }

        private static string Col(Color c) => StyleFormatter.Color(c.r, c.g, c.b, c.a);

        public static string DumpPanel(VisualElement root, int maxLines = 20000)
        {
            var sb = new StringBuilder();
            var lines = 0;
            void Walk(VisualElement e, int depth)
            {
                if (lines++ >= maxLines || depth > 80) return;
                sb.Append(' ', depth * 2).Append(StyleFormatter.Line(Ui.TypeName(e), e.name, Ui.Classes(e)));
                var s = e.resolvedStyle;
                if (s.display == DisplayStyle.None) sb.Append("  [display:none]");
                sb.Append($"  {e.worldBound.width:0}x{e.worldBound.height:0}@{e.worldBound.x:0},{e.worldBound.y:0}").Append("  bg ").Append(Col(s.backgroundColor)).Append(" color ").Append(Col(s.color)).AppendLine();
                var n = e.hierarchy.childCount;
                for (var i = 0; i < n; i++) Walk(e.hierarchy[i], depth + 1);
            }
            Walk(root, 0);
            return sb.ToString();
        }

        // where style sheets are attached and what --colours-ui-base resolves to there
        public static string DumpSheets(int maxDepth = 60)
        {
            var sb = new StringBuilder();
            var prop = new CustomStyleProperty<Color>("--colours-ui-base");
            void Walk(VisualElement e, int depth, string path)
            {
                if (depth > maxDepth) return;
                var here = path + "/" + (string.IsNullOrEmpty(e.name) ? Ui.TypeName(e) : e.name);
                var set = e.styleSheets;
                if (set.count > 0)
                {
                    var names = new StringBuilder();
                    for (var i = 0; i < set.count; i++) names.Append(set[i]?.name).Append(", ");
                    var c = e.customStyle.TryGetValue(prop, out var col) ? Col(col) : "-";
                    sb.AppendLine($"{depth} {here}  ui-base={c}  [{names}]");
                }
                var n = e.hierarchy.childCount;
                for (var i = 0; i < n; i++) Walk(e.hierarchy[i], depth + 1, depth < 6 ? here : path);
            }
            foreach (var r in Ui.PanelRoots())
            {
                sb.AppendLine("== panel " + r.panel?.contextType + " " + r.worldBound.width + "x" + r.worldBound.height);
                Walk(r, 0, "");
            }
            return sb.ToString();
        }

        // big visible things that paint: fills, images, gradients. finds what tints a whole screen
        public static string BigPainters(float minShare = 0.2f, bool all = false)
        {
            var sb = new StringBuilder();
            foreach (var r in Ui.PanelRoots())
            {
                var full = r.worldBound.width * r.worldBound.height;
                if (full < 1) continue;
                void Walk(VisualElement e, string path)
                {
                    var s = e.resolvedStyle;
                    if (s.display == DisplayStyle.None || s.visibility == Visibility.Hidden || s.opacity < 0.01f) return;
                    var here = path + "/" + (string.IsNullOrEmpty(e.name) ? Ui.TypeName(e) : e.name);
                    var b = e.worldBound;
                    if (b.width * b.height >= full * minShare)
                    {
                        var type = Ui.TypeName(e);
                        var img = s.backgroundImage;
                        var hasImg = img.texture != null || img.sprite != null || img.renderTexture != null || img.vectorImage != null;
                        if (all || s.backgroundColor.a > 0.01f || hasImg || type == "SIGradient" || type == "SIImage" || type == "Image")
                            sb.AppendLine($"{b.width:0}x{b.height:0} at {b.x:0},{b.y:0} {type} bg {Col(s.backgroundColor)} img={hasImg} opacity {s.opacity:0.##} {string.Join(".", Ui.Classes(e))}\n    {here}");
                    }
                    var n = e.hierarchy.childCount;
                    for (var i = 0; i < n; i++) Walk(e.hierarchy[i], here);
                }
                Walk(r, "");
            }
            return sb.ToString();
        }

        // everything that paints under a point, picking or not (overlays often ignore picking)
        public static string StackAt(float sx, float sy)
        {
            var sb = new StringBuilder();
            foreach (var r in Ui.PanelRoots())
            {
                var scale = r.worldBound.width > 1f ? Screen.width / r.worldBound.width : 1f;
                var p = new Vector2(sx / scale, sy / scale);
                void Walk(VisualElement e, string path)
                {
                    var s = e.resolvedStyle;
                    if (s.display == DisplayStyle.None || s.visibility == Visibility.Hidden || s.opacity < 0.01f) return;
                    var here = path + "/" + (string.IsNullOrEmpty(e.name) ? Ui.TypeName(e) : e.name);
                    if (e.worldBound.Contains(p))
                    {
                        var border = s.borderTopWidth > 0 || s.borderLeftWidth > 0 || s.borderRightWidth > 0 || s.borderBottomWidth > 0;
                        var img = s.backgroundImage;
                        var hasImg = img.texture != null || img.sprite != null || img.renderTexture != null || img.vectorImage != null;
                        var type = Ui.TypeName(e);
                        var extra = Painting(e, s);
                        if (s.backgroundColor.a > 0.01f || (border && (s.borderTopColor.a > 0.01f || s.borderBottomColor.a > 0.01f || s.borderLeftColor.a > 0.01f)) || hasImg || type == "SIGradient" || type == "SIImage" || extra.Length > 0)
                            sb.AppendLine(StyleFormatter.Line(type, e.name, Ui.Classes(e)) + "\n    " + Style(e) + (hasImg ? " img" : "") + extra + "\n    " + here);
                    }
                    var n = e.hierarchy.childCount;
                    for (var i = 0; i < n; i++) Walk(e.hierarchy[i], here);
                }
                Walk(r, "");
            }
            return sb.ToString();
        }

        // what else an element paints besides fills: its own image (Image / SIImage), a material, vector content
        private static string Painting(VisualElement e, IResolvedStyle s)
        {
            var sb = new StringBuilder();
            try
            {
                var im = e.TryCast<Image>();
                if (im != null)
                {
                    var what = im.image != null ? $"{im.image.name} {im.image.width}x{im.image.height}"
                        : im.sprite != null ? "sprite " + im.sprite.name : im.vectorImage != null ? "vector" : "none";
                    sb.Append(" image=").Append(what).Append(" tint ").Append(Col(im.tintColor));
                }
                var m = s.unityMaterial.material;
                if (m != null) sb.Append(" material=").Append(m.name);
                if (e.generateVisualContent != null) sb.Append(" vector-content");
            }
            catch (System.Exception ex) { sb.Append(" (").Append(ex.GetType().Name).Append(')'); }
            return sb.ToString();
        }

        public static string DumpAllPanels()
        {
            var sb = new StringBuilder();
            foreach (var r in Ui.PanelRoots()) sb.AppendLine("== panel").Append(DumpPanel(r));
            return sb.ToString();
        }

        public static string Selector(VisualElement e) => SelectorCandidate.Build(Ui.TypeName(e), e.name, Ui.Classes(e));

        public static string OutputFolder()
        {
            var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var dir = Path.Combine(docs, "Sports Interactive", "Football Manager 27", "exports", "skin-inspector");
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static string WriteFile(string prefix, string text)
        {
            var path = Path.Combine(OutputFolder(), $"{prefix} {DateTime.Now:yyyy-MM-dd HH-mm-ss-fff}.txt");
            File.WriteAllText(path, text);
            return path;
        }
    }
}
