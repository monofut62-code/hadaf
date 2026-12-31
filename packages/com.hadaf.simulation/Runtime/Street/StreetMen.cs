using System;

namespace Hadaf.Sim.Street
{
    /// What a man is known for; each is better at one thing and pays for it in another. Runner: legs. Shooter: the strike. Dribbler: the feet. Marker: the tackle. Leader: a little of all.
    public enum StreetKind : byte { Runner, Shooter, Dribbler, Marker, Leader }

    /// Our eight and the stars who have joined them (StreetCup), of whom four play in front of the keeper, and the line-up as one number that goes into the match's level (StreetRivals.Dress).
    public static class StreetMen
    {
        public const int Bench = 8, Slots = 4, All = 12, Keeper = 1 << 16;
        static readonly StreetKind[] Ours = { StreetKind.Marker, StreetKind.Dribbler, StreetKind.Runner, StreetKind.Shooter, StreetKind.Marker, StreetKind.Dribbler, StreetKind.Runner, StreetKind.Shooter, StreetKind.Shooter, StreetKind.Dribbler, StreetKind.Marker, StreetKind.Leader };
        /// Man 0-7 of ours, 8-11 a star. The places: at the back (0), on the two sides (1, 2) and in front (3).
        public static StreetKind Of(int man) => Ours[man];

        public static StreetGift Gift(StreetKind k)
        {
            switch (k)
            {
                case StreetKind.Runner: return new StreetGift { Pace = 0.05f, Shot = -1.5f, Leg = -0.05f };
                case StreetKind.Shooter: return new StreetGift { Shot = 2.5f, Touch = 0.07f, Sweet = 0.15f, Pace = -0.02f, Tackle = -0.2f };
                case StreetKind.Dribbler: return new StreetGift { Feet = 0.35f, Dodge = 0.15f, Leg = -0.08f, Tackle = -0.3f };
                case StreetKind.Leader: return new StreetGift { Pace = 0.02f, Shot = 1f, Touch = 0.04f, Sweet = 0.08f, Feet = 0.15f, Dodge = 0.05f, Leg = 0.06f, Tackle = 0.25f };
                default: return new StreetGift { Leg = 0.15f, Tackle = 0.6f, Shot = -1.5f, Dodge = -0.08f };
            }
        }

        /// What a man has: a star is as good as others of his kind and pays nothing for it.
        public static StreetGift GiftOf(int man)
        {
            var g = Gift(Of(man)); if (man < Bench) return g; g.Pace = Math.Max(0f, g.Pace); g.Shot = Math.Max(0f, g.Shot); g.Dodge = Math.Max(0f, g.Dodge); g.Leg = Math.Max(0f, g.Leg); g.Tackle = Math.Max(0f, g.Tackle); return g;
        }

        /// The neighbourhood (0-4) a star comes from, -1 for ours; the fourth sends no man but its keeper (the Keeper bit of a line-up).
        public static int From(int man) => man < Bench ? -1 : man == 11 ? 4 : man - Bench;
        /// stars: a bit for each neighbourhood whose star has joined.
        public static bool Joined(int man, int stars) => man < Bench || man < All && (stars & 1 << From(man)) != 0;

        /// Four bits a man, the lower three of all four first (0-11) and then the fourth of each (12-15), back to front; bit 16: the other keeper.
        public static readonly int First = Pack(0, 1, 2, 3);
        public static int Pack(int back, int left, int right, int front) => Set(Set(Set(Set(0, 0, back), 1, left), 2, right), 3, front);
        static int Set(int line, int slot, int man) => line & ~(7 << slot * 3 | 1 << 12 + slot) | (man & 7) << slot * 3 | (man >> 3) << 12 + slot;
        public static int At(int line, int slot) => line >> slot * 3 & 7 | (line >> 12 + slot & 1) << 3;
        /// Nobody plays twice, and nobody who has not joined.
        public static bool Good(int line, int stars = 31)
        {
            if (line < 0 || line >= Keeper * 2 || line >= Keeper && (stars & 8) == 0) return false; int seen = 0;
            for (int s = 0; s < Slots; s++) { int man = At(line, s); if (!Joined(man, stars) || (seen & 1 << man) != 0) return false; seen |= 1 << man; } return true;
        }
        /// Another man for a slot; if he plays already, the two change places.
        public static int Put(int line, int slot, int man) { int was = At(line, slot); for (int s = 0; s < Slots; s++) if (s != slot && At(line, s) == man) line = Set(line, s, was); return Set(line, slot, man); }
        /// The next man for a slot, of those there are.
        public static int Next(int man, int turn, int stars) { do man = (man + turn + All) % All; while (!Joined(man, stars)); return man; }

        /// Nobody plays against his own neighbourhood (0-4): one of ours who is free stands in for him, of his kind if there is one.
        public static int Against(int line, int place)
        {
            if (place == 3) return line & ~Keeper;
            for (int s = 0; s < Slots; s++)
            {
                int star = At(line, s); if (star < Bench || From(star) != place) continue; int best = -1;
                for (int man = Bench - 1; man >= 0; man--) { bool plays = false; for (int k = 0; k < Slots; k++) plays |= At(line, k) == man; if (!plays && (best < 0 || Of(best) != Of(star) || Of(man) == Of(star))) best = man; } line = Set(line, s, best);
            }
            return line;
        }

        /// Ours are what they are, by the line-up; even: so are the others, man for man, for two people against each other. The computer's side has its way of playing and its star
        /// instead (StreetRivals): with four kinds of its own as well, an ordinary person won 19 of 100 at hard and not 28 (400 matches each).
        public static void Dress(StreetMatch m, int line, bool even = false)
        {
            if ((line & Keeper) != 0) { m.Players[0].Gift.Reach = 0.08f; if (even) m.Players[StreetMatch.PerSide].Gift.Reach = 0.08f; }
            for (int s = 0; s < Slots; s++) { m.Players[1 + s].Gift = GiftOf(At(line, s)); if (even) m.Players[StreetMatch.PerSide + 1 + s].Gift = m.Players[1 + s].Gift; }
        }
    }
}
