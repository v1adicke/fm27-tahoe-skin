using System;
using System.IO;
using TahoeCompanion.Core;

namespace TahoeCompanion
{
    // watches the active skin folder and asks the game to reload when a .uss file changes
    internal sealed class SkinWatcher : IDisposable
    {
        private FileSystemWatcher? _watcher;
        private readonly Debounce _debounce;
        private string? _folder;

        public SkinWatcher()
        {
            _debounce = new Debounce(Plugin.Settings.ReloadDebounceMs);
            ThemeState.Changed += Rearm;
            Rearm();
        }

        public static string SkinsRoot()
        {
            var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return Path.Combine(docs, "Sports Interactive", "Football Manager 27", "skins");
        }

        private void Rearm()
        {
            var s = Plugin.Settings;
            var id = ThemeState.SkinId;
            var active = id != null && (ThemeState.Current != null || s.WatchAnySkin);
            var folder = active ? Path.Combine(SkinsRoot(), id!) : null;
            if (folder == _folder) return;
            _watcher?.Dispose();
            _watcher = null;
            _folder = folder;
            if (folder == null || !Directory.Exists(folder))
            {
                Plugin.Logger.LogInfo(active ? $"auto-reload: folder not found {folder}" : "auto-reload idle: not an Apple skin");
                return;
            }
            _watcher = new FileSystemWatcher(folder, "*.uss") { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
            _watcher.Changed += (_, _) => _debounce.Trigger();
            _watcher.Created += (_, _) => _debounce.Trigger();
            _watcher.Renamed += (_, _) => _debounce.Trigger();
            _watcher.EnableRaisingEvents = true;
            Plugin.Logger.LogInfo("auto-reload watching " + folder);
        }

        // called from Update on the main thread
        public void Tick()
        {
            if (!_debounce.ShouldFire()) return;
            try
            {
                ThemeState.ReloadSkin();
                Plugin.Logger.LogInfo("Skin reloaded (auto)");
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning("skin reload failed: " + ex.Message);
            }
        }

        public void Dispose()
        {
            ThemeState.Changed -= Rearm;
            _watcher?.Dispose();
        }
    }
}
