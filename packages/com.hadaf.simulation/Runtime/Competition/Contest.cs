using System;
using System.Collections.Generic;
using System.Linq;

namespace Hadaf.Sim.Competition
{
    /// What a tournament and a league share: clubs, matches in rounds, the human's club and the recording of results.
    /// Everything follows from the clubs, the seed and the results recorded.
    public abstract class Contest
    {
        public readonly string Human;
        public readonly ulong Seed;
        public readonly string[] Entry, Clubs;                   // as entered (with the seed, all a save needs), and in the order drawn
        public readonly List<Fixture> Fixtures = new List<Fixture>();

        protected Contest(IReadOnlyList<string> clubs, string human, ulong seed)
        {
            if (clubs.Distinct().Count() != clubs.Count || !clubs.Contains(human)) throw new ArgumentException("clubs must differ and include the human's");
            Human = human; Seed = seed;
            var rng = new DetRng(seed, 5);
            Entry = clubs.ToArray(); Clubs = clubs.ToArray();
            for (int i = Clubs.Length - 1; i > 0; i--) { int j = rng.Range(0, i + 1); var t = Clubs[i]; Clubs[i] = Clubs[j]; Clubs[j] = t; }
        }

        public abstract int Rounds { get; }
        public abstract string Champion { get; }
        /// False once the human cannot play again.
        public abstract bool HumanIn { get; }
        /// Called when every match of a round is recorded and another round follows.
        protected virtual void RoundDone(int round) { }

        /// The round being played; Rounds when it is all over.
        public int Round => Fixtures.Where(f => !f.Played).Select(f => f.Round).DefaultIfEmpty(Rounds).Min();
        public bool Over => Round == Rounds;
        public IEnumerable<Fixture> InRound(int r) => Fixtures.Where(f => f.Round == r);
        /// The human's unplayed match of this round, or null (out, resting, or done and waiting for the others).
        public Fixture Mine => InRound(Round).FirstOrDefault(f => !f.Played && f.Has(Human));
        /// The other matches still to be played this round.
        public List<Fixture> Others => InRound(Round).Where(f => !f.Played && !f.Has(Human)).ToList();

        public void Record(Fixture f, MatchScore score)
        {
            if (!Fixtures.Contains(f) || f.Round != Round) throw new InvalidOperationException("not a match of this round");
            f.Record(score);
            if (f.Round + 1 < Rounds && InRound(f.Round).All(x => x.Played)) RoundDone(f.Round);
        }

        protected void Add(Fixture f)
        {
            f.Seed = Seed * 6364136223846793005UL + (ulong)(Fixtures.Count + 1) * 1442695040888963407UL;
            Fixtures.Add(f);
        }
    }

    /// Every club meets every other, once or home and away. The table decides (Standings).
    public sealed class League : Contest
    {
        public const int MinClubs = 4, MaxClubs = 20;
        public readonly bool Twice;
        public readonly int WinPoints;                           // a draw is always worth 1
        readonly int _rounds;

        public League(IReadOnlyList<string> clubs, string human, ulong seed, bool twice = true, int winPoints = 3) : base(clubs, human, seed)
        {
            if (clubs.Count < MinClubs || clubs.Count > MaxClubs) throw new ArgumentException($"a league has {MinClubs} to {MaxClubs} clubs, not {clubs.Count}");
            Twice = twice; WinPoints = winPoints;
            foreach (var f in Schedule.RoundRobin(Clubs, twice)) Add(f);
            _rounds = Fixtures.Max(f => f.Round) + 1;
        }

        public override int Rounds => _rounds;
        public List<TableRow> Table() => Standings.Table(Clubs, Fixtures, Seed, WinPoints);
        public override string Champion => Over ? Table()[0].Club : null;
        public override bool HumanIn => !Over;
    }
}
