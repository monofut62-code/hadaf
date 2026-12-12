using System;
using System.Linq;
using Hadaf.Sim.Ball;
using Hadaf.Sim.Data;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// M2 P5 tackling (GDD §5.1) and P6 match flow (GDD §5.1 goals, restarts, Laws 7 and 8).
    public class TackleFlowTests
    {
        const int Tackler = 5, Dribbler = 15;    // Home tackles an Away player

        static MatchSimulation Pitch(SimConfig cfg = null)
        {
            var sim = new MatchSimulation(cfg ?? TestUtil.LoadConfig(), 21) { AutoSwitch = false, AiEnabled = false, RefereeSightOverride = 1f };
            for (int i = 0; i < 22; i++) { sim.Players[i].Pos = new Vec3(i < 11 ? -75f : 75f, 0f, 45f); sim.Players[i].Vel = Vec3.Zero; }
            sim.Ball.Place(new Vec3(0f, sim.Ball.Radius, 20f));
            sim.Step(new InputFrame());                                      // ball off the kick-off spot: in play
            return sim;
        }

        /// The Away dribbler at <paramref name="at"/> facing +X with the ball 0.45 m ahead, in possession.
        static void Dribbling(MatchSimulation sim, Vec3 at)
        {
            sim.Players[Dribbler].Pos = at; sim.Players[Dribbler].Heading = 0f;
            sim.Ball.Place(at + new Vec3(0.45f, sim.Ball.Radius, 0f));
            sim.SetControl(1, Dribbler);
            sim.Step(new InputFrame { Commands = new[] { PlayerCommand.FromStick(1, 0.2f, 0f) } });
            Assert.AreEqual(Dribbler, sim.Possessor, "setup: dribbler in possession");
        }

        static void Press(MatchSimulation sim, Vec3 pos, float heading, ActionButtons b, Vec3? vel = null)
        {
            sim.Players[Tackler].Pos = pos; sim.Players[Tackler].Heading = heading; sim.Players[Tackler].Vel = vel ?? Vec3.Zero;
            sim.SetControl(0, Tackler);
            var m = MatchSimulation.Dir(heading) * 0.5f;
            sim.Step(new InputFrame { Commands = new[] { PlayerCommand.FromStick(0, m.X, m.Z, b), PlayerCommand.FromStick(1, 0f, 0f) } });
        }

        static TackleAttempted LastTackle(MatchSimulation sim) => sim.Events.Journal.OfType<TackleAttempted>().Last();

        // ---- GDD §5.1 tackling ----

        [Test] public void StandingTackleInsideTheWindowWinsTheBall()
        {
            var sim = Pitch();
            Dribbling(sim, new Vec3(0f, 0f, 0f));
            Vec3 ball = sim.Ball.Pos.Flat;
            Press(sim, ball + new Vec3(0.6f, 0f, 0f), 3.14159f, ActionButtons.Tackle);   // from the front, ball in reach
            var t = LastTackle(sim);
            Assert.IsTrue(t.WonBall); Assert.IsFalse(t.Sliding); Assert.AreEqual(Dribbler, t.TargetId);
            Assert.AreEqual(0, sim.Events.Count<FoulCommitted>());
            for (int k = 0; k < 30 && sim.Possessor != Tackler; k++) sim.Step(new InputFrame());
            Assert.AreEqual(Tackler, sim.Possessor, "the tackler comes away with the ball");
        }

        [Test] public void StandingTackleOutOfReachMissesWithoutAFoul()
        {
            var sim = Pitch();
            Dribbling(sim, new Vec3(0f, 0f, 0f));
            Vec3 ball = sim.Ball.Pos.Flat;
            float reach = MatchSimulation.StandingReach(sim.Attr(Tackler));
            Press(sim, ball + new Vec3(reach + 0.3f, 0f, 0.0f), 3.14159f, ActionButtons.Tackle);   // timing: ball not yet in reach
            Assert.IsFalse(LastTackle(sim).WonBall);
            Assert.AreEqual(0, sim.Events.Count<FoulCommitted>());
            Assert.AreEqual(Dribbler, sim.Possessor);
        }

        [Test] public void MistimedTackleFromBehindIsAFoulAndGivesADirectFreeKick()
        {
            var sim = Pitch();
            var at = new Vec3(-5f, 0f, 10f);
            Dribbling(sim, at);
            Press(sim, sim.Players[Dribbler].Pos - new Vec3(0.7f, 0f, 0f), 0f, ActionButtons.Tackle);   // from behind
            Assert.AreEqual(1, sim.Events.Count<FoulCommitted>());
            var f = sim.Events.Journal.OfType<FoulCommitted>().Last();
            Assert.AreEqual(Tackler, f.OffenderId); Assert.AreEqual(Dribbler, f.VictimId);
            Assert.AreEqual(Restart.FreeKickDirect, sim.LastRestart.Type);
            Assert.AreEqual(TeamSide.Away, sim.LastRestart.Team);
            Assert.AreEqual(sim.Players[Dribbler].Pos.X, sim.LastRestart.Spot.X, 0.3f, "at the place of the offence");
        }

        [Test] public void FoulInsideOwnPenaltyAreaGivesAPenalty()
        {
            var sim = Pitch();
            float hl = sim.HalfLength;                                       // Home defends -X in the first half
            Dribbling(sim, new Vec3(-hl + 10f, 0f, 4f));
            Press(sim, sim.Players[Dribbler].Pos - new Vec3(0.7f, 0f, 0f), 0f, ActionButtons.Tackle);
            Assert.AreEqual(Restart.Penalty, sim.LastRestart.Type);
            Assert.AreEqual(TeamSide.Away, sim.LastRestart.Team);
            Assert.AreEqual(-hl + sim.Config.Rules.PenaltyMarkDistance, sim.LastRestart.Spot.X, 1e-3f);
            Assert.AreEqual(0f, sim.LastRestart.Spot.Z, 1e-3f);
        }

        [Test] public void SlidingTackleThatPlaysTheBallFirstIsFair()
        {
            var sim = Pitch();
            Dribbling(sim, new Vec3(0f, 0f, 0f));
            var ball = sim.Ball.Pos.Flat;
            Press(sim, ball + new Vec3(2.2f, 0f, 0f), 3.14159f, ActionButtons.SlideTackle, new Vec3(-6f, 0f, 0f));   // from the front
            for (int k = 0; k < MatchSimulation.SlideTicks; k++) sim.Step(new InputFrame());
            Assert.IsTrue(sim.Events.Journal.OfType<TackleAttempted>().Any(t => t.Sliding && t.WonBall));
            Assert.AreEqual(0, sim.Events.Count<FoulCommitted>());
        }

        [Test] public void SlidingTackleFromBehindIsAFoul()
        {
            var sim = Pitch();
            Dribbling(sim, new Vec3(0f, 0f, 0f));
            Press(sim, sim.Players[Dribbler].Pos - new Vec3(2.0f, 0f, 0f), 0f, ActionButtons.SlideTackle, new Vec3(6f, 0f, 0f));
            for (int k = 0; k < MatchSimulation.SlideTicks && sim.Events.Count<FoulCommitted>() == 0; k++) sim.Step(new InputFrame());
            Assert.AreEqual(1, sim.Events.Count<FoulCommitted>());
            Assert.IsTrue(LastTackle(sim).Sliding);
        }

        // ---- Restarts are taken by the awarded team ----

        [Test] public void OnlyTheAwardedTeamCanTakeARestart()
        {
            var sim = Pitch();
            sim.Ball.Place(new Vec3(10f, sim.Ball.Radius, sim.HalfWidth + 1f));
            sim.Step(new InputFrame());                                      // out: throw-in to Away (nobody touched it: team defending that half)
            Assert.IsTrue(sim.RestartPending);
            var r = sim.LastRestart;
            int opponent = r.Team == TeamSide.Away ? 5 : 15, taker = r.Team == TeamSide.Away ? 15 : 5;
            sim.Players[opponent].Pos = r.Spot.Flat - new Vec3(0f, 0f, Math.Sign(r.Spot.Z) * 0.5f);
            sim.SetControl(0, opponent);
            sim.Step(new InputFrame { Commands = new[] { PlayerCommand.FromStick(0, 0f, -Math.Sign(r.Spot.Z), ActionButtons.Pass) } });
            Assert.IsTrue(sim.RestartPending, "the opponents may not play it");
            Assert.AreEqual(r.Spot.X, sim.Ball.Pos.X, 1e-4f);
            sim.Players[opponent].Pos = new Vec3(0f, 0f, -20f);
            sim.Players[taker].Pos = r.Spot.Flat - new Vec3(0f, 0f, Math.Sign(r.Spot.Z) * 0.5f);
            sim.SetControl(1, taker);
            for (int k = 0; k < 20; k++) sim.Step(new InputFrame());
            sim.Step(new InputFrame { Commands = new[] { PlayerCommand.FromStick(1, 0f, -Math.Sign(r.Spot.Z), ActionButtons.Pass) } });
            Assert.IsFalse(sim.RestartPending, "taken by the awarded team");
        }

        // ---- Law 7 and 8: halves, ends, full time ----

        [Test] public void MatchRunsTwoHalvesChangesEndsAndStopsAtFullTime()
        {
            var cfg = TestUtil.LoadConfig();
            cfg.Clock.MatchHalfSeconds = 20;
            var sim = new MatchSimulation(cfg, 5);
            sim.Unbind(0);
            Assert.AreEqual(1, sim.AttackSign(TeamSide.Home));
            for (int t = 0; t < sim.HalfTicks; t++) sim.Step(new InputFrame());
            Assert.AreEqual(Period.SecondHalf, sim.Period);
            Assert.AreEqual(-1, sim.AttackSign(TeamSide.Home), "teams change ends");
            Assert.AreEqual(Restart.KickOff, sim.LastRestart.Type);
            Assert.AreEqual(TeamSide.Away, sim.LastRestart.Team, "the other team kicks off the second half");
            Assert.IsTrue(sim.Players.Take(11).All(p => p.Pos.X >= 0f) && sim.Players.Skip(11).All(p => p.Pos.X <= 0f), "each team in its own (new) half");
            for (int t = 0; t < sim.HalfTicks; t++) sim.Step(new InputFrame());
            Assert.AreEqual(Period.FullTime, sim.Period);
            Assert.AreEqual(2, sim.Events.Count<PeriodChanged>());
            var frozen = sim.Ball.Pos;
            for (int t = 0; t < 60; t++) sim.Step(new InputFrame());
            Assert.AreEqual(frozen, sim.Ball.Pos, "nothing moves after full time");
        }

        [Test] public void SecondHalfGoalCountsForTheTeamAttackingThatEnd()
        {
            var cfg = TestUtil.LoadConfig();
            cfg.Clock.MatchHalfSeconds = 5;
            var sim = new MatchSimulation(cfg, 6) { AiEnabled = false };
            for (int t = 0; t < sim.HalfTicks; t++) sim.Step(new InputFrame());
            Assert.AreEqual(Period.SecondHalf, sim.Period);
            for (int i = 0; i < 22; i++) sim.Players[i].Pos = new Vec3(i < 11 ? -20f : 20f, 0f, 30f);
            sim.Ball.Place(new Vec3(-sim.HalfLength - 0.6f, 0.5f, 0f));      // -X goal: Home attacks it now
            sim.Step(new InputFrame());
            Assert.AreEqual(1, sim.HomeGoals); Assert.AreEqual(0, sim.AwayGoals);
            Assert.AreEqual(TeamSide.Away, sim.LastRestart.Team, "the team that conceded kicks off");
        }

        // ---- GDD §5.1 goals: 0 misses in 10,000 randomised shots ----

        [Test] public void GoalDetectionHasNoMissesInTenThousandRandomisedShots()
        {
            var cfg = TestUtil.LoadConfig();
            float hl = cfg.Rules.PitchLength / 2f, hw = cfg.Rules.PitchWidth / 2f, gw = cfg.Rules.GoalWidth / 2f, gh = cfg.Rules.GoalHeight;
            var rng = new DetRng(4242);
            int goals = 0, mismatches = 0;
            const int N = 10000;
            for (int k = 0; k < N; k++)
            {
                var sim = Pitch(cfg);
                float side = rng.NextFloat() < 0.5f ? 1f : -1f;
                var from = new Vec3(side * (hl - rng.Range(3f, 35f)), rng.Range(0.11f, 1.5f), rng.Range(-20f, 20f));
                var aim = new Vec3(side * hl, rng.Range(0f, 3.4f), rng.Range(-gw - 1.5f, gw + 1.5f));
                var v = (aim - from).Normalized * rng.Range(8f, 35f);
                var w = new Vec3(rng.Range(-30f, 30f), rng.Range(-30f, 30f), rng.Range(-30f, 30f));
                sim.Ball.Pos = from; sim.Ball.Vel = v; sim.Ball.Spin = w;
                var oracle = new BallModel(cfg, "dry"); oracle.CopyStateFrom(sim.Ball);
                int before = sim.Events.Count<GoalScored>();
                // Oracle at the ball rate (120 Hz): the first of "whole ball over the line between the posts and under
                // the bar" or "whole ball out elsewhere" or 6 s.
                bool oracleGoal = false;
                for (int s = 0; s < 720; s++)
                {
                    oracle.Step(cfg.Clock.BallDt);
                    var p = oracle.Pos;
                    if (Math.Abs(p.X) > hl + oracle.Radius && Math.Abs(p.Z) < gw && p.Y < gh) { oracleGoal = true; break; }
                    if (Math.Abs(p.X) > hl + oracle.Radius || Math.Abs(p.Z) > hw + oracle.Radius) break;
                }
                for (int t = 0; t < 360 && sim.Events.Count<GoalScored>() == before && sim.Events.Count<BallOutOfPlay>() == 0; t++)
                    sim.Step(new InputFrame());
                bool simGoal = sim.Events.Count<GoalScored>() > before;
                if (simGoal) goals++;
                if (simGoal != oracleGoal)
                {
                    mismatches++;
                    if (mismatches <= 5) TestContext.WriteLine($"  mismatch {k}: sim goal {simGoal}, oracle goal {oracleGoal}, from {from.X:0.00},{from.Y:0.00},{from.Z:0.00} v {v.X:0.0},{v.Y:0.0},{v.Z:0.0}, sim ball {sim.Ball.Pos.X:0.00},{sim.Ball.Pos.Y:0.00},{sim.Ball.Pos.Z:0.00}, oracle {oracle.Pos.X:0.00},{oracle.Pos.Y:0.00},{oracle.Pos.Z:0.00}");
                }
            }
            TestContext.WriteLine($"{N} randomised shots: {goals} goals, {mismatches} disagreements with the 120 Hz Law 10 oracle");
            Assert.Greater(goals, 1000, "the sample includes many goals");
            Assert.AreEqual(0, mismatches);
        }
    }
}
