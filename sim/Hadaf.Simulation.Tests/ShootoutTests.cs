using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hadaf.Sim.AI;
using Hadaf.Sim.Competition;
using Hadaf.Sim.Diagnostics;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// M5 P7: the penalty shootout played kick by kick (Laws 10 and 14).
    public class ShootoutTests
    {
        static string Read(string f) => File.ReadAllText(Path.Combine(TestUtil.RepoRoot, "data", f));
        static readonly ClubDatabase Db = ClubDatabase.FromJson(Read("teams/clubs.json"), Read("teams/formations.json"));

        static MatchSimulation New(ulong seed, string home = "azmira_sporting", string away = "tamarind", int level = 3)
        {
            var sim = new MatchSimulation(TestUtil.LoadConfig(), seed, "dry", Db.LineUps(Db.Find(home), Db.Find(away)));
            foreach (var t in ((FootballBrain)sim.Brain).Teams) t.Difficulty = Difficulty.Of(level);
            sim.Unbind(0);
            sim.StartShootout();
            return sim;
        }

        /// Steps until the kick being taken is decided; `play` gives controller 0's command.
        static bool OneKick(MatchSimulation s, Func<MatchSimulation, PlayerCommand> play = null)
        {
            int n = s.Penalties.Kicks.Count;
            for (int guard = 0; s.Penalties.Kicks.Count == n; guard++)
            {
                Assert.That(guard, Is.LessThan(2000), "a kick always ends");
                s.Step(play == null ? new InputFrame() : new InputFrame { Commands = new[] { play(s) } });
            }
            return s.Penalties.Kicks[n];
        }
        static void ToNext(MatchSimulation s) { while (s.KickStage == KickStage.Decided) s.Step(new InputFrame()); }

        [Test] public void AShootoutRunsByTheLawsAndRepeats()
        {
            (ulong, string) Run(ulong seed)
            {
                var s = New(seed);
                var taken = new List<PenaltyTaken>(); int goals = 0;
                s.Events.Subscribe<PenaltyTaken>(e => taken.Add(e)); s.Events.Subscribe<GoalScored>(e => goals++);
                var report = new MatchReport(s);
                var first = s.Penalties.First;
                for (int guard = 0; s.Period != Period.FullTime; guard++) { Assert.That(guard, Is.LessThan(60000)); s.Step(new InputFrame()); report.Observe(); }
                Assert.That(s.Penalties.Over);
                for (int i = 0; i < taken.Count; i++)
                {
                    Assert.That(taken[i].Side == first, Is.EqualTo(i % 2 == 0), "the teams take turns");
                    Assert.That(taken[i].Scored, Is.EqualTo(s.Penalties.Kicks[i]));
                }
                foreach (var side in taken.GroupBy(t => t.Side)) Assert.That(side.Take(11).Select(t => t.TakerId), Is.Unique, "nobody kicks twice before all have");
                Assert.That(goals + s.HomeGoals + s.AwayGoals + report.Home.Shots + report.Away.Shots, Is.Zero, "kicks are not part of the match");
                var score = HeadlessMatch.Score(s, seed);
                Assert.That((score.HomePenalties, score.AwayPenalties), Is.EqualTo((s.Penalties.Goals(TeamSide.Home), s.Penalties.Goals(TeamSide.Away))));
                return (s.StateHash(), $"{score.HomePenalties}-{score.AwayPenalties} after {taken.Count}");
            }
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var a = Run(seed);
                if (seed <= 5) TestContext.Out.WriteLine(a.Item2);
                Assert.That(Run(seed), Is.EqualTo(a));
            }
        }

        [Test] public void EveryoneStandsWhereLaw14WantsThem()
        {
            var s = New(3);
            for (int kick = 0; kick < 4; kick++)
            {
                while (s.KickStage != KickStage.Flight)
                {
                    if (s.KickStage == KickStage.Ready) Assert.That((s.Ball.Pos - new Vec3(s.HalfLength - 11f, s.Ball.Radius, 0f)).Length, Is.LessThan(0.02f));
                    Assert.That(Math.Abs(s.Players[s.KickKeeper].Pos.X - s.HalfLength), Is.LessThan(0.3f), "the keeper is on the line");
                    Assert.That(s.IsKeeper(s.KickKeeper) && s.Players[s.KickKeeper].Side != s.Players[s.Taker].Side);
                    for (int i = 0; i < 22; i++)
                        if (i != s.Taker && !s.IsKeeper(i)) Assert.That(s.Players[i].Pos.Length, Is.LessThan(9.15f), "the others are in the centre circle");
                    s.Step(new InputFrame());
                }
                OneKick(s); ToNext(s);
            }
        }

        /// Share of kicks that go in: of every team, or of those against `keeper` when controller 0 keeps goal for that team.
        static double Rate(int n, int level, Func<MatchSimulation, PlayerCommand> play = null, TeamSide? keeper = null)
        {
            int scored = 0, taken = 0;
            for (ulong seed = 1; taken < n; seed++)
            {
                var s = New(seed, level: level);
                while (s.Period != Period.FullTime && taken < n)
                {
                    bool counts = !keeper.HasValue || s.Kicking != keeper;
                    if (keeper.HasValue) { if (counts) s.SetControl(0, s.KickKeeper); else s.Unbind(0); }
                    bool goal = OneKick(s, play);
                    if (counts) { taken++; if (goal) scored++; }
                    ToNext(s);
                }
            }
            return scored / (double)taken;
        }

        [Test] public void AboutThreeInFourGoIn()
        {
            double r = Rate(1500, 3);
            TestContext.Out.WriteLine($"AI against AI: {r:0.000}");
            Assert.That(r, Is.InRange(0.68, 0.82));                     // top-level football is about 0.75
        }

        static PlayerCommand Cmd(float x, float z, ActionButtons held = ActionButtons.None, float power = 0.5f) => PlayerCommand.FromStick(0, x, z, held, power);

        [Test] public void TheHumanAimsAndTheBallGoesThere()
        {
            foreach (float z in new[] { -1f, 0f, 1f })
                foreach (float x in new[] { 0f, 1f })
                {
                    int near = 0, n = 0;
                    for (ulong seed = 1; seed <= 40; seed++)
                    {
                        var s = New(seed);
                        s.SetControl(0, s.Taker);
                        while (s.KickStage != KickStage.Flight) s.Step(new InputFrame { Commands = new[] { Cmd(x, z, s.KickTicks >= 70 && s.KickStage == KickStage.Ready ? ActionButtons.Shoot : ActionButtons.None) } });
                        Assert.That(s.KickAim.Z, Is.EqualTo(z * 3.21f).Within(0.03f)); Assert.That(s.KickAim.Y, Is.EqualTo(0.45f + 1.5f * x).Within(0.03f));
                        var v = s.Ball.Vel; float t = (s.HalfLength - s.Ball.Pos.X) / v.X;
                        n++; if (Math.Abs(s.Ball.Pos.Z + v.Z * t - s.KickAim.Z) < 1.1f) near++;
                    }
                    Assert.That(near / (float)n, Is.GreaterThan(0.9f), $"aim {x} {z}");
                }
        }

        [Test] public void TheHumanKeeperSavesWhenHeGoesTheRightWay()
        {
            // Cheating hands: dive to the side the ball is struck to, at once. Then: always the wrong one.
            double Save(int way) => 1 - Rate(400, 3, s => s.KickStage == KickStage.Flight && s.Kicking == TeamSide.Away ? Cmd(0f, way * Math.Sign(s.KickAim.Z)) : default, TeamSide.Home);
            double right = Save(1), wrong = Save(-1), still = 1 - Rate(400, 3, s => default, TeamSide.Home);
            TestContext.Out.WriteLine($"not scored: right way {right:0.00}, wrong way {wrong:0.00}, standing still {still:0.00}");
            Assert.That(right, Is.InRange(0.35, 0.75)); Assert.That(wrong, Is.LessThan(0.3)); Assert.That(right, Is.GreaterThan(still + 0.1));
        }

        [Test] public void AimPowerAndLevelMatter()
        {
            double Taker(float x, float z, float power, int level)
            {
                int scored = 0; const int n = 400;
                for (ulong seed = 1; seed <= n; seed++)
                {
                    var s = New(seed, level: level); s.SetControl(0, s.Taker);
                    if (OneKick(s, k => Cmd(x, z, k.KickStage == KickStage.Ready && k.KickTicks >= 70 ? ActionButtons.Shoot : ActionButtons.None, power))) scored++;
                }
                return scored / (double)n;
            }
            foreach (var (name, x, z) in new[] { ("middle", 0f, 0f), ("half way, low", 0f, 0.5f), ("corner, low", 0f, 1f), ("corner, high", 0.9f, 1f) })
                TestContext.Out.WriteLine($"{name}: " + string.Join("  ", new[] { 0.1f, 0.5f, 0.74f, 1f }.Select(p => $"power {p:0.00} {Taker(x, z, p, 3):0.00}")));
            double easy = Taker(0.2f, 0.6f, 0.5f, 1), hard = Taker(0.2f, 0.6f, 0.5f, 5);
            TestContext.Out.WriteLine($"against the easiest level {easy:0.00}, the hardest {hard:0.00}");
            Assert.That(Taker(0.5f, 0.9f, 0.6f, 3), Is.GreaterThan(Taker(0f, 0.4f, 0.1f, 3) + 0.05), "a good corner beats a soft ball near the keeper");
            Assert.That(easy, Is.GreaterThan(hard));
        }

        [Test] public void AnIdleHumanDoesNotStopTheShootout()
        {
            var s = New(4); s.SetControl(0, s.Taker);
            int from = s.Tick; OneKick(s, _ => default);
            Assert.That(s.Tick - from, Is.InRange(MatchSimulation.KickTimeLimitTicks, MatchSimulation.KickTimeLimitTicks + 400));
        }

        [Test] public void ALevelKnockoutMatchEndsWithTheShootout()
        {
            for (ulong seed = 1; ; seed++)
            {
                var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 30;
                var s = new MatchSimulation(cfg, seed, "dry", Db.LineUps(Db.Find("velmora"), Db.Find("ashforge"))) { ExtraTime = true, ShootoutIfLevel = true };
                s.Unbind(0);
                while (s.Period != Period.FullTime) s.Step(new InputFrame());
                bool level = s.HomeGoals == s.AwayGoals;
                Assert.That(s.Penalties != null, Is.EqualTo(level));
                if (!level) { Assert.That(seed, Is.LessThan(30)); continue; }
                Assert.That(s.PlayedExtraTime && s.Penalties.Over); Assert.That(s.ClockSeconds, Is.EqualTo(7200));
                break;
            }
        }
    }
}
