using System;
using System.Threading;

namespace TahoeCompanion.Core
{
    // Trigger() from any thread, ShouldFire() from the main loop: true once the triggers have been quiet for quietMs
    public sealed class Debounce
    {
        private readonly int _quietMs;
        private readonly Func<long> _clock;
        private long _last;
        private int _pending;

        public Debounce(int quietMs, Func<long>? clock = null)
        {
            _quietMs = quietMs;
            _clock = clock ?? (() => Environment.TickCount64);
        }

        public void Trigger()
        {
            Interlocked.Exchange(ref _last, _clock());
            Interlocked.Exchange(ref _pending, 1);
        }

        public bool ShouldFire()
        {
            if (Volatile.Read(ref _pending) == 0) return false;
            if (_clock() - Interlocked.Read(ref _last) < _quietMs) return false;
            return Interlocked.Exchange(ref _pending, 0) == 1;
        }
    }
}
