using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    // lost clicks: logs what the ui toolkit pick finds under the real mouse on every left press and release,
    // so a click that "does nothing" shows where it went. "clicklog" remote command turns it on/off
    internal static class ClickLog
    {
        public static bool On;
        private static bool _down;
        private static float _downAt;
        private static string _downTarget = "";

        public static void Toggle()
        {
            On = !On;
            Plugin.Logger.LogInfo("clicklog " + (On ? "on" : "off"));
        }

        public static void Tick()
        {
            if (!On) return;
            var state = GetAsyncKeyState(1);
            var down = (state & 0x8000) != 0;
            // low bit: pressed since the last call, catches a press and release inside one frame
            if (!down && !_down && (state & 1) != 0)
            {
                Plugin.Logger.LogInfo("click: press+release inside one frame on " + Target());
                return;
            }
            if (down == _down) return;
            _down = down;
            if (down)
            {
                _downAt = Time.realtimeSinceStartup;
                _downTarget = Target();
                Plugin.Logger.LogInfo("click: down on " + _downTarget);
            }
            else
            {
                var up = Target();
                var ms = (Time.realtimeSinceStartup - _downAt) * 1000;
                Plugin.Logger.LogInfo($"click: up after {ms:0} ms on " + (up == _downTarget ? "same element" : up));
            }
        }

        private static string Target()
        {
            var e = Inspector.UnderPointer(out _);
            if (e == null) return "(nothing)";
            Pointer.TryGetClientPosition(out var x, out var y, out _);
            var s = $"{Name(e)} @{x:0},{y:0}";
            var p = e.parent;
            for (var i = 0; i < 3 && p != null; i++, p = p.parent) s += " < " + Name(p);
            return s;
        }

        private static string Name(VisualElement e)
        {
            var n = Ui.TypeName(e);
            if (!string.IsNullOrEmpty(e.name)) n += "#" + e.name;
            var c = Ui.Classes(e);
            if (c.Count > 0) n += "." + c[0];
            return n;
        }

        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
    }
}
