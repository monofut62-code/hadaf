using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Hadaf.Sim.Street
{
    /// The cup of the six neighbourhoods: three ties, the winners and the best of the beaten in two more, and a final. Ours is played; the others' results are drawn, the stronger the likelier.
    /// The whole of it is a few numbers in a line of text, so it can be left and taken up again.
    public sealed class StreetCup
    {
        /// 0 is us, 1 to 5 the neighbourhoods of the story in their order.
        public const int Teams = 6, Us = 0, Rounds = 3;
        public sealed class Tie
        {
            public int A, B, GA = -1, GB = -1; public bool Played => GA >= 0; public int Winner => GA > GB ? A : B; public int Loser => GA > GB ? B : A;
            public bool Has(int team) => A == team || B == team; public int Other(int team) => A == team ? B : A; public int Of(int team) => A == team ? GA : GB;
        }
        readonly List<Tie>[] _round = { new List<Tie>(), new List<Tie>(), new List<Tie>() }; readonly ulong _seed;
        /// The round being played, 0 to 2; 3 when it is over.
        public int Round { get; private set; }
        public IReadOnlyList<Tie> Ties(int round) => _round[round];
        public int Champion => Round < Rounds ? -1 : _round[2][0].Winner;
        /// Our tie of this round; null: we are out, or it is over.
        public Tie Ours => Round < Rounds ? _round[Round].Find(t => t.Has(Us)) : null;
        /// Who got through the first round though beaten; -1 while it is not known.
        public int Lucky { get; private set; } = -1;

        /// met: a bit for each neighbourhood beaten in a cup before; the first we meet is one that is not, while there is any.
        public StreetCup(ulong seed, int met = 0)
        {
            _seed = seed; var r = Rng(0); var all = Enumerable.Range(1, Teams - 1).ToList(); for (int i = all.Count - 1; i > 0; i--) { int j = r.Range(0, i + 1); (all[i], all[j]) = (all[j], all[i]); }
            int first = Math.Max(0, all.FindIndex(t => (met & 1 << t - 1) == 0)); (all[0], all[first]) = (all[first], all[0]); all.Insert(0, Us); for (int i = 0; i < Teams; i += 2) _round[0].Add(new Tie { A = all[i], B = all[i + 1] });
        }
        StreetCup(ulong seed, bool _) { _seed = seed; }
        DetRng Rng(int step) => new DetRng(_seed, (ulong)(900 + step));

        /// How our tie ended (no draw). The others of the round are played, the next one is drawn, and if we are out the cup goes on to its end without us.
        public void Report(int us, int them)
        {
            var mine = Ours; if (mine == null || us == them) throw new InvalidOperationException("no tie of ours, or a draw"); if (mine.A == Us) { mine.GA = us; mine.GB = them; } else { mine.GA = them; mine.GB = us; }
            do Close(); while (Round < Rounds && Ours == null);
        }

        void Close()
        {
            var r = Rng(1 + Round); foreach (var t in _round[Round]) if (!t.Played) Draw(t, r); Round++; if (Round == 2) _round[2].Add(new Tie { A = _round[1][0].Winner, B = _round[1][1].Winner }); if (Round != 1) return;
            // The best of the beaten: by the least it was lost by, then by goals, then by lot.
            var beaten = _round[0].OrderBy(t => Math.Abs(t.GA - t.GB)).ThenByDescending(t => Math.Min(t.GA, t.GB)).ThenBy(_ => r.NextUInt()).First(); Lucky = beaten.Loser;
            // Not against the one who has just beaten him.
            var rest = _round[0].Where(t => t != beaten).Select(t => t.Winner).ToList(); int k = r.Range(0, 2); _round[1].Add(new Tie { A = rest[k], B = Lucky }); _round[1].Add(new Tie { A = beaten.Winner, B = rest[1 - k] });
        }

        static void Draw(Tie t, DetRng r)
        {
            int Goals(float p) { int n = 0; for (int i = 0; i < 8; i++) if (r.NextFloat() < p) n++; return n; } float d = (t.A - t.B) * 0.03f; t.GA = Goals(0.35f + d); t.GB = Goals(0.35f - d); if (t.GA == t.GB) { if (r.NextFloat() < 0.5f + d) t.GA++; else t.GB++; }
        }

        public string Save() => string.Join(";", new[] { "1", _seed.ToString(CultureInfo.InvariantCulture), Round.ToString(), Lucky.ToString() }.Concat(_round.SelectMany((l, i) => l.Select(t => $"{i},{t.A},{t.B},{t.GA},{t.GB}"))));
        /// Null when it cannot be read.
        public static StreetCup Load(string s)
        {
            try
            {
                var p = (s ?? "").Split(';'); if (p[0] != "1") return null; var c = new StreetCup(ulong.Parse(p[1], CultureInfo.InvariantCulture), true) { Round = int.Parse(p[2]), Lucky = int.Parse(p[3]) };
                foreach (var x in p.Skip(4)) { var n = Array.ConvertAll(x.Split(','), int.Parse); if (n[1] < 0 || n[2] < 0 || n[1] >= Teams || n[2] >= Teams) return null; c._round[n[0]].Add(new Tie { A = n[1], B = n[2], GA = n[3], GB = n[4] }); }
                return c.Round < 0 || c.Round > Rounds || c._round[0].Count != 3 || c.Round > 0 && c._round[1].Count != 2 || c.Round > 1 && c._round[2].Count != 1 || c.Round < Rounds && c.Ours == null ? null : c;
            }
            catch (Exception e) when (e is FormatException || e is OverflowException || e is IndexOutOfRangeException) { return null; }
        }

        /// The level a round is played at: one below the chosen, the chosen, one above.
        public static int Level(int chosen, int round) => Math.Max(0, Math.Min(2, chosen + round - 1));
    }
}
