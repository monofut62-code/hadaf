using System;
using System.Collections.Generic;
using System.Linq;
using Hadaf.Sim.Events;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;

namespace Hadaf.Sim.Competition
{
    /// Law 10: the score of a penalty shootout. The teams kick in turn, five each unless it is decided sooner, then
    /// one each until one has scored and the other has not.
    public sealed class PenaltyShootout
    {
        public const int KicksEach = 5;
        public readonly TeamSide First;
        readonly List<bool> _kicks = new List<bool>();                 // in order; First has the even ones
        public PenaltyShootout(TeamSide first) { First = first; }

        static TeamSide Other(TeamSide s) => s == TeamSide.Home ? TeamSide.Away : TeamSide.Home;
        public TeamSide Next => _kicks.Count % 2 == 0 ? First : Other(First);
        public IReadOnlyList<bool> Kicks => _kicks;
        public IEnumerable<bool> Of(TeamSide s) => _kicks.Where((k, i) => (i % 2 == 0) == (s == First));
        public int Taken(TeamSide s) => Of(s).Count();
        public int Goals(TeamSide s) => Of(s).Count(k => k);

        public bool Over
        {
            get
            {
                var second = Other(First);
                int lead = Goals(First) - Goals(second);
                if (_kicks.Count > 2 * KicksEach) return _kicks.Count % 2 == 0 && lead != 0;
                return lead > KicksEach - Taken(second) || -lead > KicksEach - Taken(First);
            }
        }

        public TeamSide Winner => !Over ? throw new InvalidOperationException("the shootout is not decided")
            : Goals(TeamSide.Home) > Goals(TeamSide.Away) ? TeamSide.Home : TeamSide.Away;

        public void Kick(bool scored)
        {
            if (Over) throw new InvalidOperationException("the shootout is over");
            _kicks.Add(scored);
        }

        /// The order a team kicks in: the best finishers first, of the players still on the pitch.
        public static int[] Takers(MatchTeams teams, TeamSide side, Func<int, bool> onPitch) =>
            Enumerable.Range(side == TeamSide.Home ? 0 : 11, 11).Where(onPitch).OrderByDescending(i => teams.Players[i].Attr.Finishing).ThenBy(i => i).ToArray();

        /// Plays a whole shootout from the attributes of takers and keepers, without moving any player: for the matches
        /// nobody watches. `onPitch`: the players (0 to 21) still in the match, who alone may kick.
        public static PenaltyShootout Decide(MatchTeams teams, Func<int, bool> onPitch, ulong seed)
        {
            var rng = new DetRng(seed, 10);
            var s = new PenaltyShootout(rng.Range(0, 2) == 0 ? TeamSide.Home : TeamSide.Away);      // the toss
            var takers = new[] { Takers(teams, TeamSide.Home, onPitch), Takers(teams, TeamSide.Away, onPitch) };
            int each = Math.Min(takers[0].Length, takers[1].Length);
            while (!s.Over)
            {
                int side = (int)s.Next;
                int taker = takers[side][s.Taken(s.Next) % each];
                int keeper = side == 0 ? 11 : 0;
                // Starting value (an estimate): three in four go in between average players; attributes move it.
                float p = 0.75f + 0.003f * (teams.Players[taker].Attr.Finishing - 65) - 0.005f * (teams.Players[keeper].Attr.Agility - 52);
                s.Kick(rng.NextFloat() < Math.Max(0.45f, Math.Min(0.93f, p)));
            }
            return s;
        }
    }
}
