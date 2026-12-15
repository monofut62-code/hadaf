using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Hadaf.Sim.Competition;
using Hadaf.Sim.Diagnostics;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// M5 P5: fixtures, tables, brackets, extra time and the rules of the shootout.
    public class CompetitionTests
    {
        static string Read(string f) => File.ReadAllText(Path.Combine(TestUtil.RepoRoot, "data", f));
        static readonly ClubDatabase Db = ClubDatabase.FromJson(Read("teams/clubs.json"), Read("teams/formations.json"));
        static string[] Ids(int n) => Db.Clubs.Take(n).Select(c => c.Id).ToArray();
        static MatchScore S(int h, int a, int hp = 0, int ap = 0) => new MatchScore { Home = h, Away = a, HomePenalties = hp, AwayPenalties = ap };

        // ---- fixtures

        [TestCase(4, false)] [TestCase(5, false)] [TestCase(8, true)] [TestCase(16, true)] [TestCase(20, true)]
        public void RoundRobinIsFair(int n, bool twice)
        {
            var ids = Enumerable.Range(0, n).Select(i => "c" + i).ToArray();
            var all = Schedule.RoundRobin(ids, twice);
            Assert.AreEqual(n * (n - 1) / (twice ? 1 : 2), all.Count);
            Assert.That(all.Select(f => twice ? f.Home + ">" + f.Away : string.Join("-", new[] { f.Home, f.Away }.OrderBy(x => x))), Is.Unique, "no pairing is repeated");
            foreach (var r in all.GroupBy(f => f.Round)) Assert.That(r.SelectMany(f => new[] { f.Home, f.Away }), Is.Unique, $"a club plays once in round {r.Key}");
            foreach (var c in ids)
            {
                int home = all.Count(f => f.Home == c), away = all.Count(f => f.Away == c);
                Assert.That(Math.Abs(home - away), Is.LessThanOrEqualTo(twice || n % 2 == 1 ? 0 : 1), c + " home and away");
            }
        }

        // ---- tables

        static Fixture Played(string h, string a, int hg, int ag) { var f = new Fixture { Home = h, Away = a }; f.Record(S(hg, ag)); return f; }
        static string Order(IEnumerable<Fixture> f, params string[] clubs) => string.Join(" ", Standings.Table(clubs, f, 1).Select(r => r.Club));

        [Test] public void TableOrderAndTieBreakers()
        {
            var t = Standings.Table(new[] { "a", "b" }, new[] { Played("a", "b", 2, 2), Played("b", "a", 1, 0) }, 1);
            Assert.AreEqual(("b", 4, 3, 2, 1, 1, 0), (t[0].Club, t[0].Points, t[0].For, t[0].Against, t[0].Won, t[0].Drawn, t[0].Lost));
            Assert.AreEqual("b a c", Order(new[] { Played("a", "c", 1, 0), Played("b", "c", 3, 0) }, "a", "b", "c"), "goal difference");
            Assert.AreEqual("b a c", Order(new[] { Played("a", "c", 1, 0), Played("b", "c", 3, 2) }, "a", "b", "c"), "goals scored");
            // a and b level on points, difference and goals; b won between them.
            var level = new[] { Played("b", "a", 1, 0), Played("a", "c", 1, 0), Played("d", "b", 1, 0), Played("d", "c", 1, 0) };
            Assert.AreEqual("d b a c", Order(level, "a", "b", "c", "d"), "the match between them");
            // Nothing separates them: the lots give the same order whatever order the clubs are listed in.
            Assert.AreEqual(Order(new Fixture[0], "a", "b", "c"), Order(new Fixture[0], "c", "a", "b"));
            Assert.AreEqual(2, Enumerable.Range(1, 20).Select(s => Standings.Table(new[] { "a", "b" }, new Fixture[0], (ulong)s)[0].Club).Distinct().Count(), "and depend on the seed");
        }

        // ---- shootout (Law 10)

        static PenaltyShootout Kicks(string s) { var p = new PenaltyShootout(TeamSide.Away); foreach (char c in s) p.Kick(c == '1'); return p; }

        [Test] public void ShootoutFollowsLaw10()
        {
            Assert.AreEqual(TeamSide.Away, Kicks("").Next);
            Assert.AreEqual(TeamSide.Home, Kicks("1").Next);
            Assert.AreEqual(TeamSide.Away, Kicks("10").Next);
            Assert.IsFalse(Kicks("10101").Over, "3-0, the other team still has three kicks");
            Assert.IsTrue(Kicks("101010").Over, "3-0 after three each cannot be caught");
            Assert.AreEqual(TeamSide.Away, Kicks("101010").Winner);
            Assert.IsFalse(Kicks("111111111").Over, "5-4 with the last kick to come");
            Assert.IsTrue(Kicks("1111111110").Over);
            Assert.IsFalse(Kicks("1111111111").Over, "level after five each");
            Assert.IsFalse(Kicks("1111111111" + "1").Over, "the other team answers");
            Assert.IsTrue(Kicks("1111111111" + "10").Over);
            Assert.AreEqual(TeamSide.Home, Kicks("1111111111" + "00" + "01").Winner);
            Assert.Throws<InvalidOperationException>(() => Kicks("1010101"));
        }

        [Test] public void DecidedShootoutsAreFairAndRepeatable()
        {
            var teams = Db.LineUps(Db.Clubs[0], Db.Clubs[1]);
            int first = 0, goals = 0, kicks = 0; const int N = 2000;
            for (ulong s = 1; s <= N; s++)
            {
                var a = PenaltyShootout.Decide(teams, i => i != 3, s);
                CollectionAssert.AreEqual(a.Kicks, PenaltyShootout.Decide(teams, i => i != 3, s).Kicks);
                if (a.Winner == a.First) first++;
                goals += a.Kicks.Count(k => k); kicks += a.Kicks.Count;
            }
            TestContext.Out.WriteLine($"scored {goals / (double)kicks:0.000}, first team wins {first / (double)N:0.000}");
            Assert.That(goals / (double)kicks, Is.InRange(0.65, 0.85));
            Assert.That(first / (double)N, Is.InRange(0.45, 0.55));
        }

        // ---- extra time

        static MatchSimulation Sim(ulong seed, bool extra, int half = 20)
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = half;
            var s = new MatchSimulation(cfg, seed) { ExtraTime = extra };
            s.Unbind(0);
            return s;
        }

        [Test] public void ALevelKnockoutMatchPlaysExtraTime()
        {
            ulong seed = 1;
            for (; ; seed++)
            {
                var t = Sim(seed, false);
                while (t.Period != Period.FullTime) t.Step(new InputFrame());
                if (t.HomeGoals == t.AwayGoals) break;
            }
            var a = Sim(seed, false); var b = Sim(seed, true);
            var seen = new List<Period>(); var clock = new List<int>();
            b.Events.Subscribe<PeriodChanged>(e => { seen.Add((Period)e.Period); clock.Add(b.ClockSeconds); });
            var report = new MatchReport(b);
            while (a.Period != Period.FullTime)
            {
                Assert.AreEqual(a.StateHash(), b.StateHash(), $"identical until full time (tick {a.Tick})");
                a.Step(new InputFrame()); b.Step(new InputFrame()); report.Observe();
            }
            Assert.IsFalse(a.PlayedExtraTime);
            Assert.AreEqual(Period.ExtraFirst, b.Period);
            Assert.AreEqual(1, b.AttackSign(TeamSide.Home));
            Assert.AreEqual(91, report.Minute);
            Assert.AreEqual(Restart.KickOff, b.LastRestart.Type); Assert.AreEqual(TeamSide.Home, b.LastRestart.Team);
            int start = b.Tick;
            while (b.Period == Period.ExtraFirst) b.Step(new InputFrame());
            Assert.AreEqual(b.HalfTicks / 3, b.Tick - start, "15 minutes");
            Assert.AreEqual(-1, b.AttackSign(TeamSide.Home), "teams change ends"); Assert.AreEqual(TeamSide.Away, b.LastRestart.Team);
            while (b.Period != Period.FullTime) b.Step(new InputFrame());
            Assert.AreEqual(120, report.Minute);
            CollectionAssert.AreEqual(new[] { Period.SecondHalf, Period.ExtraFirst, Period.ExtraSecond, Period.FullTime }, seen);
            CollectionAssert.AreEqual(new[] { 2700, 5400, 6300, 7200 }, clock);
            var score = HeadlessMatch.Score(b, seed);
            Assert.IsTrue(score.ExtraTime); Assert.AreEqual(score.Home == score.Away, score.Shootout);
        }

        [Test] public void AWonKnockoutMatchEndsAfter90Minutes()
        {
            var s = Sim(1, true, 5);
            s.AiEnabled = false;
            for (int i = 0; i < 22; i++) s.Players[i].Pos = new Vec3(i < 11 ? -20f : 20f, 0f, 30f);
            s.Ball.Place(new Vec3(s.HalfLength + 0.6f, 0.5f, 0f));
            while (s.Period != Period.FullTime) s.Step(new InputFrame());
            Assert.AreEqual(1, s.HomeGoals); Assert.IsFalse(s.PlayedExtraTime); Assert.AreEqual(5400, s.ClockSeconds);
        }

        // ---- tournaments

        static void PlayRound(Contest t, Func<Fixture, MatchScore> play) { int r = t.Round; foreach (var f in t.InRound(r).ToList()) t.Record(f, play(f)); }

        [TestCase(4, 2)] [TestCase(8, 3)] [TestCase(16, 4)]
        public void CupBracketAdvances(int n, int rounds)
        {
            var t = new Tournament(TournamentFormat.Cup, Ids(n), Ids(n)[0], 7);
            Assert.AreEqual(rounds, t.Rounds);
            CollectionAssert.AreEquivalent(Ids(n), t.Clubs);
            Assert.That(Enumerable.Range(1, 20).Select(s => string.Join(",", new Tournament(TournamentFormat.Cup, Ids(n), Ids(n)[0], (ulong)s).Clubs)).Distinct().Count(), Is.GreaterThan(5), "the draw follows the seed");
            while (!t.Over)
            {
                int r = t.Round; var f = t.InRound(r).ToList();
                Assert.AreEqual(n >> r, 2 * f.Count); Assert.AreEqual(n >> r, t.ClubsIn(r)); Assert.IsTrue(f.All(x => x.Knockout));
                // Wins by goals, on penalties at home, on penalties away.
                for (int i = 0; i < f.Count; i++) t.Record(f[i], i % 3 == 0 ? S(0, 2) : i % 3 == 1 ? S(1, 1, 4, 3) : S(1, 1, 2, 4));
                var next = t.InRound(r + 1).ToList();
                Assert.AreEqual(t.Over ? 0 : f.Count / 2, next.Count);
                for (int i = 0; i < next.Count; i++) Assert.AreEqual((f[2 * i].Winner, f[2 * i + 1].Winner), (next[i].Home, next[i].Away));
            }
            Assert.AreEqual(t.InRound(rounds - 1).Single().Away, t.Champion);
        }

        [TestCase(8)] [TestCase(16)]
        public void GroupsThenCup(int n)
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var rng = new DetRng(seed);
                var t = new Tournament(TournamentFormat.GroupsThenCup, Ids(n), Ids(n)[0], seed);
                for (int r = 0; r < 3; r++)
                {
                    Assert.AreEqual(n / 2, t.InRound(r).Count()); Assert.IsTrue(t.HumanIn);
                    PlayRound(t, f => S(rng.Range(0, 4), rng.Range(0, 4)));
                }
                var q = t.InRound(3).ToList();
                Assert.AreEqual(n / 2, 2 * q.Count);
                int G(string c) => Array.IndexOf(t.Clubs, c) / 4;
                for (int g = 0; g < t.Groups; g++)
                {
                    var table = t.Table(g);
                    Assert.AreEqual(6, table.Sum(x => x.Played) / 2);
                    Assert.AreEqual(1, q.Count(f => f.Home == table[0].Club), "a group winner is drawn first");
                    Assert.AreEqual(1, q.Count(f => f.Away == table[1].Club));
                    if (n == 16) Assert.AreNotEqual(q.FindIndex(f => f.Has(table[0].Club)) / 2, q.FindIndex(f => f.Has(table[1].Club)) / 2, "the two meet again only in the final");
                }
                Assert.IsTrue(q.All(f => G(f.Home) != G(f.Away)));
                Assert.AreEqual(q.Any(f => f.Has(t.Human)), t.HumanIn);
                while (!t.Over) PlayRound(t, f => S(1, 0));
                Assert.IsNotNull(t.Champion);
            }
        }

        [Test] public void TheHumansMatchAndElimination()
        {
            var t = new Tournament(TournamentFormat.Cup, Ids(8), Ids(8)[2], 3);
            var mine = t.Mine;
            Assert.IsTrue(mine.Has(t.Human)); Assert.AreEqual(3, t.Others.Count);
            Assert.Throws<InvalidOperationException>(() => t.Record(mine, S(1, 1)), "a knockout match needs a winner");
            t.Record(mine, mine.Home == t.Human ? S(0, 1) : S(1, 0));
            Assert.IsNull(t.Mine); Assert.IsFalse(t.HumanIn); Assert.AreEqual(0, t.Round, "the others still play");
            foreach (var f in t.Others) t.Record(f, S(2, 0));
            Assert.AreEqual(1, t.Round); Assert.IsNull(t.Mine);
            Assert.Throws<InvalidOperationException>(() => t.Record(mine, S(1, 0)));
        }

        [Test] public void AWholeTournamentRunsHeadlessAndRepeats()
        {
            string Run(bool parallel)
            {
                var t = new Tournament(TournamentFormat.GroupsThenCup, Ids(16), Ids(16)[0], 2026);
                while (!t.Over)
                {
                    var f = t.InRound(t.Round).ToList(); var s = new MatchScore[f.Count];
                    var cfg = f.Select(_ => { var c = TestUtil.LoadConfig(); c.Clock.MatchHalfSeconds = 300; return c; }).ToArray();
                    if (parallel) Parallel.For(0, f.Count, i => s[i] = HeadlessMatch.Play(cfg[i], Db, f[i]));
                    else for (int i = 0; i < f.Count; i++) s[i] = HeadlessMatch.Play(cfg[i], Db, f[i]);
                    for (int i = 0; i < f.Count; i++) t.Record(f[i], s[i]);
                }
                Assert.AreEqual(24 + 7, t.Fixtures.Count);
                return string.Join("\n", t.Fixtures.Select(x => $"r{x.Round} {x.Home} {x.Score.Home}-{x.Score.Away}{(x.Score.ExtraTime ? " aet" : "")}{(x.Score.Shootout ? $" p{x.Score.HomePenalties}-{x.Score.AwayPenalties}" : "")} {x.Away}")) + "\nchampion " + t.Champion;
            }
            string a = Run(true);
            TestContext.Out.WriteLine(a);
            Assert.AreEqual(a, Run(false), "the same results in any order");
        }

        // ---- leagues

        [TestCase(4, false, 3)] [TestCase(5, true, 10)] [TestCase(20, true, 38)]
        public void LeagueRoundsAndTable(int n, bool twice, int rounds)
        {
            var t = new League(Ids(n), Ids(n)[1], 11, twice);
            Assert.AreEqual(rounds, t.Rounds); CollectionAssert.AreEquivalent(Ids(n), t.Clubs);
            Assert.Throws<InvalidOperationException>(() => t.Record(t.InRound(1).First(), S(0, 0)), "rounds are played in order");
            var rng = new DetRng(3);
            while (!t.Over)
            {
                Assert.IsTrue(t.HumanIn); Assert.IsNull(t.Champion);
                Assert.IsTrue(t.InRound(t.Round).All(f => !f.Knockout));
                PlayRound(t, f => S(rng.Range(0, 4), rng.Range(0, 4)));
            }
            var table = t.Table();
            Assert.IsTrue(table.All(r => r.Played == (n - 1) * (twice ? 2 : 1)));
            Assert.AreEqual(0, table.Sum(r => r.Difference)); Assert.AreEqual(table.Sum(r => r.Won), table.Sum(r => r.Lost));
            Assert.That(table.Select(r => r.Points), Is.Ordered.Descending);
            Assert.AreEqual(table[0].Club, t.Champion); Assert.IsFalse(t.HumanIn);
        }

        [Test] public void PointsForAWinAreARule()
        {
            var two = new League(Ids(4), Ids(4)[0], 1, false, 2);
            while (!two.Over) PlayRound(two, f => S(1, 0));
            Assert.IsTrue(two.Table().All(r => r.Points == 2 * r.Won + r.Drawn)); Assert.AreEqual(12, two.Table().Sum(r => r.Points));
            Assert.Throws<ArgumentException>(() => new League(Ids(3), Ids(3)[0], 1));
        }

        [Test] public void AWholeSeasonRunsHeadlessAndRepeats()
        {
            string Run()
            {
                var t = new League(Ids(20), Ids(20)[0], 2026);
                while (!t.Over)
                {
                    var f = t.InRound(t.Round).ToList(); var s = new MatchScore[f.Count];
                    var cfg = f.Select(_ => { var c = TestUtil.LoadConfig(); c.Clock.MatchHalfSeconds = 300; return c; }).ToArray();
                    Parallel.For(0, f.Count, i => s[i] = HeadlessMatch.Play(cfg[i], Db, f[i]));
                    for (int i = 0; i < f.Count; i++) t.Record(f[i], s[i]);
                }
                Assert.AreEqual(380, t.Fixtures.Count);
                return string.Join("\n", t.Table().Select((r, i) => $"{i + 1,2} {r.Club,-16} {r.Played} {r.Won} {r.Drawn} {r.Lost} {r.For}:{r.Against} {r.Points}"));
            }
            string a = Run();
            TestContext.Out.WriteLine(a);
            Assert.AreEqual(a, Run());
        }

        [Test, Explicit("timing and scores at several half lengths")]
        public void HeadlessCost()
        {
            foreach (int half in new[] { 300, 900, 2700 })
            {
                var sw = System.Diagnostics.Stopwatch.StartNew(); int goals = 0, level = 0; const int N = 12;
                for (int i = 0; i < N; i++)
                {
                    var c = TestUtil.LoadConfig(); c.Clock.MatchHalfSeconds = half;
                    var s = HeadlessMatch.Play(c, Db, new Fixture { Home = Db.Clubs[i].Id, Away = Db.Clubs[i + 3].Id, Seed = (ulong)i });
                    goals += s.Home + s.Away; if (s.Home == s.Away) level++;
                }
                TestContext.Out.WriteLine($"half {half} s: {sw.ElapsedMilliseconds / N} ms a match, {goals / (double)N:0.0} goals, {level}/{N} draws");
            }
        }
    }
}
