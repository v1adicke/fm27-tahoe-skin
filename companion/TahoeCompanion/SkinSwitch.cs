using System;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    // switching skins in the preferences without a restart: everything the companion recoloured from code
    // (link colours inside texts, colours bound through SIStyleSetter, mixed case nav titles) stays as the
    // old skin had it. a moment after the switch the screens on show are walked once: texts are put back to
    // the game's colours and set again (the link hook maps them for the new theme), style setters bind again
    // (their colour setters run through the maps), and nav titles get their case back. the game itself also
    // keeps some old text sizes (labels wrap letter by letter), so a short notice asks for a restart
    internal static class SkinSwitch
    {
        private static bool _subscribed, _known, _wasApple, _wasLight;
        private static string? _wasId;
        private static float _runAt = -1f;

        public static void Tick()
        {
            if (!_subscribed && ThemeState.Ready)
            {
                ThemeState.Changed += OnChanged;
                _subscribed = true;
                Remember();
            }
            RestartNotice.Tick();
            if (_runAt < 0f || Time.realtimeSinceStartup < _runAt) return;
            _runAt = -1f;
            try { Refresh(); }
            catch (Exception ex) { Plugin.Logger.LogWarning($"skin switch refresh: {ex.GetType().Name}: {ex.Message}"); }
        }

        private static void Remember()
        {
            _known = true;
            _wasId = ThemeState.SkinId;
            _wasApple = ThemeState.IsApple;
            _wasLight = ThemeState.IsLight;
        }

        private static void OnChanged()
        {
            if (!_known) { Remember(); return; }
            var same = string.Equals(_wasId, ThemeState.SkinId, StringComparison.OrdinalIgnoreCase);
            var ours = _wasApple || ThemeState.IsApple;
            var leftLight = _wasLight && !ThemeState.IsLight;
            var leftApple = _wasApple && !ThemeState.IsApple;
            var enteredApple = !_wasApple && ThemeState.IsApple;
            Remember();
            // a reload of the same skin (auto reload, F5) changes nothing here
            if (same || !ours) return;
            _leftLight = leftLight;
            _leftApple = leftApple;
            _enteredApple = enteredApple;
            // the game restyles the screens over the next frames, run after it
            _runAt = Time.realtimeSinceStartup + 1.5f;
        }

        private static bool _leftLight, _leftApple, _enteredApple;

        private static void Refresh()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int texts = 0, links = 0, setters = 0, cases = 0, failed = 0;
            foreach (var root in Ui.PanelRoots()) Walk(root);
            // after the walk: the game rebuilds the panel roots while it applies the skin, a notice added right
            // away is gone with them
            if (Plugin.Settings.RestartNotice)
            {
                try { RestartNotice.Show(); }
                catch (Exception ex) { Plugin.Logger.LogWarning("restart notice: " + ex); }
            }
            Plugin.Logger.LogInfo($"skin switch: {texts} texts set again ({links} with colours), {setters} style setters bound again, {cases} titles recased, {failed} failed ({sw.ElapsedMilliseconds} ms)");

            void Walk(VisualElement e)
            {
                var type = Ui.TypeName(e);
                if (type == "SIStyleSetter" && Plugin.Settings.RebindOnSwitch)
                {
                    try
                    {
                        var s = e.TryCast<SIStyleSetter>();
                        if (s != null) { s.UnbindFromData(); s.BindToData(); setters++; }
                    }
                    catch { failed++; }
                }
                else
                {
                    var te = e.TryCast<TextElement>();
                    if (te != null)
                    {
                        try { Text(te, type); }
                        catch { failed++; }
                    }
                }
                var n = e.hierarchy.childCount;
                for (var i = 0; i < n; i++) Walk(e.hierarchy[i]);
            }

            // every text is set twice (a changed string, then the real one): the game keeps the sizes measured
            // under the old skin ("Form" wrapped as "For / m"), a changed text is measured again. the second
            // set goes through the link hook, which maps the colours when the new skin is light
            void Text(TextElement te, string type)
            {
                var text = te.text;
                if (string.IsNullOrEmpty(text)) return;
                var si = type == "SIText" ? te.TryCast<SIText>() : null;
                // coming from another skin the shown string is already upper case and stays so until a restart
                if (si != null && CasePatch.Recase(si, _leftApple, _enteredApple)) cases++;
                if (text.IndexOf("<color=", StringComparison.Ordinal) >= 0)
                {
                    if (_leftLight) text = LinkColourPatch.Restore(text);
                    links++;
                }
                // SIText has its own setter (the case hook sits on it), it hands the string on to the base one
                if (si != null) { si.text = text + "\u200B"; si.text = text; }
                else { te.text = text + "\u200B"; te.text = text; }
                texts++;
            }
        }
    }

    // a small pill at the bottom of the screen for a few seconds, clicks go through it
    internal static class RestartNotice
    {
        private static VisualElement? _box;
        private static float _hideAt;

        public static void Show()
        {
            Hide();
            var roots = Ui.PanelRoots();
            if (roots.Count == 0) return;
            var dark = !ThemeState.IsLight;
            var box = new VisualElement { name = "AppleSkinRestartNotice", pickingMode = PickingMode.Ignore };
            box.style.position = Position.Absolute;
            box.style.left = 0;
            box.style.right = 0;
            box.style.bottom = 32;
            box.style.alignItems = Align.Center;
            var label = new Label("Skin switched. Restart Football Manager to refresh every colour and layout.")
            {
                pickingMode = PickingMode.Ignore
            };
            label.style.fontSize = 14;
            label.style.color = dark ? new Color(0.11f, 0.11f, 0.12f, 1f) : Color.white;
            label.style.backgroundColor = dark ? new Color(0.95f, 0.95f, 0.97f, 0.96f) : new Color(0.11f, 0.11f, 0.12f, 0.92f);
            label.style.paddingLeft = 18;
            label.style.paddingRight = 18;
            label.style.paddingTop = 10;
            label.style.paddingBottom = 10;
            label.style.borderTopLeftRadius = 12;
            label.style.borderTopRightRadius = 12;
            label.style.borderBottomLeftRadius = 12;
            label.style.borderBottomRightRadius = 12;
            // a label made here has no font until a skin class gives it one: borrow one from the screen
            var font = FirstFont(roots[0]);
            if (font is not null) label.style.unityFontDefinition = new StyleFontDefinition(font);
            box.Add(label);
            roots[0].Add(box);
            _box = box;
            _hideAt = Time.realtimeSinceStartup + 20f;
        }

        private static FontDefinition? FirstFont(VisualElement e)
        {
            var te = e.TryCast<TextElement>();
            if (te != null && !string.IsNullOrEmpty(te.text))
            {
                var fd = te.resolvedStyle?.unityFontDefinition;
                // FontDefinition's own == dereferences both sides, so no == null on it
                if (fd is not null && (fd.fontAsset != null || fd.font != null)) return fd;
            }
            var n = e.hierarchy.childCount;
            for (var i = 0; i < n; i++)
                if (FirstFont(e.hierarchy[i]) is FontDefinition f) return f;
            return null;
        }

        public static void Tick()
        {
            if (_box != null && Time.realtimeSinceStartup >= _hideAt) Hide();
        }

        public static void Hide()
        {
            _box?.RemoveFromHierarchy();
            _box = null;
        }
    }
}
