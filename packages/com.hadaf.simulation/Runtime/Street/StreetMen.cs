using System;

namespace Hadaf.Sim.Street
{
    /// What a man is known for; each is better at one thing and pays for it in another. Runner: legs. Shooter: the strike. Dribbler: the feet. Marker: the tackle.
    public enum StreetKind : byte { Runner, Shooter, Dribbler, Marker }

    /// Our eight, of whom four play in front of the keeper, and the line-up as one number that goes into the match's level (StreetRivals.Dress).
    public static class StreetMen
    {
        public const int Bench = 8, Slots = 4;
        static readonly StreetKind[] Ours = { StreetKind.Marker, StreetKind.Dribbler, StreetKind.Runner, StreetKind.Shooter, StreetKind.Marker, StreetKind.Dribbler, StreetKind.Runner, StreetKind.Shooter };
        /// Man 0-7 of ours. The places: at the back (0), on the two sides (1, 2) and in front (3).
        public static StreetKind Of(int man) => Ours[man];

        public static StreetGift Gift(StreetKind k)
        {
            switch (k)
            {
                case StreetKind.Runner: return new StreetGift { Pace = 0.05f, Shot = -1.5f, Leg = -0.05f };
                case StreetKind.Shooter: return new StreetGift { Shot = 2.5f, Touch = 0.07f, Sweet = 0.15f, Pace = -0.02f, Tackle = -0.2f };
                case StreetKind.Dribbler: return new StreetGift { Feet = 0.35f, Dodge = 0.15f, Leg = -0.08f, Tackle = -0.3f };
                default: return new StreetGift { Leg = 0.15f, Tackle = 0.6f, Shot = -1.5f, Dodge = -0.08f };
            }
        }

        /// Three bits a man, back to front.
        public static readonly int First = Pack(0, 1, 2, 3);
        public static int Pack(int back, int left, int right, int front) => back | left << 3 | right << 6 | front << 9;
        public static int At(int line, int slot) => line >> slot * 3 & 7;
        /// Nobody plays twice.
        public static bool Good(int line) { if (line < 0 || line > 4095) return false; int seen = 0; for (int s = 0; s < Slots; s++) seen |= 1 << At(line, s); int n = 0; for (; seen > 0; seen >>= 1) n += seen & 1; return n == Slots; }
        /// Another man for a slot; if he plays already, the two change places.
        public static int Put(int line, int slot, int man)
        {
            int was = At(line, slot); for (int s = 0; s < Slots; s++) if (s != slot && At(line, s) == man) line = line & ~(7 << s * 3) | was << s * 3; return line & ~(7 << slot * 3) | man << slot * 3;
        }

        /// Ours are what they are, by the line-up; even: so are the others, man for man, for two people against each other. The computer's side has its way of playing and its star
        /// instead (StreetRivals): with four kinds of its own as well, an ordinary person won 19 of 100 at hard and not 28 (400 matches each).
        public static void Dress(StreetMatch m, int line, bool even = false)
        {
            for (int s = 0; s < Slots; s++) { m.Players[1 + s].Gift = Gift(Of(At(line, s))); if (even) m.Players[StreetMatch.PerSide + 1 + s].Gift = m.Players[1 + s].Gift; }
        }
    }
}
