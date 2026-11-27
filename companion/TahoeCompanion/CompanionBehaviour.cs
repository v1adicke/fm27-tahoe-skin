using System;
using UnityEngine;

namespace TahoeCompanion
{
    public class CompanionBehaviour : MonoBehaviour
    {
        private KeyWatcher? _inspect, _dump, _selector;
        private SkinWatcher? _watcher;
        private int _retryFrames;
        private bool _themeReady;
        private int _commandFrames;

        public CompanionBehaviour(IntPtr pointer) : base(pointer) { }

        public void Start()
        {
            var s = Plugin.Settings;
            TryInitTheme();
            if (s.EnableInspector)
            {
                _inspect = new KeyWatcher(() => s.InspectKey);
                _dump = new KeyWatcher(() => s.DumpKey);
                _selector = new KeyWatcher(() => s.SelectorKey);
                Plugin.Logger.LogInfo($"Inspector keys: {s.InspectKey}, {s.DumpKey}, {s.SelectorKey}");
            }
        }

        private void Inspect()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var e = Inspector.UnderPointer(out _);
            if (e == null) { Plugin.Logger.LogInfo("nothing under the cursor"); return; }
            var text = Inspector.Describe(e);
            Plugin.Logger.LogInfo("\n" + text);
            var file = Inspector.WriteFile("inspect", text);
            if (Plugin.Settings.PerfLog) Plugin.Logger.LogInfo($"inspect took {sw.Elapsed.TotalMilliseconds:0.0} ms -> {file}");
        }

        private void Dump()
        {
            var e = Inspector.UnderPointer(out var root);
            if (root == null) { Plugin.Logger.LogInfo("no panel under the cursor"); return; }
            var file = Inspector.WriteFile("panel", Inspector.DumpPanel(root));
            Plugin.Logger.LogInfo("panel dump -> " + file);
        }

        private void Selector()
        {
            var e = Inspector.UnderPointer(out _);
            if (e == null) return;
            var sel = Inspector.Selector(e);
            Plugin.Logger.LogInfo("selector: " + sel);
            System.IO.File.AppendAllText(System.IO.Path.Combine(Inspector.OutputFolder(), "selectors.txt"), sel + "\n");
        }

        private void RunCommandFile()
        {
            var path = System.IO.Path.Combine(Inspector.OutputFolder(), "command.txt");
            if (!System.IO.File.Exists(path)) return;
            var text = System.IO.File.ReadAllText(path);
            System.IO.File.Delete(path);
            Remote.Run(text);
        }

        private void TryInitTheme()
        {
            if (_themeReady) return;
            if (!ThemeState.Init()) return;
            _themeReady = true;
            Plugin.Logger.LogInfo("theme state ready");
            if (Plugin.Settings.EnableAutoReload) _watcher = new SkinWatcher();
        }

        public void OnDestroy() => _watcher?.Dispose();

        public void Update()
        {
            try
            {
                if (!_themeReady && ++_retryFrames % 60 == 0) TryInitTheme();
                _watcher?.Tick();
                Perf.Tick();
                InlineSheets.Tick();
                SkinSwitch.Tick();
                CareerList.Tick();
                StadiumPhoto.Tick();
                ResultCard.Tick();
                Remote.Tick();
                ClickLog.Tick();
                if (_inspect != null && _inspect.Pressed()) Inspect();
                if (_dump != null && _dump.Pressed()) Dump();
                if (_selector != null && _selector.Pressed()) Selector();
                if (_inspect != null && ++_commandFrames % 30 == 0) RunCommandFile();
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogError(ex.ToString());
            }
        }
    }
}
