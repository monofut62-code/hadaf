using System;
using System.Collections.Generic;
using System.Linq;

namespace Hadaf.Sim.Competition
{
    public enum TournamentFormat : byte { Cup, GroupsThenCup }

    /// A cup (4, 8 or 16 clubs) or groups of four then a cup (8 or 16 clubs; the first two of each group go through).
    /// Everything follows from the clubs, the seed and the results recorded. The next round is drawn up as soon as the
    /// last match of a round is recorded.
    public sealed class Tournament
    {
        public const int GroupSize = 4;
        public readonly TournamentFormat Format;
        public readonly string[] Clubs;                          // in the order drawn
        public readonly string Human;
        public readonly ulong Seed;
        public readonly List<Fixture> Fixtures = new List<Fixture>();

        public Tournament(TournamentFormat format, IReadOnlyList<string> clubs, string human, ulong seed)
        {
            int n = clubs.Count;
            if (!(n == 8 || n == 16 || (n == 4 && format == TournamentFormat.Cup))) throw new ArgumentException($"{n} clubs do not fit {format}");
            if (clubs.Distinct().Count() != n || !clubs.Contains(human)) throw new ArgumentException("clubs must differ and include the human's");
            Format = format; Human = human; Seed = seed;
            var rng = new DetRng(seed, 5);
            Clubs = clubs.ToArray();
            for (int i = n - 1; i > 0; i--) { int j = rng.Range(0, i + 1); var t = Clubs[i]; Clubs[i] = Clubs[j]; Clubs[j] = t; }
            if (format == TournamentFormat.Cup) Pair(0, Clubs);
            else
                for (int g = 0; g < Groups; g++)
                    foreach (var f in Schedule.RoundRobin(Group(g))) { f.Group = g; Add(f); }
        }

        public int Groups => Format == TournamentFormat.Cup ? 0 : Clubs.Length / GroupSize;
        public string[] Group(int g) => Clubs.Skip(g * GroupSize).Take(GroupSize).ToArray();
        public int GroupRounds => Groups == 0 ? 0 : GroupSize - 1;
        /// Clubs in the first knockout round.
        public int BracketSize => Groups == 0 ? Clubs.Length : 2 * Groups;
        public int Rounds { get { int r = GroupRounds; for (int n = BracketSize; n > 1; n /= 2) r++; return r; } }

        /// The round being played; Rounds when the tournament is over.
        public int Round => Fixtures.Where(f => !f.Played).Select(f => f.Round).DefaultIfEmpty(Rounds).Min();
        public bool Over => Round == Rounds;
        public string Champion => Over ? Fixtures.Last().Winner : null;
        public IEnumerable<Fixture> InRound(int r) => Fixtures.Where(f => f.Round == r);
        public List<TableRow> Table(int g) => Standings.Table(Group(g), Fixtures.Where(f => f.Group == g), Seed);
        /// The human's unplayed match of this round, or null (out, or done and waiting for the others).
        public Fixture Mine => InRound(Round).FirstOrDefault(f => !f.Played && f.Has(Human));
        /// The other matches still to be played this round.
        public List<Fixture> Others => InRound(Round).Where(f => !f.Played && !f.Has(Human)).ToList();
        /// False once the human cannot play again.
        public bool HumanIn => !Over && InRound(Round).Any(f => f.Has(Human) && (f.Group >= 0 || !f.Played || f.Winner == Human));
        /// How many clubs are left in a knockout round (2: the final).
        public int ClubsIn(int round) => BracketSize >> (round - GroupRounds);

        public void Record(Fixture f, MatchScore score)
        {
            if (!Fixtures.Contains(f) || f.Round != Round) throw new InvalidOperationException("not a match of this round");
            f.Record(score);
            int done = f.Round;
            if (InRound(done).Any(x => !x.Played) || done + 1 >= Rounds) return;
            if (done + 1 < GroupRounds) return;                                        // the group matches are all known from the start
            Pair(done + 1, done + 1 == GroupRounds ? Qualified() : InRound(done).Select(x => x.Winner).ToArray());
        }

        /// Winners meet runners-up of another group, and the two clubs of a group can only meet again in the final.
        string[] Qualified()
        {
            var t = Enumerable.Range(0, Groups).Select(Table).ToArray();
            var q = new List<string>();
            for (int half = 0; half < 2; half++)
                for (int g = 0; g < Groups; g += 2)
                {
                    q.Add(t[g + half][0].Club);
                    q.Add(t[g + 1 - half][1].Club);
                }
            return q.ToArray();
        }

        void Pair(int round, string[] clubs)
        {
            for (int i = 0; i < clubs.Length; i += 2) Add(new Fixture { Round = round, Home = clubs[i], Away = clubs[i + 1], Knockout = true });
        }

        void Add(Fixture f)
        {
            f.Seed = Seed * 6364136223846793005UL + (ulong)(Fixtures.Count + 1) * 1442695040888963407UL;
            Fixtures.Add(f);
        }
    }
}
