using System;
using System.Collections.Generic;
using HarmonyLib;
using SI.Bindable;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    // player profile, career stats tile: its club list is fed by a visual function that returns only the current
    // season, so the tile showed one club whatever its size. the full history is Player.CareerStatsPerSeason (the
    // career page's table), one row per season with the same fields the tile's rows read (stat.SeasonYear,
    // stat.Team.Club, stat.Appearances, stat.Goals). when the tile's list binds it is noted, and on the next frame
    // (outside the game's binding pass) it is unbound, given that path and bound again, with 26 px rows. switching
    // the path before the first bind gave one row: the list sets itself up from the function on its first bind.
    // only lists under the CareerStats grid element with the row parameter "stat" are touched
    internal static class CareerList
    {
        private const string Path = "Player.CareerStatsPerSeason";
        private const float RowHeight = 26f;
        private static readonly List<StreamedListView> Queue = new List<StreamedListView>();
        public static int Switched;

        public static void Apply(Harmony harmony)
        {
            Hooks.Patch(harmony, AccessTools.Method(typeof(StreamedListView), nameof(StreamedListView.BindToData)),
                postfix: new HarmonyMethod(typeof(CareerList), nameof(Postfix)));
        }

        private static void Postfix(StreamedListView __instance)
        {
            if (!ThemeState.IsApple) return;
            try
            {
                if (__instance.m_binding.Kind != BindingMethodKind.VisualFunction) return;
                var obj = __instance.TryCast<StreamedObjectList>();
                if (obj == null || obj.RowParamName != "stat" || !InCareerTile(__instance)) return;
                // hidden until the merged rows are written: the 1 px collect pass stacks every season's texts in
                // one spot and the rows show one season's numbers before the sums go in
                __instance.style.opacity = 0f;
                Queue.Add(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"career stats tile: {ex.GetType().Name}: {ex.Message}");
            }
        }

        // per club, not per season: after the rebind every season row is rendered at once (1 px rows), read (year,
        // club, apps, goals), and runs of seasons at the same club merged. the list then gets one item per club
        // (the newest season of each run, so the badge and name are the game's) and the rows get the run's years
        // and summed apps / goals; written again whenever a row is rebuilt (scrolling recycles rows)
        private enum Phase { Collect, Apply, Keep }
        private sealed class Group { public string Rep = "", Years = "", Apps = "", Goals = ""; public int First; }
        private static StreamedListView? _list;
        private static Phase _phase;
        private static float _at;
        private static int _tries;
        private static readonly Dictionary<string, Group> ByRep = new Dictionary<string, Group>();
        private static readonly HashSet<string> Written = new HashSet<string>();

        public static void Tick()
        {
            var now = UnityEngine.Time.realtimeSinceStartup;
            if (Queue.Count > 0)
            {
                var lists = Queue.ToArray();
                Queue.Clear();
                foreach (var list in lists)
                {
                    try
                    {
                        if (list == null) continue;
                        if (list.panel == null || list.m_binding.Kind != BindingMethodKind.VisualFunction) { Show(list); continue; }
                        var nb = new BindingMethod<StreamedListView>();
                        nb.m_kind = BindingMethodKind.Direct;
                        nb.m_direct = new DirectBinding { Path = new BindingPath(Path), Nullable = true };
                        list.UnbindFromData();
                        list.Binding = nb;
                        list.BindToData();
                        SetRowHeight(list, 1f);
                        _list = list;
                        _phase = Phase.Collect;
                        _at = now + 0.6f;
                        _tries = 0;
                        if (Switched++ == 0) Plugin.Logger.LogInfo("career stats tile: club list bound to " + Path);
                    }
                    catch (Exception ex)
                    {
                        Plugin.Logger.LogWarning($"career stats tile rebind: {ex.GetType().Name}: {ex.Message}");
                        Show(list);
                    }
                }
            }
            if (_list == null || now < _at) return;
            if (_list.panel == null) { _list = null; return; }
            try
            {
                switch (_phase)
                {
                    case Phase.Collect: Collect(now); break;
                    case Phase.Apply:
                    {
                        // the rows rebuild after SetList and once more after the row height change, and a rebuilt
                        // row shows its season again: shown only after a pass with every row merged and nothing
                        // left to write
                        var (all, wrote) = Apply();
                        if ((!all || wrote > 0) && _tries++ < 20) { _at = now + 0.05f; break; }
                        Show(_list);
                        _phase = Phase.Keep;
                        _at = now + 0.4f;
                        break;
                    }
                    case Phase.Keep:
                        Apply();
                        _at = now + 0.4f;
                        break;
                }
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"career stats tile by club: {ex.GetType().Name}: {ex.Message}");
                SetRowHeight(_list, RowHeight);
                Show(_list);
                _list = null;
            }
        }

        private static void Collect(float now)
        {
            var list = _list!;
            var rows = Rows(list);
            var data = list.RequireSourceData();
            var count = data?.TryCast<Il2CppSystem.Collections.ICollection>()?.Count ?? 0;
            if ((rows.Count == 0 || rows.Count < count) && _tries++ < 6) { _at = now + 0.4f; return; }
            ByRep.Clear();
            Written.Clear();
            var groups = new List<Group>();
            var years = new List<string>();
            int apps = 0, goals = 0; bool anyGoals = false;
            string? club = null;
            void Close(int i)
            {
                if (club == null || years.Count == 0) return;
                var g = groups[groups.Count - 1];
                g.Years = years.Count == 1 ? years[0].Replace('-', '\u2013') : Range(years[years.Count - 1], years[0]);
                g.Apps = apps.ToString();
                g.Goals = anyGoals ? goals.ToString() : "-";
            }
            for (var i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                if (r.Club != club)
                {
                    Close(i);
                    club = r.Club;
                    years.Clear(); apps = 0; goals = 0; anyGoals = false;
                    groups.Add(new Group { Rep = r.Year + "|" + r.Club, First = i });
                }
                years.Add(r.Year);
                if (int.TryParse(r.Apps, out var a)) apps += a;
                if (int.TryParse(r.Goals, out var gl)) { goals += gl; anyGoals = true; }
            }
            Close(rows.Count);
            foreach (var g in groups) ByRep[g.Rep] = g;
            var picked = new Il2CppSystem.Collections.ArrayList();
            foreach (var g in groups) if (g.First < count) picked.Add(data![g.First]);
            if (groups.Count < rows.Count) list.SetList(picked.Cast<Il2CppSystem.Collections.IList>());
            SetRowHeight(list, RowHeight);
            _phase = Phase.Apply;
            _tries = 0;
            _at = now + 0.05f;
            Plugin.Logger.LogInfo($"career stats tile: {rows.Count} seasons -> {groups.Count} clubs");
        }

        // "24-25" and "26-27" -> "24-27"; anything else keeps the newest
        private static string Range(string oldest, string newest)
        {
            var a = oldest.Split('-', '/');
            var b = newest.Split('-', '/');
            return a.Length == 2 && b.Length == 2 ? a[0] + "\u2013" + b[1] : newest;
        }

        private static void Show(VisualElement? list)
        {
            if (list != null) list.style.opacity = StyleKeyword.Null;
        }

        // writes the club rows that still show a season (keyed by season and club: a mid-season move gives two
        // rows with the same season). all: every rendered row shows its club's run; wrote: rows written now
        private static (bool All, int Wrote) Apply()
        {
            var all = true;
            var wrote = 0;
            foreach (var row in RowElements(_list!))
            {
                var year = Text(row, "SeasonYear", "YearText");
                var club = Text(row, "Club", "ClubName")?.text;
                if (year == null || club == null) continue;
                if (Written.Contains(year.text + "|" + club)) continue;
                if (!ByRep.TryGetValue(year.text + "|" + club, out var g)) { all = false; continue; }
                year.text = g.Years;
                Written.Add(g.Years + "|" + club);
                wrote++;
                var apps = Text(row, "Apps", null);
                if (apps != null) apps.text = g.Apps;
                var goals = Text(row, "Goals", null);
                if (goals != null) goals.text = g.Goals;
            }
            return (all, wrote);
        }

        private struct Row { public string Year, Club, Apps, Goals; }

        private static List<Row> Rows(VisualElement list)
        {
            var o = new List<Row>();
            foreach (var row in RowElements(list))
            {
                var y = Text(row, "SeasonYear", "YearText")?.text;
                var c = Text(row, "Club", "ClubName")?.text;
                if (string.IsNullOrEmpty(y) || string.IsNullOrEmpty(c)) continue;
                o.Add(new Row { Year = y!, Club = c!, Apps = Text(row, "Apps", null)?.text ?? "", Goals = Text(row, "Goals", null)?.text ?? "" });
            }
            return o;
        }

        // the rendered rows, top to bottom
        private static List<VisualElement> RowElements(VisualElement list)
        {
            var rows = new List<VisualElement>();
            void Walk(VisualElement e)
            {
                if (e.ClassListContains("virtualised-list__item")) { if (e.resolvedStyle.display != DisplayStyle.None) rows.Add(e); return; }
                for (var i = 0; i < e.hierarchy.childCount; i++) Walk(e.hierarchy[i]);
            }
            Walk(list);
            rows.Sort((a, b) => a.worldBound.y.CompareTo(b.worldBound.y));
            return rows;
        }

        // the first text under the cell with this name (or the text element itself with the other name)
        private static TextElement? Text(VisualElement row, string cell, string? alt)
        {
            TextElement? found = null;
            void Walk(VisualElement e, bool inCell)
            {
                if (found != null) return;
                var here = inCell || e.name == cell || (alt != null && e.name == alt);
                if (here)
                {
                    var te = e.TryCast<TextElement>();
                    if (te != null && !string.IsNullOrEmpty(te.text)) { found = te; return; }
                }
                for (var i = 0; i < e.hierarchy.childCount; i++) Walk(e.hierarchy[i], here);
            }
            Walk(row, false);
            return found;
        }

        // the list's rows come at the stock 37 px whatever the cells are; its virtualised list takes a fixed size
        private static void SetRowHeight(VisualElement e, float size, int depth = 0)
        {
            var v = e.TryCast<SI.UI.VirtualisedList>();
            if (v != null) { v.FixedElementSize = size; return; }
            if (depth > 3) return;
            var n = e.hierarchy.childCount;
            for (var i = 0; i < n; i++) SetRowHeight(e.hierarchy[i], size, depth + 1);
        }

        private static bool InCareerTile(VisualElement e)
        {
            var p = e.parent;
            for (var i = 0; p != null && i < 30; i++, p = p.parent)
                if (p.name == "CareerStats") return true;
            return false;
        }
    }
}
