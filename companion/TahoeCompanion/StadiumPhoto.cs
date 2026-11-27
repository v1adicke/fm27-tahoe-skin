using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    // club profile / club info: a stadium photo card (as on fm24's club profile) when a stadium pack is in the
    // graphics folder. the game shows no stadium pictures itself, so the companion reads the packs' config.xml
    // (once, on a background thread) and loads the photo into its own card:
    //  - sortitoutsi's stadium backgrounds map to graphics/pictures/stadium/<stadium id>/stadium (inside the
    //    ground) and .../background (from the air). the ui gives no stadium id, only the club's
    //    (Club.UniqueId), so a club -> stadium table is needed: team_map.txt next to the dll (the one the
    //    Comeback skin ships, "team stadium city flag" per line; personal use)
    //  - packs made with the stadium pack converter (Kojuro) are keyed by club already: stadium_<club id>
    //    mapped to graphics/pictures/continent/<club id>/icon
    // the card is the companion's: photo, the stadium's name and city over the top, capacity / surface /
    // condition / year built over the bottom (labels and values copied from the game's rows, which are then
    // hidden). club profile: right of the kits and key people; club info: at the top of the stadium section.
    // 55-club.uss lays it out. no photo = nothing changes
    internal static class StadiumPhoto
    {
        private const int CacheSize = 4;
        private static readonly string[] Facts = { "capacity-frame", "surface-frame", "stadium-condition-frame", "year-built-frame" };

        private static Dictionary<long, string> _inside = new Dictionary<long, string>();
        private static Dictionary<long, string> _aerial = new Dictionary<long, string>();
        private static Dictionary<long, string> _byClub = new Dictionary<long, string>();
        private static Dictionary<long, long> _stadiumOf = new Dictionary<long, long>();
        private static volatile int _indexState; // 0 not started, 1 reading, 2 ready
        private static float _next, _findAt;

        // the screen we're on
        private static VisualElement? _section, _details, _name, _rhs, _keyPeople, _card;
        private static SIText? _club;
        private static readonly Label[] Labels = new Label[4], Values = new Label[4];
        private static string? _shown;

        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        private static readonly List<string> Order = new List<string>();
        private static Texture2D? _shadeTop, _shadeBottom;
        private static readonly HashSet<long> Missing = new HashSet<long>();

        public static void Tick()
        {
            if (!Plugin.Settings.StadiumPhotos) return;
            var now = Time.realtimeSinceStartup;
            if (now < _next) return;
            _next = now + 0.5f;
            try { Run(now); }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"stadium photo: {ex.GetType().Name}: {ex.Message}");
                Forget(true);
                _next = now + 10f;
            }
        }

        private static void Run(float now)
        {
            if (!ThemeState.IsApple) { if (_card != null) Forget(true); return; }
            if (_indexState == 0) StartIndex();
            if (_card == null || _card.panel == null || _section == null || _section.panel == null)
            {
                Forget(_card != null);
                if (now < _findAt) return;
                _findAt = now + 1f;
                if (!Find()) return;
            }
            if (_indexState != 2) return;
            var key = Digits(_club?.text);
            if (key != _shown)
            {
                _shown = key;
                if (key.Length == 0 || !Show(long.Parse(key))) Tag(false);
            }
            if (_card!.style.display == DisplayStyle.Flex) Sync();
        }

        private static bool Find()
        {
            foreach (var root in Ui.PanelRoots())
            {
                var details = root.Q("MainTeamStadiumDetailsFrame", (string?)null);
                var section = details?.parent;
                if (section == null || details!.worldBound.width < 1f) continue;
                _section = section;
                _details = details;
                // club profile: the name row is #data_display-cell-standard-regular-3 and the page has a right
                // hand side (#RHS) for the card; club info: the 32 px name row, the card goes in the section
                _name = section.Q("data_display-cell-standard-regular-3", (string?)null);
                if (_name == null)
                    for (var i = 0; i < section.childCount; i++)
                        if (section[i].ClassListContains("height-32px")) { _name = section[i]; break; }
                _rhs = section.parent?.parent?.Q("RHS", (string?)null);
                _keyPeople = _rhs?.Q("KeyPeopleFrame", (string?)null);
                _card = BuildCard();
                if (_rhs != null)
                {
                    _card.AddToClassList("apple-stadium-card--side");
                    _rhs.Add(_card);
                }
                else
                {
                    _card.AddToClassList("apple-stadium-card--inline");
                    section.Insert(0, _card);
                }
                foreach (var t in Texts(_card)) (t as SIText ?? t.TryCast<SIText>())?.BindToData();
                _shown = null;
                return true;
            }
            return false;
        }

        private static VisualElement BuildCard()
        {
            var card = new VisualElement { name = "AppleStadiumCard", pickingMode = PickingMode.Ignore };
            card.AddToClassList("apple-stadium-card");
            card.style.display = DisplayStyle.None;
            card.Add(Plain("apple-stadium-shade-top", Shade(true)));
            card.Add(Plain("apple-stadium-shade-bottom", Shade(false)));
            var caption = Plain("apple-stadium-caption", null);
            caption.Add(Bound("Club.MainTeam.Stadium.Name", "apple-stadium-title"));
            caption.Add(Bound("Club.MainTeam.Stadium.City.Name", "apple-stadium-subtitle"));
            card.Add(caption);
            var strip = Plain("apple-stadium-strip", null);
            for (var i = 0; i < Facts.Length; i++)
            {
                var cell = Plain("apple-stadium-cell", null);
                if (i == 0) cell.AddToClassList("apple-stadium-cell--first");
                Labels[i] = new Label { pickingMode = PickingMode.Ignore };
                Labels[i].AddToClassList("apple-stadium-cell-label");
                Values[i] = new Label { pickingMode = PickingMode.Ignore };
                Values[i].AddToClassList("apple-stadium-cell-value");
                cell.Add(Labels[i]);
                cell.Add(Values[i]);
                strip.Add(cell);
            }
            card.Add(strip);
            _club = Bound("Club.UniqueId", "apple-stadium-key");
            _club.style.position = Position.Absolute;
            _club.style.opacity = 0f;
            card.Add(_club);
            return card;
        }

        private static VisualElement Plain(string cls, Texture2D? image)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.AddToClassList(cls);
            if (image != null) e.style.backgroundImage = new StyleBackground(image);
            return e;
        }

        private static SIText Bound(string path, string cls)
        {
            var t = new SIText { pickingMode = PickingMode.Ignore };
            var b = new BindingMethod<SIText>();
            b.m_kind = BindingMethodKind.Direct;
            b.m_direct = new DirectBinding { Path = new BindingPath(path), Nullable = true };
            t.TextBinding = b;
            t.AddToClassList(cls);
            return t;
        }

        private static bool Show(long club)
        {
            string? file = null;
            if (_stadiumOf.TryGetValue(club, out var stadium))
            {
                if (_inside.TryGetValue(stadium, out var a)) file = Resolve(a);
                if (file == null && _aerial.TryGetValue(stadium, out var b)) file = Resolve(b);
            }
            if (file == null && _byClub.TryGetValue(club, out var c)) file = Resolve(c);
            if (file == null)
            {
                if (Missing.Add(club)) Plugin.Logger.LogInfo($"stadium photo: none for club {club} (stadium {stadium})");
                return false;
            }
            if (!Cache.TryGetValue(file, out var tex))
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(file), true))
                {
                    UnityEngine.Object.Destroy(tex);
                    Plugin.Logger.LogWarning("stadium photo: can't read " + file);
                    return false;
                }
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                Cache[file] = tex;
                Order.Add(file);
                while (Order.Count > CacheSize)
                {
                    var old = Order[0];
                    Order.RemoveAt(0);
                    if (Cache.TryGetValue(old, out var o)) UnityEngine.Object.Destroy(o);
                    Cache.Remove(old);
                }
                Plugin.Logger.LogInfo($"stadium photo: {Path.GetFileName(Path.GetDirectoryName(file))}/{Path.GetFileName(file)} for club {club} ({tex.width}x{tex.height}, {sw.ElapsedMilliseconds} ms)");
            }
            _card!.style.backgroundImage = new StyleBackground(tex);
            Tag(true);
            Sync();
            return true;
        }

        // the card's facts follow the game's rows (hidden while the card shows); the side card is as tall as the
        // kits and key people next to it
        private static void Sync()
        {
            for (var i = 0; i < Facts.Length; i++)
            {
                var frame = _details?.Q(Facts[i], (string?)null);
                string? label = null, value = null;
                if (frame != null)
                    foreach (var t in Texts(frame))
                    {
                        if (string.IsNullOrEmpty(t.text)) continue;
                        if (label == null) label = t.text; else value = t.text;
                    }
                if (Labels[i] != null && Labels[i].text != (label ?? "")) Labels[i].text = label ?? "";
                if (Values[i] != null && Values[i].text != (value ?? "")) Values[i].text = value ?? "";
                Labels[i]?.parent?.EnableInClassList("apple-stadium-cell--empty", label == null);
            }
            if (_rhs != null && _keyPeople != null)
            {
                var h = Mathf.Max(220f, _keyPeople.layout.yMax);
                if (!float.IsNaN(h) && Mathf.Abs(_card!.resolvedStyle.height - h) > 1f) _card.style.height = h;
            }
        }

        private static List<TextElement> Texts(VisualElement root)
        {
            var o = new List<TextElement>();
            void Walk(VisualElement e)
            {
                var t = e.TryCast<TextElement>();
                if (t != null) o.Add(t);
                for (var i = 0; i < e.hierarchy.childCount; i++) Walk(e.hierarchy[i]);
            }
            Walk(root);
            return o;
        }

        private static void Tag(bool on)
        {
            if (_card != null) _card.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            _section?.EnableInClassList("apple-stadium-shown", on);
            _rhs?.EnableInClassList("apple-stadium-rhs", on);
        }

        // left the screen, or the skin isn't an apple one any more (then the card comes out of the tree)
        private static void Forget(bool remove)
        {
            if (remove)
            {
                Tag(false);
                _card?.RemoveFromHierarchy();
            }
            _section = _details = _name = _rhs = _keyPeople = _card = null;
            _club = null;
            _shown = null;
        }

        private static string Digits(string? s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var ch in s!) if (ch >= '0' && ch <= '9') sb.Append(ch);
            return sb.Length > 18 ? "" : sb.ToString();
        }

        private static string? Resolve(string stem)
        {
            foreach (var ext in new[] { ".jpg", ".jpeg", ".png" })
                if (File.Exists(stem + ext)) return stem + ext;
            return File.Exists(stem) ? stem : null;
        }

        // black, see-through to opaque: behind the name at the top and the facts at the bottom
        private static Texture2D Shade(bool top)
        {
            var t = top ? _shadeTop : _shadeBottom;
            if (t != null) return t;
            const int n = 64;
            t = new Texture2D(1, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
            for (var y = 0; y < n; y++)
            {
                // texture rows run bottom up; eased so the fade has no visible edge
                var f = (float)y / (n - 1);
                var k = top ? f : 1f - f;
                // the top one darker and longer: the name sits on the sky, often the brightest part
                t.SetPixel(0, y, new Color(0f, 0f, 0f, top ? 0.72f * Mathf.Pow(k, 1.6f) : 0.8f * k * k));
            }
            t.Apply();
            if (top) _shadeTop = t; else _shadeBottom = t;
            return t;
        }

        private static void StartIndex()
        {
            _indexState = 1;
            var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var root = Path.Combine(docs, "Sports Interactive", "Football Manager 27", "graphics");
            var here = Path.GetDirectoryName(typeof(StadiumPhoto).Assembly.Location) ?? "";
            var t = new Thread(() => Index(root, Path.Combine(here, "team_map.txt"))) { IsBackground = true, Name = "apple stadium index", Priority = System.Threading.ThreadPriority.BelowNormal };
            t.Start();
        }

        // config.xml at most two folders down (packs keep theirs at the top or one level in); only files whose
        // first records are stadium maps are read in full
        private static readonly Regex ByStadium = new Regex("from=\"([^\"]+)\"\\s+to=\"graphics/pictures/stadium/(\\d+)/(stadium|background)\"", RegexOptions.Compiled);
        private static readonly Regex ByClub = new Regex("from=\"(stadium_\\d+)\"\\s+to=\"graphics/pictures/continent/(\\d+)/icon\"", RegexOptions.Compiled);

        private static void Index(string root, string teamMap)
        {
            var inside = new Dictionary<long, string>();
            var aerial = new Dictionary<long, string>();
            var byClub = new Dictionary<long, string>();
            var stadiumOf = new Dictionary<long, long>();
            var files = 0;
            try
            {
                if (Directory.Exists(root))
                {
                    var configs = new List<string>();
                    foreach (var d1 in Directory.GetDirectories(root))
                    {
                        configs.Add(Path.Combine(d1, "config.xml"));
                        foreach (var d2 in Directory.GetDirectories(d1)) configs.Add(Path.Combine(d2, "config.xml"));
                    }
                    foreach (var cfg in configs)
                    {
                        if (!File.Exists(cfg) || !LooksLikeStadiums(cfg)) continue;
                        files++;
                        var dir = Path.GetDirectoryName(cfg)!;
                        var text = File.ReadAllText(cfg);
                        foreach (Match m in ByStadium.Matches(text))
                        {
                            if (!long.TryParse(m.Groups[2].Value, out var id)) continue;
                            var map = m.Groups[3].Value == "stadium" ? inside : aerial;
                            if (!map.ContainsKey(id)) map[id] = Stem(dir, m.Groups[1].Value);
                        }
                        foreach (Match m in ByClub.Matches(text))
                            if (long.TryParse(m.Groups[2].Value, out var id) && !byClub.ContainsKey(id)) byClub[id] = Stem(dir, m.Groups[1].Value);
                    }
                }
                if (File.Exists(teamMap))
                    foreach (var line in File.ReadLines(teamMap))
                    {
                        var p = line.Split(' ');
                        if (p.Length >= 2 && long.TryParse(p[0], out var team) && long.TryParse(p[1], out var stadium) && !stadiumOf.ContainsKey(team))
                            stadiumOf[team] = stadium;
                    }
                Plugin.Logger.LogInfo($"stadium photos: {inside.Count} inside, {aerial.Count} aerial, {byClub.Count} by club from {files} pack config(s); {stadiumOf.Count} clubs in {(File.Exists(teamMap) ? "team_map.txt" : "no team_map.txt (stadium id packs unused)")}");
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"stadium photos index: {ex.GetType().Name}: {ex.Message}");
            }
            _inside = inside;
            _aerial = aerial;
            _byClub = byClub;
            _stadiumOf = stadiumOf;
            _indexState = 2;
        }

        private static string Stem(string dir, string from) => Path.Combine(dir, from.Replace('/', Path.DirectorySeparatorChar));

        private static bool LooksLikeStadiums(string cfg)
        {
            using var f = File.OpenRead(cfg);
            var buf = new byte[8192];
            var n = f.Read(buf, 0, buf.Length);
            var head = System.Text.Encoding.UTF8.GetString(buf, 0, n);
            return head.Contains("pictures/stadium/") || head.Contains("from=\"stadium_");
        }
    }
}
