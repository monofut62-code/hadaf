using System;

namespace Hadaf.Sim.Diagnostics
{
    /// Ring buffer of recent frame times (ms) for the frame-time graph, with the same p99 and
    /// hitch definitions as the benchmark (Performance Budget §2: hitch = frame over 50 ms).
    public sealed class FrameTimeHistory
    {
        readonly float[] _ms;
        readonly float[] _sorted;
        int _next;

        public FrameTimeHistory(int capacity) { _ms = new float[capacity]; _sorted = new float[capacity]; }

        public int Capacity => _ms.Length;
        public int Count { get; private set; }
        public float HitchThresholdMs = 50f;

        public void Add(float ms)
        {
            _ms[_next] = ms;
            _next = (_next + 1) % _ms.Length;
            if (Count < _ms.Length) Count++;
        }

        /// i = 0 is the oldest kept sample, Count - 1 the newest.
        public float this[int i] => _ms[(_next - Count + i + _ms.Length * 2) % _ms.Length];

        public float Average()
        {
            if (Count == 0) return 0f;
            double s = 0; for (int i = 0; i < Count; i++) s += this[i];
            return (float)(s / Count);
        }

        public float Max()
        {
            float m = 0f; for (int i = 0; i < Count; i++) m = Math.Max(m, this[i]);
            return m;
        }

        /// Nearest-rank percentile (p in 0..100).
        public float Percentile(float p)
        {
            if (Count == 0) return 0f;
            for (int i = 0; i < Count; i++) _sorted[i] = this[i];
            Array.Sort(_sorted, 0, Count);
            int rank = (int)Math.Ceiling(p / 100f * Count) - 1;
            return _sorted[Math.Max(0, Math.Min(Count - 1, rank))];
        }

        public int Hitches()
        {
            int n = 0; for (int i = 0; i < Count; i++) if (this[i] > HitchThresholdMs) n++;
            return n;
        }
    }
}
