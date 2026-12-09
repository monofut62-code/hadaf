using System;

namespace Hadaf.Sim
{
    /// FNV-1a 64-bit over exact bit patterns. Used for determinism and replay checks.
    public struct StateHasher
    {
        ulong _h;
        public static StateHasher Create() => new StateHasher { _h = 14695981039346656037UL };
        public ulong Value => _h;

        public void Add(ulong v)
        {
            for (int i = 0; i < 8; i++) { _h ^= (v >> (i * 8)) & 0xFF; _h *= 1099511628211UL; }
        }
        public void Add(int v) => Add((ulong)(uint)v);
        public void Add(float v) => Add((ulong)(uint)BitConverter.SingleToInt32Bits(v));
        public void Add(Vec3 v) { Add(v.X); Add(v.Y); Add(v.Z); }
    }
}
