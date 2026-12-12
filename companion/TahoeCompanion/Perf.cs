using UnityEngine;

namespace TahoeCompanion
{
    // frame time meter for chasing lost clicks: every 10 s logs fps, frames over 50 ms, the worst frame,
    // how many texts were set and how many font warnings came in. "perf" remote command turns it on/off
    internal static class Perf
    {
        public static bool On;
        public static int TextSets;
        private static float _start;
        private static int _frames, _slow;
        private static float _worst;
        private static int _warnStart, _gcStart;

        public static void Toggle()
        {
            On = !On;
            Reset();
            Plugin.Logger.LogInfo("perf " + (On ? "on" : "off"));
        }

        private static void Reset()
        {
            _start = Time.realtimeSinceStartup;
            _frames = _slow = 0;
            _worst = 0;
            TextSets = 0;
            _warnStart = LogFilter.Dropped;
            _gcStart = System.GC.CollectionCount(0);
        }

        public static void Tick()
        {
            if (!On) return;
            var dt = Time.unscaledDeltaTime;
            _frames++;
            if (dt > 0.05f) _slow++;
            if (dt > _worst) _worst = dt;
            var span = Time.realtimeSinceStartup - _start;
            if (span < 10f) return;
            Plugin.Logger.LogInfo($"perf: {_frames / span:0} fps, {_slow} frames >50ms, worst {_worst * 1000:0} ms, " +
                                  $"{TextSets} text sets, {LogFilter.Dropped - _warnStart} font warnings, " +
                                  $"{System.GC.CollectionCount(0) - _gcStart} plugin gcs ({System.GC.GetTotalMemory(false) >> 20} MB)");
            Reset();
        }
    }
}
