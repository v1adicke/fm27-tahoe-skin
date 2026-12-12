using System;
using System.Text;
using SI.Bindable;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    // look at and change what a streamed list (tables, tile lists) is bound to. used to find out why the
    // profile's career stats tile shows one club: "listinfo x y" names the binding of the list under a point,
    // "listbind x y path" binds it to another path and binds it again
    internal static class ListBinding
    {
        // the list the element sits in, or the element itself
        public static StreamedListView? ListAt(VisualElement? e)
        {
            for (var i = 0; e != null && i < 40; i++, e = e.parent)
            {
                var list = e.TryCast<StreamedListView>();
                if (list != null) return list;
            }
            return null;
        }

        public static string Describe(StreamedListView list)
        {
            var sb = new StringBuilder();
            sb.Append(Inspector.Selector(list)).Append('\n');
            try
            {
                var b = list.m_binding;
                sb.Append("kind ").Append(b.Kind.ToString());
                if (b.Kind == BindingMethodKind.Direct)
                    sb.Append(" path \"").Append(b.Direct.Path.Path).Append("\" nullable ").Append(b.Direct.Nullable);
                else if (b.Kind == BindingMethodKind.VisualFunction)
                    sb.Append(" (a visual function)");
                sb.Append('\n');
            }
            catch (Exception ex) { sb.Append("binding: ").Append(ex.GetType().Name).Append(' ').Append(ex.Message).Append('\n'); }
            var obj = list.TryCast<StreamedObjectList>();
            if (obj != null) sb.Append("row param \"").Append(obj.RowParamName).Append("\"\n");
            try
            {
                var data = list.RequireSourceData();
                var col = data?.TryCast<Il2CppSystem.Collections.ICollection>();
                sb.Append("items ").Append(data == null ? "null" : col == null ? "?" : col.Count.ToString()).Append('\n');
            }
            catch (Exception ex) { sb.Append("items: ").Append(ex.GetType().Name).Append('\n'); }
            return sb.ToString();
        }

        // "rowsize x y n": the list's virtualised rows at a fixed height (tiny = every row rendered at once)
        public static string RowSize(StreamedListView list, float size)
        {
            var n = 0;
            void Walk(VisualElement e, int d)
            {
                var v = e.TryCast<SI.UI.VirtualisedList>();
                if (v != null) { v.FixedElementSize = size; n++; return; }
                if (d > 3) return;
                for (var i = 0; i < e.hierarchy.childCount; i++) Walk(e.hierarchy[i], d + 1);
            }
            Walk(list, 0);
            return $"{n} virtualised list(s) set to {size} px";
        }

        // "rows x y": the texts of every rendered row, top to bottom
        public static string Rows(StreamedListView list)
        {
            var rows = new System.Collections.Generic.List<(float Y, string Text)>();
            void Walk(VisualElement e)
            {
                if (e.ClassListContains("virtualised-list__item"))
                {
                    var sb = new StringBuilder();
                    void Texts(VisualElement x)
                    {
                        var te = x.TryCast<TextElement>();
                        if (te != null && !string.IsNullOrEmpty(te.text)) sb.Append(x.name).Append('=').Append(te.text).Append(" | ");
                        for (var i = 0; i < x.hierarchy.childCount; i++) Texts(x.hierarchy[i]);
                    }
                    Texts(e);
                    rows.Add((e.worldBound.y, sb.ToString()));
                    return;
                }
                for (var i = 0; i < e.hierarchy.childCount; i++) Walk(e.hierarchy[i]);
            }
            Walk(list);
            rows.Sort((a, b) => a.Y.CompareTo(b.Y));
            var o = new StringBuilder();
            foreach (var r in rows) o.Append(r.Y.ToString("0")).Append(": ").Append(r.Text).Append('\n');
            return o.Length == 0 ? "no rows" : o.ToString();
        }

        // "setlist x y 0,2,5": feed the list only these items of its current data
        public static string SetList(StreamedListView list, string indices)
        {
            var data = list.RequireSourceData();
            if (data == null) return "no data";
            var col = data.TryCast<Il2CppSystem.Collections.ICollection>();
            var count = col?.Count ?? -1;
            var picked = new Il2CppSystem.Collections.ArrayList();
            foreach (var part in indices.Split(','))
                if (int.TryParse(part, out var i) && i >= 0 && i < count) picked.Add(data[i]);
            list.SetList(picked.Cast<Il2CppSystem.Collections.IList>());
            return $"data had {count} items ({data.GetType().Name}, first {(count > 0 ? data[0]?.GetType().Name : "-")}), set {picked.Count}";
        }

        public static string Bind(StreamedListView list, string path)
        {
            var before = Describe(list);
            var b = new BindingMethod<StreamedListView>();
            var direct = new DirectBinding { Path = new BindingPath(path), Nullable = true };
            b.m_kind = BindingMethodKind.Direct;
            b.m_direct = direct;
            list.UnbindFromData();
            list.Binding = b;
            list.BindToData();
            return "before:\n" + before + "after:\n" + Describe(list);
        }
    }
}
