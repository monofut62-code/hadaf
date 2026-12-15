using System;
using System.Collections.Generic;
using System.Linq;

namespace Hadaf.Sim.Competition
{
    public enum TournamentFormat : byte { Cup, GroupsThenCup }

    /// A cup (4, 8 or 16 clubs) or groups of four then a cup (8 or 16 clubs; the first two of each group go through).
    /// Everything follows from the clubs, the seed and the results recorded. The next round is drawn up as soon as the
    /// last match of a round is recorded.
    public sealed class Tournament : Contest
    {
        public const int GroupSize = 4;
        public readonly TournamentFormat Format;

        public Tournament(TournamentFormat format, IReadOnlyList<string> clubs, string human, ulong seed) : base(clubs, human, seed)
        {
            int n = clubs.Count;
            if (!(n == 8 || n == 16 || (n == 4 && format == TournamentFormat.Cup))) throw new ArgumentException($"{n} clubs do not fit {format}");
            Format = format;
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
        public override int Rounds { get { int r = GroupRounds; for (int n = BracketSize; n > 1; n /= 2) r++; return r; } }

        public override string Champion => Over ? Fixtures.Last().Winner : null;
        public List<TableRow> Table(int g) => Standings.Table(Group(g), Fixtures.Where(f => f.Group == g), Seed);
        public override bool HumanIn => !Over && InRound(Round).Any(f => f.Has(Human) && (f.Group >= 0 || !f.Played || f.Winner == Human));
        /// How many clubs are left in a knockout round (2: the final).
        public int ClubsIn(int round) => BracketSize >> (round - GroupRounds);

        protected override void RoundDone(int done)
        {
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
    }
}
