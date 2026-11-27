using System;
using HarmonyLib;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    // after an instant result FM27 jumps straight to the day's scores and the match itself is shown nowhere
    // (FM26 skins like Kojuro's put a result panel up). the game has such a panel: FixtureInfoDialog, the modal
    // it opens for a fixture (score, stadium, attendance, Key Events and Player Ratings tabs).
    // confirming Instant Result (the game's dialog sends the InstantResultEvent, ContinueManagerModule.
    // ProcessInstantResult) arms the card for three minutes; when the human team's last fixture changes while
    // armed, the match was just simulated and the dialog opens for it. states that only come with a watched match
    // (MatchLoading, StepOntoThePitch, WarmUp, TeamTalk, SecondHalf) disarm; a simulated one passes Match only.
    // both values come from bindings kept open in the game world (human.team.LastFixture, continue.State), so
    // the fixture handed to the panel is the game's own reference. (EndInstantResultProcessing is not reached
    // when the instant result goes through the team selection's "Proceed with simulate match?")
    // the dialog is then laid out like fm24's result panel: both tabs at once (key events and the stats under them
    // on the left, player ratings on the right, the tab buttons gone) and a stats block the dialog does not have
    // (shots, on target, possession, corners, xG from the fixture, with split bars). the class apple-result-card
    // on the panel scopes the layout in 52-match.uss
    internal static class ResultCard
    {
        private const string PanelName = "FixtureInfoDialog";
        // addressables key of its PanelID asset (ui-panelids bundle container); the PanelID is not loaded until
        // something opens it, so it is opened by reference
        private const string PanelGuid = "1fc54823c5bb26e44b7a992e23e2ccad";
        private const float ArmedFor = 180f;
        private static VisualElement? _scope;
        private static TypedValue? _last;
        private static string _lastSig = "", _lastType = "";
        // the game keeps only a pointer to the callbacks, the managed side has to keep them alive
        private static Bindings.ValueChangedCallback? _onFixture, _onState, _onDate, _onResult;
        private static string _date = "", _result = "";
        private static UnityEngine.AddressableAssets.AssetReferenceT<PanelID>? _panelRef;
        private static float _armedUntil, _openAt, _rebindAt, _decorateUntil, _barsAt;
        private static VisualElement? _card;
        private static TabGroup? _tabGroup;
        private static float _rebuildAt;
        private static int _rebuilds;
        private static readonly System.Collections.Generic.List<VisualElement> EventLists = new();
        // the bound texts stay hidden (the game gives xG as 1.284994840621095); the labels show them rounded
        private static readonly System.Collections.Generic.List<(TextElement Home, TextElement Away, Label HomeShown, Label AwayShown, VisualElement HomeFill, VisualElement AwayFill, bool Percent)> Bars = new();
        private static readonly (string Label, string Home, string Away)[] Stats =
        {
            ("Shots", "Fixture.HomeShots", "Fixture.AwayShots"),
            ("On Target", "Fixture.HomeShotsOnTarget", "Fixture.AwayShotsOnTarget"),
            ("Possession", "Fixture.HomePossession", "Fixture.AwayPossession"),
            ("Corners", "Fixture.HomeCorners", "Fixture.AwayCorners"),
            ("xG", "Fixture.HomeExpectedGoals", "Fixture.AwayExpectedGoals"),
        };
        private static Bindings.Key _fixtureKey, _dateKey, _resultKey;

        public static void Apply(Harmony harmony)
        {
            Hooks.Patch(harmony, AccessTools.Method(typeof(FM.UI.ContinueManagerModule), "ProcessInstantResult"),
                prefix: new HarmonyMethod(typeof(ResultCard), nameof(Armed)));
        }

        private static void Armed()
        {
            if (!ThemeState.IsApple || !Plugin.Settings.ResultCard) return;
            _armedUntil = Time.realtimeSinceStartup + ArmedFor;
            Plugin.Logger.LogInfo("result card: instant result pressed, waiting for the result");
        }

        public static void Tick()
        {
            if (!Plugin.Settings.ResultCard) return;
            try
            {
                if (_scope == null || _scope.panel == null) Watch();
                // while armed the fixture binding is renewed now and then, in case the game does not announce
                // the new last fixture (a fresh binding reports the current value at once)
                var now = Time.realtimeSinceStartup;
                if (_scope != null && now < _armedUntil && now >= _rebindAt)
                {
                    _rebindAt = now + 3f;
                    BindingUtils.UnbindIfValid(ref _fixtureKey, _onFixture);
                    BindingUtils.UnbindIfValid(ref _dateKey, _onDate);
                    BindingUtils.UnbindIfValid(ref _resultKey, _onResult);
                    var fixture = new BindingPath("human.team.LastFixture");
                    _fixtureKey = BindingUtils.BindWithinScopeIfValid(_scope, ref fixture, _scope, _onFixture);
                    var date = new BindingPath("human.team.LastFixture.FixtureDate");
                    _dateKey = BindingUtils.BindWithinScopeIfValid(_scope, ref date, _scope, _onDate);
                    var result = new BindingPath("human.team.LastFixture.Result");
                    _resultKey = BindingUtils.BindWithinScopeIfValid(_scope, ref result, _scope, _onResult);
                }
                if (_openAt > 0f && Time.realtimeSinceStartup >= _openAt)
                {
                    _openAt = 0f;
                    Plugin.Logger.LogInfo("result card: " + Open());
                }
                if (_decorateUntil > 0f)
                {
                    if (Time.realtimeSinceStartup > _decorateUntil) { _decorateUntil = 0f; Plugin.Logger.LogWarning("result card: dialog not found to lay out"); }
                    else if (Decorate()) _decorateUntil = 0f;
                }
                if (_rebuildAt > 0f && Time.realtimeSinceStartup >= _rebuildAt)
                {
                    // twice: the sheet takes a few frames to reach its width, the first pass can come early
                    _rebuildAt = --_rebuilds > 0 ? Time.realtimeSinceStartup + 0.8f : 0f;
                    // the event lists bound again: their rows are built anew at the sheet's width
                    if (_card != null && _card.panel != null)
                        foreach (var list in EventLists)
                        {
                            var sl = list.TryCast<StreamedListView>();
                            if (sl == null) continue;
                            sl.UnbindFromData();
                            sl.BindToData();
                        }
                }
                if (_card != null && _card.panel != null && Time.realtimeSinceStartup >= _barsAt)
                {
                    _barsAt = Time.realtimeSinceStartup + 0.25f;
                    UpdateBars();
                }
            }
            catch (Exception ex)
            {
                _openAt = 0f;
                Plugin.Logger.LogWarning($"result card: {ex.GetType().Name}: {ex.Message}");
            }
        }

        // the bindings live in the game world (the panel root with the top bar); new ones after a load
        private static void Watch()
        {
            VisualElement? scope = null;
            foreach (var root in Ui.PanelRoots())
                if (root.Q("NonDiegeticContainer", (string?)null) != null) { scope = root; break; }
            if (scope == null) return;
            _scope = scope;
            _last = null;
            _lastSig = "";
            _armedUntil = 0f;
            _onFixture ??= (Action<Bindings.Key, TypedValue>)OnFixture;
            _onState ??= (Action<Bindings.Key, TypedValue>)OnState;
            _onDate ??= (Action<Bindings.Key, TypedValue>)((k, v) => { _date = Sig(v); Changed(); });
            _onResult ??= (Action<Bindings.Key, TypedValue>)((k, v) => { _result = Sig(v); Changed(); });
            _date = _result = "";
            var fixture = new BindingPath("human.team.LastFixture");
            _fixtureKey = BindingUtils.BindWithinScopeIfValid(scope, ref fixture, scope, _onFixture);
            var state = new BindingPath("continue.State");
            BindingUtils.BindWithinScopeIfValid(scope, ref state, scope, _onState);
            // a fixture reference prints as its type name; its date and score tell one match from the next
            var date = new BindingPath("human.team.LastFixture.FixtureDate");
            _dateKey = BindingUtils.BindWithinScopeIfValid(scope, ref date, scope, _onDate);
            var result = new BindingPath("human.team.LastFixture.Result");
            _resultKey = BindingUtils.BindWithinScopeIfValid(scope, ref result, scope, _onResult);
        }

        private static string Sig(TypedValue? v)
        {
            try { return v == null || v.IsNull ? "" : v.AsString() ?? ""; }
            catch (Exception) { return ""; }
        }

        private static void OnFixture(Bindings.Key key, TypedValue value)
        {
            _last = value;
            try { _lastType = value == null || value.IsNull ? "null" : value.DataType?.Name ?? "?"; }
            catch (Exception) { _lastType = "?"; }
        }

        private static void Changed()
        {
            var sig = _date + " " + _result;
            if (_date.Length == 0 || _result.Length == 0 || sig == _lastSig) return;
            var first = _lastSig.Length == 0;
            _lastSig = sig;
            if (first) return;
            var now = Time.realtimeSinceStartup;
            Plugin.Logger.LogInfo($"result card: last fixture is now {sig}" + (now < _armedUntil ? ", opening" : ""));
            if (now >= _armedUntil) return;
            _armedUntil = 0f;
            // the game first moves to the day's scores; the dialog goes on top of that page
            _openAt = now + 1.0f;
        }

        private static void OnState(Bindings.Key key, TypedValue value)
        {
            if (_armedUntil <= 0f) return;
            var s = Sig(value);
            Plugin.Logger.LogInfo("result card: continue state " + s);
            // a simulated match passes through Match too; these only come when the match is watched
            if (s is "MatchLoading" or "StepOntoThePitch" or "WarmUp" or "TeamTalk" or "SecondHalf")
            {
                _armedUntil = 0f;
                Plugin.Logger.LogInfo("result card: going into the match (" + s + "), no card");
            }
        }

        // "resultcard": the dialog for the last fixture now, to look at it without playing a match
        public static string Open()
        {
            if (_last == null || _last.IsNull || !_last.IsAlive) return $"no last fixture ({_lastType})";
            var pm = ManualSingleton<PanelManager>.Instance;
            if (pm == null) return "no panel manager";
            _panelRef ??= new UnityEngine.AddressableAssets.AssetReferenceT<PanelID>(PanelGuid);
            pm.Open(_panelRef, "fixture", _last, null, null, RebindMethod.None);
            _decorateUntil = Time.realtimeSinceStartup + 6f;
            return "opened " + PanelName + " for " + (_lastSig.Length > 0 ? _lastSig : "?") + " (" + _lastType + ")";
        }

        // once the dialog is built: both tabs shown and bound, the stats block under the key events
        private static bool Decorate()
        {
            VisualElement? panel = null;
            foreach (var root in Ui.PanelRoots())
            {
                panel = root.Q(PanelName, (string?)null);
                if (panel != null) break;
            }
            var after = panel?.Q("AfterMatchVisible", (string?)null);
            var tabs = after?.Q("TabsContent", (string?)null);
            if (panel == null || tabs == null) return false;
            var sw = tabs.TryCast<SI.UI.SwitchElement>();
            if (sw == null) return false;
            sw.SetAllVisible();
            for (var p = tabs.parent; p != null && p != after; p = p.parent)
            {
                var tg = p.TryCast<TabGroup>();
                if (tg == null) continue;
                tg.KeepVisitedTabsBound = true;
                tg.BindTabContent(0);
                tg.BindTabContent(1);
                _tabGroup = tg;
                break;
            }
            panel.AddToClassList("apple-result-card");
            // the tab buttons go (the group shows them again inline, so not from the style sheet)
            var buttons = after!.Q("TabButtons", (string?)null);
            if (buttons != null) buttons.style.display = DisplayStyle.None;
            var events = tabs.Q("KeyEvents", (string?)null);
            EventLists.Clear();
            if (events != null) events.Query(null, "streamed-list-view").ForEach((Action<VisualElement>)(e => EventLists.Add(e)));
            if (events != null && events.Q("AppleResultStats", (string?)null) == null)
            {
                events.Insert(0, Section("Key Events"));
                events.Add(StatsBlock());
            }
            var ratings = tabs.Q("PlayerRatings", (string?)null);
            if (ratings != null && ratings.Q(null, "apple-result-section") == null) ratings.Insert(0, Section("Player Ratings"));
            _card = panel;
            // the event rows were built while the list was still narrow (names cut, minutes gone); built again
            // once the sheet has its width
            _rebuildAt = Time.realtimeSinceStartup + 0.4f;
            _rebuilds = 2;
            Plugin.Logger.LogInfo($"result card: laid out (both tabs, stats, {EventLists.Count} event lists)");
            return true;
        }

        private static VisualElement StatsBlock()
        {
            Bars.Clear();
            var box = new VisualElement { name = "AppleResultStats" };
            box.AddToClassList("apple-result-stats");
            box.Add(Section("Match Stats"));
            var texts = new System.Collections.Generic.List<SIText>();
            foreach (var (label, home, away) in Stats)
            {
                var row = new VisualElement();
                row.AddToClassList("apple-result-stat");
                var top = new VisualElement();
                top.AddToClassList("apple-result-stat-top");
                var h = Bound(home, "apple-result-stat-raw");
                var a = Bound(away, "apple-result-stat-raw");
                var hs = new Label("") { pickingMode = PickingMode.Ignore };
                hs.AddToClassList("apple-result-stat-value");
                var aws = new Label("") { pickingMode = PickingMode.Ignore };
                aws.AddToClassList("apple-result-stat-value");
                aws.AddToClassList("apple-result-stat-value--away");
                var l = new Label(label);
                l.AddToClassList("apple-result-stat-label");
                top.Add(h);
                top.Add(a);
                top.Add(hs);
                top.Add(l);
                top.Add(aws);
                var bar = new VisualElement();
                bar.AddToClassList("apple-result-stat-bar");
                var hf = new VisualElement();
                hf.AddToClassList("apple-result-stat-fill");
                hf.AddToClassList("apple-result-stat-fill--home");
                var af = new VisualElement();
                af.AddToClassList("apple-result-stat-fill");
                af.AddToClassList("apple-result-stat-fill--away");
                bar.Add(hf);
                bar.Add(af);
                row.Add(top);
                row.Add(bar);
                box.Add(row);
                texts.Add(h);
                texts.Add(a);
                Bars.Add((h, a, hs, aws, hf, af, label == "Possession"));
            }
            // bound once they hang in the dialog (the fixture is the panel's parameter)
            box.RegisterCallback<AttachToPanelEvent>((EventCallback<AttachToPanelEvent>)(_ =>
            {
                foreach (var t in texts) t.BindToData();
            }));
            return box;
        }

        private static Label Section(string text)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("apple-result-section");
            return l;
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

        // each bar split by the two values (possession 55 / 45, shots 12 / 4); nothing yet = an even grey track
        private static void UpdateBars()
        {
            // the event lists stand 130-160 px tall whatever they hold and the row of the two columns with them;
            // the row is capped at the longer list's rows (21 px each). counted from the data: a virtualised
            // list only draws the rows that fit, so its drawn height can't be the measure
            VisualElement? row = null;
            var most = 0;
            foreach (var list in EventLists)
            {
                var data = list.TryCast<StreamedListView>()?.RequireSourceData();
                var n = data?.TryCast<Il2CppSystem.Collections.ICollection>()?.Count ?? 0;
                most = Math.Max(most, n);
                row ??= list.parent?.parent;
            }
            if (row != null) row.style.maxHeight = Math.Max(most, 1) * 21f;
            foreach (var (home, away, hs, aws, hf, af, percent) in Bars)
            {
                var h = Number(home.text);
                var a = Number(away.text);
                hs.text = Shown(home.text, h, percent);
                aws.text = Shown(away.text, a, percent);
                var share = h + a > 0f ? h / (h + a) : 0.5f;
                hf.style.flexGrow = Math.Max(0.0001f, share);
                af.style.flexGrow = Math.Max(0.0001f, 1f - share);
                hf.EnableInClassList("apple-result-stat-fill--lead", h > a);
                af.EnableInClassList("apple-result-stat-fill--lead", a > h);
            }
        }

        // whole numbers as they are, fractions to two places, possession with a percent sign
        private static string Shown(string? raw, float v, bool percent)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var whole = Math.Abs(v - Math.Round(v)) < 0.0001f;
            var t = whole ? ((int)Math.Round(v)).ToString() : v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            return percent ? t + "%" : t;
        }

        private static float Number(string? text)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            var sb = new System.Text.StringBuilder();
            foreach (var ch in text!)
                if (char.IsDigit(ch) || ch == '.' || ch == ',') sb.Append(ch == ',' ? '.' : ch);
            return float.TryParse(sb.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0f;
        }
    }
}
