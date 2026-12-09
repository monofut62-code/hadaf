namespace Hadaf.Sim
{
    /// PCG32 random generator: small, fast, fully specified, identical on every platform.
    /// Every random decision in the simulation draws from a stream of this type; never System.Random.
    public sealed class DetRng
    {
        ulong _state, _inc;

        public DetRng(ulong seed, ulong stream = 54u)
        {
            _state = 0; _inc = (stream << 1) | 1u;
            NextUInt(); _state += seed; NextUInt();
        }

        public ulong State => _state;

        public uint NextUInt()
        {
            ulong old = _state;
            _state = old * 6364136223846793005UL + _inc;
            uint xorshifted = (uint)(((old >> 18) ^ old) >> 27);
            int rot = (int)(old >> 59);
            return (xorshifted >> rot) | (xorshifted << ((-rot) & 31));
        }

        /// [0, 1) with 24 bits of precision (exactly representable in float).
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);
        public float Range(float a, float b) => a + (b - a) * NextFloat();
        public int Range(int minInclusive, int maxExclusive) =>
            minInclusive + (int)(NextUInt() % (uint)(maxExclusive - minInclusive));

        /// Derive an independent child stream (e.g. one per subsystem) without disturbing call order elsewhere.
        public DetRng Fork(ulong stream) => new DetRng(NextUInt() | ((ulong)NextUInt() << 32), stream);
    }
}
