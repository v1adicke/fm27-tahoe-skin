using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    // commands from exports/skin-inspector/command.txt, one per line, so I can test without touching the mouse
    // coordinates are screen pixels (same as a screenshot)
    internal static class Remote
    {
        public static void Run(string text)
        {
            foreach (var raw in text.Split('\n'))
            {
                var parts = raw.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) continue;
                Plugin.Logger.LogInfo("command: " + raw.Trim());
                try { One(parts); }
                catch (Exception ex) { Plugin.Logger.LogWarning(raw.Trim() + " failed: " + ex.Message); }
            }
        }

        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        private static void One(string[] p)
        {
            string? file = null;
            switch (p[0])
            {
                case "sheets": file = Inspector.WriteFile("sheets", Inspector.DumpSheets()); break;
                case "cardframe": file = Inspector.WriteFile("cardframe", CardFrame.Fix()); break;
                case "big": file = Inspector.WriteFile("big", Inspector.BigPainters(0.2f, p.Length > 1 && p[1] == "all")); break;
                case "panels": file = Inspector.WriteFile("panels", Inspector.DumpAllPanels()); break;
                case "perf": Perf.Toggle(); break;
                case "attrprefs": file = Inspector.WriteFile("attrprefs", AttributeBands.Dump()); break;
                case "grad": file = Inspector.WriteFile("grad", GradDump.Dump(p.Length > 1 ? F(p[1]) : 120, p.Length > 2 ? F(p[2]) : 40)); break;
                case "clicklog": ClickLog.Toggle(); break;
                case "reload": ThemeState.ReloadSkin(); Plugin.Logger.LogInfo("skin reloaded"); break;
                case "fonttest": FontTest(string.Join(" ", p, 1, p.Length - 1)); break;
                case "shot":
                    file = Path.Combine(Inspector.OutputFolder(), (p.Length > 1 ? p[1] : "shot") + ".png");
                    ScreenCapture.CaptureScreenshot(file);
                    break;
                // "clickshot x y name f1,f2,..": click, then screenshots f1, f2 .. frames later (name-f1.png ...), to
                // catch what shows for a moment while a screen builds
                case "clickshot":
                    Click(F(p[1]), F(p[2]));
                    foreach (var f in p[4].Split(','))
                        if (int.TryParse(f, out var n)) Later.Add((Time.frameCount + n, Path.Combine(Inspector.OutputFolder(), $"{p[3]}-{n}.png")));
                    break;
                case "at":
                {
                    var e = Pick(F(p[1]), F(p[2]), out _, out _);
                    file = Inspector.WriteFile("at", e == null ? "nothing" : Inspector.Describe(e, 12));
                    break;
                }
                case "panel":
                {
                    Pick(F(p[1]), F(p[2]), out var root, out _);
                    if (root != null) file = Inspector.WriteFile("panel", Inspector.DumpPanel(root));
                    break;
                }
                case "click": Click(F(p[1]), F(p[2])); break;
                case "hover": Hover(F(p[1]), F(p[2])); break;
                case "scroll": Scroll(F(p[1]), F(p[2]), F(p[3])); break;
                case "type": Type(string.Join(" ", p, 1, p.Length - 1)); break;
                case "gallery":
                    if (p.Length > 1 && p[1] == "off") Gallery.Hide();
                    else Gallery.Show(p[1..]);
                    break;
                case "skin":
                    // "skin stock" is the game's own skin
                    ThemeState.Lattice?.SelectSkin(p[1] == "stock" ? "" : p[1]);
                    ThemeState.Lattice?.ApplySelectedSkin();
                    Plugin.Logger.LogInfo("skin -> " + p[1]);
                    break;
                case "textstyles": file = Inspector.WriteFile("textstyles", TextStyles.Dump()); break;
                case "unbold":
                {
                    var e = Pick(F(p[1]), F(p[2]), out _, out _);
                    if (e == null) break;
                    var inl = e.style.unityFontStyleAndWeight;
                    Plugin.Logger.LogInfo($"inline weight keyword={inl.keyword} value={inl.value} resolved={e.resolvedStyle.unityFontStyleAndWeight}");
                    e.style.unityFontStyleAndWeight = UnityEngine.FontStyle.Normal;
                    break;
                }
                case "stack": file = Inspector.WriteFile("stack", Inspector.StackAt(F(p[1]), F(p[2]))); break;
                case "texts": file = Inspector.WriteFile("texts", TextsAt(F(p[1]), F(p[2]))); break;
                case "inline": file = Inspector.WriteFile("inline", InlineDump(p[1])); break;
                case "listinfo":
                {
                    var list = ListBinding.ListAt(Pick(F(p[1]), F(p[2]), out _, out _));
                    file = Inspector.WriteFile("listinfo", list == null ? "no list there" : ListBinding.Describe(list));
                    break;
                }
                case "rowsize":
                {
                    var list = ListBinding.ListAt(Pick(F(p[1]), F(p[2]), out _, out _));
                    file = Inspector.WriteFile("listbind", list == null ? "no list there" : ListBinding.RowSize(list, F(p[3])));
                    break;
                }
                case "rows":
                {
                    var list = ListBinding.ListAt(Pick(F(p[1]), F(p[2]), out _, out _));
                    file = Inspector.WriteFile("rows", list == null ? "no list there" : ListBinding.Rows(list));
                    break;
                }
                case "setlist":
                {
                    var list = ListBinding.ListAt(Pick(F(p[1]), F(p[2]), out _, out _));
                    file = Inspector.WriteFile("listbind", list == null ? "no list there" : ListBinding.SetList(list, p[3]));
                    break;
                }
                case "listbind":
                {
                    var list = ListBinding.ListAt(Pick(F(p[1]), F(p[2]), out _, out _));
                    file = Inspector.WriteFile("listbind", list == null ? "no list there" : ListBinding.Bind(list, p[3]));
                    break;
                }
                case "refprops": file = Inspector.WriteFile("refprops", RefProps(p[1])); break;
                case "resultcard": Plugin.Logger.LogInfo("result card: " + ResultCard.Open()); break;
                // "probe x y path": a hidden text bound to path next to the element at x y; "probes" logs them all
                case "probe": Probe(Pick(F(p[1]), F(p[2]), out _, out _), p[3]); break;
                case "probes":
                    foreach (var (path, t) in Probes) Plugin.Logger.LogInfo($"probe {path} = \"{(t.panel == null ? "(gone)" : t.text)}\"");
                    break;
            }
            if (file != null) Plugin.Logger.LogInfo("-> " + file);
        }

        // every text element under a screen point, with its string and (for SIText) the case flag
        private static string TextsAt(float sx, float sy)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var r in Ui.PanelRoots())
            {
                var scale = r.worldBound.width > 1f ? Screen.width / r.worldBound.width : 1f;
                var pt = new Vector2(sx / scale, sy / scale);
                void Walk(VisualElement e)
                {
                    if (e.worldBound.Contains(pt))
                    {
                        var te = e.TryCast<TextElement>();
                        if (te != null && !string.IsNullOrEmpty(te.text))
                        {
                            var si = te.TryCast<SI.Bindable.SIText>();
                            sb.Append(Inspector.Selector(e)).Append(" case=").Append(si == null ? "-" : si.TextCase.ToString())
                              .Append(" text=\"").Append(te.text.Length > 120 ? te.text.Substring(0, 120) : te.text).Append("\"\n");
                        }
                    }
                    var n = e.hierarchy.childCount;
                    for (var i = 0; i < n; i++) Walk(e.hierarchy[i]);
                }
                Walk(r);
            }
            return sb.ToString();
        }

        // every property a data reference type knows (FM.UI.PersonReference, CareerStatsReference...): id, kind and
        // the name the binding paths use. read through reflection on the static *Internal helpers
        private static string RefProps(string typeName)
        {
            var sb = new System.Text.StringBuilder();
            Type? t = null;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                t = a.GetType("FM.UI." + typeName) ?? a.GetType("SI.Bindable." + typeName) ?? a.GetType(typeName);
                if (t != null) break;
            }
            if (t == null) return "no type " + typeName;
            var getProps = t.GetMethod("GetPropertiesInternal", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var getDesc = t.GetMethod("GetPropertyDescriptionInternal", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var getKind = t.GetMethod("GetPropertyTypeInternal", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (getProps == null || getDesc == null) return "no property helpers on " + t.FullName;
            var list = Activator.CreateInstance(getProps.GetParameters()[0].ParameterType)!;
            getProps.Invoke(null, new[] { list });
            var lt = list.GetType();
            var count = (int)lt.GetProperty("Count")!.GetValue(list)!;
            var item = lt.GetMethod("get_Item")!;
            sb.Append(t.FullName).Append(": ").Append(count).Append(" properties\n");
            for (var i = 0; i < count; i++)
            {
                var pid = item.Invoke(list, new object[] { i })!;
                var id = (uint)pid.GetType().GetProperty("ID")!.GetValue(pid)!;
                var desc = getDesc.Invoke(null, new object[] { id }) as string;
                var kind = getKind?.Invoke(null, new object[] { id })?.ToString();
                sb.Append(id).Append('\t').Append(kind).Append('\t').Append(desc).Append('\n');
            }
            return sb.ToString();
        }

        // the inline style sheet of a uxml template: every rule with its properties and values
        private static string InlineDump(string template)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var vta in Resources.FindObjectsOfTypeAll<VisualTreeAsset>())
            {
                if (vta == null || vta.name != template) continue;
                var sh = vta.inlineSheet;
                if (sh == null) { sb.Append("no inline sheet\n"); continue; }
                var rules = sh.rules;
                for (var r = 0; rules != null && r < rules.Length; r++)
                {
                    sb.Append("rule ").Append(r).Append('\n');
                    var props = rules[r].properties;
                    for (var i = 0; props != null && i < props.Length; i++)
                    {
                        var pr = props[i];
                        sb.Append("  ").Append(pr.name).Append(':');
                        var vals = pr.values;
                        for (var v = 0; vals != null && v < vals.Length; v++)
                        {
                            var h = vals[v];
                            sb.Append(' ').Append(h.valueType.ToString()).Append('[').Append(h.valueIndex).Append(']');
                            try
                            {
                                switch (h.valueType.ToString())
                                {
                                    case "Float": sb.Append('=').Append(sh.floats[h.valueIndex]); break;
                                    case "Dimension": sb.Append('=').Append(sh.dimensions[h.valueIndex].value).Append(sh.dimensions[h.valueIndex].unit.ToString()); break;
                                    case "Enum": case "String": case "Variable": sb.Append('=').Append(sh.strings[h.valueIndex]); break;
                                    case "Keyword": sb.Append('=').Append(h.valueIndex); break;
                                }
                            }
                            catch { sb.Append("=?"); }
                        }
                        sb.Append('\n');
                    }
                }
            }
            return sb.Length == 0 ? "template not loaded: " + template : sb.ToString();
        }

        private static void FontTest(string path)
        {
            var fa = UnityEngine.TextCore.Text.FontAsset.CreateFontAsset(path, 0, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
            Plugin.Logger.LogInfo($"fonttest {path}: asset={(fa == null ? "null" : fa.name)} face={fa?.faceInfo.familyName}/{fa?.faceInfo.styleName} source={(fa?.sourceFontFile == null ? "none" : fa.sourceFontFile.name)} exists={File.Exists(path)}");
        }

        // topmost panel first
        private static readonly System.Collections.Generic.List<(int Frame, string File)> Later = new System.Collections.Generic.List<(int, string)>();

        // every frame: the delayed screenshots of clickshot
        public static void Tick()
        {
            for (var i = Later.Count - 1; i >= 0; i--)
                if (Time.frameCount >= Later[i].Frame) { ScreenCapture.CaptureScreenshot(Later[i].File); Later.RemoveAt(i); }
        }

        private static readonly System.Collections.Generic.List<(string, SI.Bindable.SIText)> Probes = new System.Collections.Generic.List<(string, SI.Bindable.SIText)>();

        private static void Probe(VisualElement? at, string path)
        {
            var parent = at?.parent;
            if (parent == null) { Plugin.Logger.LogInfo("probe: nothing there"); return; }
            var t = new SI.Bindable.SIText();
            var b = new SI.Bindable.BindingMethod<SI.Bindable.SIText>();
            b.m_kind = SI.Bindable.BindingMethodKind.Direct;
            b.m_direct = new SI.Bindable.DirectBinding { Path = new SI.Bindable.BindingPath(path), Nullable = true };
            t.TextBinding = b;
            t.style.position = Position.Absolute;
            t.style.opacity = 0f;
            parent.Add(t);
            t.BindToData();
            Probes.Add((path, t));
            Plugin.Logger.LogInfo($"probe {path} under {Inspector.Selector(parent)} = \"{t.text}\"");
        }

        private static VisualElement? Pick(float sx, float sy, out VisualElement? root, out Vector2 pos)
        {
            root = null;
            pos = default;
            var roots = Ui.PanelRoots();
            for (var i = roots.Count - 1; i >= 0; i--)
            {
                var r = roots[i];
                if (r.panel == null) continue;
                var scale = r.worldBound.width > 1f ? Screen.width / r.worldBound.width : 1f;
                var p = new Vector2(sx / scale, sy / scale);
                var picked = r.panel.Pick(p);
                if (picked == null) continue;
                root = r;
                pos = p;
                return picked;
            }
            return null;
        }

        // sets the text of the focused text field (search boxes), like typing it
        private static void Type(string text)
        {
            foreach (var r in Ui.PanelRoots())
            {
                var f = r.panel?.focusController?.focusedElement?.TryCast<VisualElement>();
                if (f == null) continue;
                var tf = f.TryCast<TextField>();
                if (tf == null)
                {
                    var p = f.parent;
                    while (p != null && tf == null) { tf = p.TryCast<TextField>(); p = p.parent; }
                }
                if (tf == null) continue;
                tf.value = text;
                Plugin.Logger.LogInfo("typed into " + Inspector.Selector(tf));
                return;
            }
            Plugin.Logger.LogInfo("type: no focused text field");
        }

        // pointer move dispatched through the panel (no target), so the panel works out :hover itself
        private static void Hover(float sx, float sy)
        {
            var target = Pick(sx, sy, out var root, out var pos);
            if (target == null || root?.panel == null) { Plugin.Logger.LogInfo("hover: nothing there"); return; }
            Plugin.Logger.LogInfo("hover on " + Inspector.Selector(target));
            var ev = new Event { type = EventType.MouseMove, mousePosition = pos };
            var m = PointerMoveEvent.GetPooled(ev);
            root.panel.visualTree.SendEvent(m);
        }

        // wheel over a point: "scroll x y lines", positive scrolls down
        private static void Scroll(float sx, float sy, float lines)
        {
            var target = Pick(sx, sy, out var root, out var pos);
            if (target == null || root?.panel == null) { Plugin.Logger.LogInfo("scroll: nothing there"); return; }
            var ev = new Event { type = EventType.ScrollWheel, mousePosition = pos, delta = new Vector2(0, lines) };
            var w = WheelEvent.GetPooled(ev);
            w.target = target.Cast<IEventHandler>();
            target.SendEvent(w);
            Plugin.Logger.LogInfo("scroll on " + Inspector.Selector(target));
        }

        // a click in the middle of an element, as if the mouse did it
        public static void ClickElement(VisualElement e)
        {
            var root = e.panel?.visualTree;
            if (root == null) return;
            var scale = root.worldBound.width > 1f ? Screen.width / root.worldBound.width : 1f;
            var c = e.worldBound.center;
            Click(c.x * scale, c.y * scale);
        }

        private static void Click(float sx, float sy)
        {
            var target = Pick(sx, sy, out _, out var pos);
            if (target == null) { Plugin.Logger.LogInfo("click: nothing there"); return; }
            Plugin.Logger.LogInfo("click on " + Inspector.Selector(target));
            var handler = target.Cast<IEventHandler>();
            var ev = new Event { type = EventType.MouseMove, mousePosition = pos };
            var m = PointerMoveEvent.GetPooled(ev); m.target = handler; target.SendEvent(m);
            ev = new Event { type = EventType.MouseDown, mousePosition = pos, button = 0, clickCount = 1 };
            var d = PointerDownEvent.GetPooled(ev); d.target = handler; target.SendEvent(d);
            ev = new Event { type = EventType.MouseUp, mousePosition = pos, button = 0, clickCount = 1 };
            var u = PointerUpEvent.GetPooled(ev); u.target = handler; target.SendEvent(u);
        }
    }
}
