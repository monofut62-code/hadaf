using System;
using System.Collections.Generic;
using System.Linq;
using Hadaf.Sim.AI;
using Hadaf.Sim.Data;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;

namespace Hadaf.Sim.Competition
{
    /// The final score of a match. Goals include extra time; penalties are counted apart (Law 10).
    public struct MatchScore
    {
        public int Home, Away, HomePenalties, AwayPenalties;
        public bool ExtraTime;
        public bool Shootout => HomePenalties + AwayPenalties > 0;
    }

    /// One match of a competition, between two clubs by id.
    public sealed class Fixture
    {
        public int Round, Group = -1;                // Round counts from 0; Group -1: not a group match
        public string Home, Away;
        public ulong Seed;
        public bool Knockout;
        public bool Played;
        public MatchScore Score;

        public bool Has(string club) => Home == club || Away == club;
        /// Null while not played, or for a draw.
        public string Winner => !Played ? null
            : Score.Home != Score.Away ? (Score.Home > Score.Away ? Home : Away)
            : Score.Shootout ? (Score.HomePenalties > Score.AwayPenalties ? Home : Away) : null;

        public void Record(MatchScore s)
        {
            if (Played) throw new InvalidOperationException("already played");
            if (Knockout && s.Home == s.Away && s.HomePenalties == s.AwayPenalties) throw new InvalidOperationException("a knockout match needs a winner");
            Score = s; Played = true;
        }
    }

    public static class Schedule
    {
        /// Every club meets every other once (circle method), or twice with the venues exchanged. Rounds in order;
        /// with an odd number each club rests once a cycle. Venues alternate as evenly as the method allows.
        public static List<Fixture> RoundRobin(IReadOnlyList<string> clubs, bool twice = false)
        {
            var ring = clubs.ToList();
            if (ring.Count % 2 == 1) ring.Insert(0, null);             // in the fixed place, so every club gets as many home matches as away
            int n = ring.Count;
            var all = new List<Fixture>();
            for (int r = 0; r < n - 1; r++)
            {
                for (int i = 0; i < n / 2; i++)
                {
                    string a = ring[i], b = ring[n - 1 - i];
                    if (a == null || b == null) continue;
                    if (i == 0 ? r % 2 == 1 : i % 2 == 1) { var t = a; a = b; b = t; }
                    all.Add(new Fixture { Round = r, Home = a, Away = b });
                }
                var last = ring[n - 1]; ring.RemoveAt(n - 1); ring.Insert(1, last);       // the first stays, the others turn
            }
            if (twice) all.AddRange(all.Select(f => new Fixture { Round = f.Round + n - 1, Home = f.Away, Away = f.Home }).ToList());
            return all;
        }
    }

    public sealed class TableRow
    {
        public string Club;
        public int Played, Won, Drawn, Lost, For, Against, Points;
        public int Difference => For - Against;
    }

    /// League and group tables. Order: points, goal difference, goals scored; clubs still level are separated by the
    /// matches between them (points, difference, goals), then by a draw of lots fixed by the seed.
    public static class Standings
    {
        public static List<TableRow> Table(IEnumerable<string> clubs, IEnumerable<Fixture> fixtures, ulong lots, int win = 3, int draw = 1)
        {
            var played = fixtures.Where(f => f.Played).ToList();
            var rows = Count(clubs, played, win, draw);
            var order = new List<TableRow>();
            foreach (var level in rows.GroupBy(r => (r.Points, r.Difference, r.For)).OrderByDescending(g => g.Key))
            {
                if (level.Count() == 1) { order.AddRange(level); continue; }
                var ids = new HashSet<string>(level.Select(r => r.Club));
                var between = Count(ids, played.Where(f => ids.Contains(f.Home) && ids.Contains(f.Away)), win, draw).ToDictionary(r => r.Club);
                order.AddRange(level.OrderByDescending(r => (between[r.Club].Points, between[r.Club].Difference, between[r.Club].For))
                    .ThenBy(r => Lot(r.Club, lots)).ThenBy(r => r.Club, StringComparer.Ordinal));
            }
            return order;
        }

        static List<TableRow> Count(IEnumerable<string> clubs, IEnumerable<Fixture> played, int win, int draw)
        {
            var rows = clubs.Select(c => new TableRow { Club = c }).ToList();
            var by = rows.ToDictionary(r => r.Club);
            void Add(TableRow r, int own, int other)
            {
                r.Played++; r.For += own; r.Against += other;
                if (own > other) { r.Won++; r.Points += win; }
                else if (own == other) { r.Drawn++; r.Points += draw; }
                else r.Lost++;
            }
            foreach (var f in played)
            {
                Add(by[f.Home], f.Score.Home, f.Score.Away);
                Add(by[f.Away], f.Score.Away, f.Score.Home);
            }
            return rows;
        }

        /// A number that depends only on the club and the seed (FNV-1a), so the lots fall the same way every time.
        static uint Lot(string club, ulong seed)
        {
            ulong h = 14695981039346656037UL ^ seed;
            foreach (char c in club) { h ^= c; h *= 1099511628211UL; }
            return new DetRng(h).NextUInt();
        }
    }

    /// A whole match with AI on both sides, for the fixtures the player does not play. Uses no engine and no shared
    /// state, so several can run at once, each with its own config.
    public static class HeadlessMatch
    {
        public static MatchScore Play(SimConfig config, ClubDatabase db, Fixture f, int difficulty = 3)
        {
            Club home = db.Find(f.Home), away = db.Find(f.Away);
            var sim = new MatchSimulation(config, f.Seed, "dry", db.LineUps(home, away)) { ExtraTime = f.Knockout };
            sim.Unbind(0);
            sim.Events.KeepJournal = false;
            var brain = (FootballBrain)sim.Brain;
            brain.Teams[0].Difficulty = Difficulty.Of(difficulty);
            brain.Teams[1].Difficulty = Difficulty.Of(difficulty);
            brain.Teams[0].Formation = db.FormationOf(home); brain.Teams[1].Formation = db.FormationOf(away);
            var none = new InputFrame();
            while (sim.Period != Period.FullTime) sim.Step(none);
            return Score(sim, f.Seed);
        }

        /// The score of a finished match; a knockout match still level after extra time goes to penalties:
        /// the shootout that was played, or one decided from the attributes.
        public static MatchScore Score(MatchSimulation sim, ulong seed)
        {
            var s = new MatchScore { Home = sim.HomeGoals, Away = sim.AwayGoals, ExtraTime = sim.PlayedExtraTime };
            if (s.Home != s.Away || !sim.ExtraTime && sim.Penalties == null) return s;
            var k = sim.Penalties ?? PenaltyShootout.Decide(sim.Teams, i => !sim.SentOff(i), seed);
            s.HomePenalties = k.Goals(TeamSide.Home);
            s.AwayPenalties = k.Goals(TeamSide.Away);
            return s;
        }
    }
}
