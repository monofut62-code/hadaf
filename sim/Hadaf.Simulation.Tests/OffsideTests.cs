using System.Linq;
using Hadaf.Sim.Data;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// M3 P1: Law 11 offside. Authored scenarios: offside position judged at the moment a teammate touches the ball,
    /// offence only on involvement, indirect free kick at the offender's position, no offence directly from a
    /// throw-in, goal kick or corner, and resets by a deliberate play of an opponent but not by a save.
    public class OffsideTests
    {
        const int Passer = 5, Receiver = 9, Mate = 7;           // Home attackers (attack +X in the first half)
        const int AwayKeeper = 11, D1 = 12, D2 = 13;            // Away defenders

        /// Home parked deep in its own half, Away parked in the Home half (behind play, so never the deepest
        /// defenders); the Away keeper on its line at x = 50. Referee sees everything.
        static MatchSimulation Pitch(SimConfig cfg = null)
        {
            var sim = new MatchSimulation(cfg ?? TestUtil.LoadConfig(), 31) { AutoSwitch = false, AiEnabled = false, RefereeSightOverride = 1f };
            Park(sim);
            sim.Ball.Place(new Vec3(-30f, sim.Ball.Radius, 30f));
            sim.Step(new InputFrame());                          // ball off the kick-off spot: in play
            return sim;
        }

        static void Park(MatchSimulation sim)
        {
            int sg = sim.AttackSign(TeamSide.Home);
            for (int i = 0; i < 22; i++)
            {
                float x = i < 11 ? -48f : -20f;
                sim.Players[i].Pos = new Vec3(x * sg, 0f, -30f + (i % 11) * 5f);
                sim.Players[i].Vel = Vec3.Zero;
            }
            sim.Players[AwayKeeper].Pos = new Vec3(50f * sg, 0f, 0f);
        }

        static void At(MatchSimulation sim, int id, float x, float z = 0f) { sim.Players[id].Pos = new Vec3(x, 0f, z); sim.Players[id].Vel = Vec3.Zero; }

        /// The ball arrives at the player's feet and it plays it (a touch through the normal possession code).
        static void Touch(MatchSimulation sim, int id)
        {
            var p = sim.Players[id].Pos;
            sim.Ball.Place(new Vec3(p.X + 0.3f, sim.Ball.Radius, p.Z));
            sim.Step(new InputFrame());
        }

        static bool Called(MatchSimulation sim) => sim.Events.Journal.OfType<OffsideCalled>().Any();

        // ---- Offside position (Law 11.1), judged at the passer's touch ----

        /// passerX, receiverX, D1 x, D2 x (or -20 = parked), keeper x, expected offside position.
        [TestCase(10f, 35f, 30f, -20f, 50f, true, TestName = "Ahead of the second-last defender")]
        [TestCase(10f, 30f, 30f, -20f, 50f, false, TestName = "Level with the second-last defender is onside")]
        [TestCase(10f, 29.9f, 30f, -20f, 50f, false, TestName = "Just behind the second-last defender")]
        [TestCase(10f, 30.2f, 30f, -20f, 50f, true, TestName = "Just ahead of the second-last defender")]
        [TestCase(-15f, -5f, -10f, -20f, 50f, false, TestName = "In own half is never offside")]
        [TestCase(-15f, 0f, -10f, -20f, 50f, false, TestName = "On the halfway line counts as own half")]
        [TestCase(-15f, 0.5f, -10f, -20f, 50f, true, TestName = "Just into the opponents half beyond the line")]
        [TestCase(40f, 38f, 30f, -20f, 50f, false, TestName = "Behind the ball is onside")]
        [TestCase(10f, 30f, 45f, -20f, 20f, true, TestName = "Keeper out of goal is the second-last opponent")]
        [TestCase(10f, 31f, 30f, 30f, 50f, true, TestName = "Two defenders level, attacker ahead")]
        [TestCase(10f, 30f, 30f, 30f, 50f, false, TestName = "Two defenders level, attacker level")]
        [TestCase(10f, 42f, 40f, 45f, -20f, true, TestName = "Keeper up the pitch, two defenders deep")]
        [TestCase(10f, 38f, 40f, 45f, -20f, false, TestName = "Keeper up the pitch, attacker behind both defenders")]
        [TestCase(10f, 49f, 48f, -20f, 50f, true, TestName = "Deep, near the goal line")]
        [TestCase(10f, 51f, 52f, -20f, 50f, true, TestName = "Defender on the line, keeper second-last, attacker beyond keeper")]
        [TestCase(10f, 49.5f, 52f, -20f, 50f, false, TestName = "Defender on the line, attacker behind the keeper")]
        public void OffsidePosition(float passerX, float receiverX, float d1, float d2, float keeper, bool expected)
        {
            var sim = Pitch();
            At(sim, AwayKeeper, keeper); At(sim, D1, d1, 20f); At(sim, D2, d2, -20f);
            At(sim, Passer, passerX, 8f); At(sim, Receiver, receiverX, -8f);
            Touch(sim, Passer);
            Assert.AreEqual(Passer, sim.LastTouchPlayer, "setup: passer touched");
            Assert.AreEqual(expected, sim.InOffsidePosition(Receiver));
        }

        // ---- Offence on involvement (Law 11.2) and the restart (Law 11.4) ----

        static MatchSimulation Standard(out float rx)
        {
            var sim = Pitch();
            At(sim, D1, 30f, 20f); rx = 35f;
            At(sim, Passer, 10f, 8f); At(sim, Receiver, rx, -8f); At(sim, Mate, 20f, 0f);
            Touch(sim, Passer);
            return sim;
        }

        [Test] public void InvolvementIsAnOffenceAndGivesAnIndirectFreeKick()
        {
            var sim = Standard(out float rx);
            int passTick = sim.Tick;
            Touch(sim, Receiver);
            var e = sim.Events.Journal.OfType<OffsideCalled>().Single();
            Assert.AreEqual(Receiver, e.OffenderId);
            Assert.AreEqual(passTick, e.PassTick, "judged at the teammate's touch");
            Assert.AreEqual(Restart.FreeKickIndirect, sim.LastRestart.Type);
            Assert.AreEqual(TeamSide.Away, sim.LastRestart.Team);
            Assert.That(sim.LastRestart.Spot.X, Is.EqualTo(rx).Within(0.01f), "at the offender's position");
            Assert.That(sim.LastRestart.Spot.Z, Is.EqualTo(-8f).Within(0.01f));
            Assert.IsTrue(sim.RestartPending);
            Assert.AreNotEqual(Receiver, sim.Possessor, "the offender's touch does not count");
        }

        [Test] public void OffsidePositionAloneIsNoOffence()
        {
            var sim = Standard(out _);
            Assert.IsTrue(sim.InOffsidePosition(Receiver));
            Touch(sim, Mate);                                   // an onside teammate plays the ball
            Assert.IsFalse(Called(sim));
            Assert.AreEqual(Mate, sim.Possessor);
        }

        [Test] public void JudgedAtThePassNotAtReception_RunningBackDoesNotHelp()
        {
            var sim = Standard(out _);
            At(sim, Receiver, 20f, -8f);                        // back in an onside position before receiving
            Touch(sim, Receiver);
            Assert.IsTrue(Called(sim));
        }

        [Test] public void OnsideAtThePass_RunningBeyondTheLineIsFine()
        {
            var sim = Pitch();
            At(sim, D1, 30f, 20f); At(sim, Passer, 10f, 8f); At(sim, Receiver, 25f, -8f);
            Touch(sim, Passer);
            Assert.IsFalse(sim.InOffsidePosition(Receiver));
            At(sim, Receiver, 40f, -8f);
            Touch(sim, Receiver);
            Assert.IsFalse(Called(sim));
            Assert.AreEqual(Receiver, sim.Possessor);
        }

        [Test] public void ThePasserItselfIsNeverOffside()
        {
            var sim = Pitch();
            At(sim, D1, 30f, 20f); At(sim, Passer, 40f, 0f);
            Touch(sim, Passer);
            Assert.IsFalse(sim.InOffsidePosition(Passer));
            for (int t = 0; t < 10; t++) sim.Step(new InputFrame());
            Touch(sim, Passer);
            Assert.IsFalse(Called(sim));
        }

        [Test] public void DeliberatePlayByADefenderResets()
        {
            var sim = Standard(out _);
            At(sim, D2, 33f, -20f);
            Touch(sim, D2);                                     // Away plays the ball deliberately
            Assert.IsFalse(sim.InOffsidePosition(Receiver));
            Touch(sim, Receiver);
            Assert.IsFalse(Called(sim));
        }

        [Test] public void SaveByTheKeeperDoesNotReset()
        {
            var sim = Pitch();
            At(sim, D1, 30f, 20f); At(sim, Passer, 10f, 8f); At(sim, Receiver, 40f, -8f);
            Touch(sim, Passer);
            Assert.IsTrue(sim.InOffsidePosition(Receiver));
            var k = sim.Players[AwayKeeper].Pos;
            sim.Ball.Place(new Vec3(k.X - 0.5f, sim.Ball.Radius, k.Z));
            sim.Step(new InputFrame());
            Assert.AreEqual(AwayKeeper, sim.KeeperHolding, "setup: keeper gathers the ball");
            Assert.IsTrue(sim.InOffsidePosition(Receiver), "a save keeps the offside position (Law 11.2)");
        }

        [Test] public void OpponentsAreNeverOffside()
        {
            var sim = Standard(out _);
            At(sim, 20, -40f, 0f);                              // an Away forward deep in the Home half
            Touch(sim, 20);
            Assert.IsFalse(Called(sim));
            Assert.AreEqual(20, sim.Possessor);
        }

        [Test] public void SecondHalfMirrorsTheAttackDirection()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 1;
            var sim = new MatchSimulation(cfg, 31) { AutoSwitch = false, AiEnabled = false, RefereeSightOverride = 1f };
            while (sim.Period == Period.FirstHalf) sim.Step(new InputFrame());
            cfg.Clock.MatchHalfSeconds = 300;                   // keep the second half going
            Assert.AreEqual(-1, sim.AttackSign(TeamSide.Home));
            Park(sim);
            sim.Ball.Place(new Vec3(30f, sim.Ball.Radius, 30f)); sim.Step(new InputFrame());
            At(sim, D1, -30f, 20f); At(sim, Passer, -10f, 8f); At(sim, Receiver, -35f, -8f);
            Touch(sim, Passer);
            Assert.IsTrue(sim.InOffsidePosition(Receiver));
            Touch(sim, Receiver);
            Assert.IsTrue(Called(sim));
            Assert.That(sim.LastRestart.Spot.X, Is.EqualTo(-35f).Within(0.01f));
        }

        [Test] public void AwayAttackersAreJudgedTowardTheirGoal()
        {
            var sim = Pitch();
            for (int i = 0; i < 11; i++) At(sim, i, 45f, -30f + i * 5f);    // Home behind the Away attack
            At(sim, 0, -50f); At(sim, 1, -20f, 20f);
            At(sim, 15, -10f, 8f); At(sim, 19, -25f, -8f); At(sim, 18, -15f, -15f);
            Touch(sim, 15);
            Assert.IsTrue(sim.InOffsidePosition(19));
            Assert.IsFalse(sim.InOffsidePosition(18));
            Touch(sim, 19);
            Assert.IsTrue(Called(sim));
            Assert.AreEqual(TeamSide.Home, sim.LastRestart.Team);
        }

        // ---- No offence directly from a throw-in, goal kick or corner (Law 11.3) ----

        /// Restart for Home: the ball crosses <paramref name="outAt"/> last touched by an Away player; then a Home
        /// taker plays it off the spot (human, moving), with the receiver in an offside position.
        static MatchSimulation FromRestart(Restart expected, Vec3 outAt)
        {
            var sim = Pitch();
            At(sim, D1, 30f, 20f); At(sim, Receiver, 40f, -8f);
            At(sim, D2, outAt.X * 0.9f, outAt.Z * 0.9f);
            Touch(sim, D2);
            sim.Ball.Place(new Vec3(outAt.X, sim.Ball.Radius, outAt.Z));
            sim.Step(new InputFrame());
            Assert.AreEqual(expected, sim.LastRestart.Type, "setup: restart");
            Assert.AreEqual(TeamSide.Home, sim.LastRestart.Team);
            At(sim, D2, -20f, -20f);
            var s = sim.LastRestart.Spot;
            At(sim, Passer, s.X - System.Math.Sign(s.X) * 0.4f, s.Z - System.Math.Sign(s.Z) * 0.3f);
            sim.SetControl(0, Passer);
            var to = (sim.Players[Receiver].Pos - sim.Players[Passer].Pos).Flat.Normalized;
            sim.Step(new InputFrame { Commands = new[] { PlayerCommand.FromStick(0, to.X, to.Z, ActionButtons.Pass) } });   // the kick
            sim.Step(new InputFrame());
            if (sim.RestartPending) Assert.Fail($"setup: restart not taken; taker {sim.Players[Passer].Pos.X:F2},{sim.Players[Passer].Pos.Z:F2} ball {sim.Ball.Pos.X:F2},{sim.Ball.Pos.Z:F2} spot {s.X:F2},{s.Z:F2}");
            Assert.AreEqual(Passer, sim.LastTouchPlayer);
            return sim;
        }

        [Test] public void NoOffenceFromAThrowIn()
        {
            var sim = FromRestart(Restart.ThrowIn, new Vec3(20f, 0f, 35f));
            Assert.IsFalse(sim.InOffsidePosition(Receiver));
            Touch(sim, Receiver);
            Assert.IsFalse(Called(sim));
        }

        [Test] public void NoOffenceFromAGoalKick()
        {
            var sim = FromRestart(Restart.GoalKick, new Vec3(-53.5f, 0f, 10f));
            Touch(sim, Receiver);
            Assert.IsFalse(Called(sim));
        }

        /// From a corner the ball is on the goal line, so no attacker can be ahead of it: this checks the flow, the
        /// exemption itself is covered by the throw-in and goal-kick cases.
        [Test] public void NoOffenceFromACorner()
        {
            var sim = FromRestart(Restart.CornerKick, new Vec3(53.5f, 0f, 20f));
            Touch(sim, Receiver);
            Assert.IsFalse(Called(sim));
        }

        [Test] public void TheSecondTouchAfterAThrowInCanBeOffside()
        {
            var sim = FromRestart(Restart.ThrowIn, new Vec3(20f, 0f, 35f));
            At(sim, Mate, 25f, 25f);
            Touch(sim, Mate);                                   // teammate plays it on: a new snapshot
            Assert.IsTrue(sim.InOffsidePosition(Receiver));
            Touch(sim, Receiver);
            Assert.IsTrue(Called(sim));
        }

        // ---- Indirect free kicks (Law 13.1) ----

        /// After an Away offside: Home sets up to defend, Away taker plays the indirect free kick.
        static MatchSimulation AwayIndirectKick(out int taker)
        {
            var sim = Standard(out _);
            Touch(sim, Receiver);
            Assert.AreEqual(Restart.FreeKickIndirect, sim.LastRestart.Type, "setup");
            taker = 16;
            At(sim, Receiver, 0f, -25f);                        // the offender walks away from the spot
            var s = sim.LastRestart.Spot;
            At(sim, taker, s.X + 0.3f, s.Z);
            sim.SetControl(1, taker);
            for (int t = 0; t < 30 && sim.RestartPending; t++)
                sim.Step(new InputFrame { Commands = new[] { PlayerCommand.FromStick(1, -0.6f, 0f) } });
            Assert.IsFalse(sim.RestartPending, "setup: kick taken");
            Assert.AreEqual(taker, sim.LastTouchPlayer);
            return sim;
        }

        static void IntoHomeGoal(MatchSimulation sim)
        {
            sim.Ball.Place(new Vec3(-52.0f, 0.5f, 0f));
            sim.Ball.Vel = new Vec3(-12f, 0f, 0f);
            for (int t = 0; t < 5; t++) sim.Step(new InputFrame());
        }

        [Test] public void IndirectFreeKickStraightIntoGoalIsAGoalKick()
        {
            var sim = AwayIndirectKick(out _);
            sim.Players[0].Pos = new Vec3(-30f, 0f, 30f);       // keeper away from the goal
            IntoHomeGoal(sim);
            Assert.AreEqual(0, sim.AwayGoals, "no goal directly from an indirect free kick");
            Assert.AreEqual(Restart.GoalKick, sim.LastRestart.Type);
            Assert.AreEqual(TeamSide.Home, sim.LastRestart.Team);
        }

        [Test] public void IndirectFreeKickTouchedByAnotherPlayerCanScore()
        {
            var sim = AwayIndirectKick(out int taker);
            sim.Players[0].Pos = new Vec3(-30f, 0f, 30f);
            At(sim, 17, -40f, 5f);
            Touch(sim, 17);
            IntoHomeGoal(sim);
            Assert.AreEqual(1, sim.AwayGoals);
        }

        [Test] public void OffsideCanFollowAnIndirectFreeKick()
        {
            var sim = AwayIndirectKick(out _);
            Assert.IsNotNull(sim);
            // Away attacks -X: put Home's second-last defender at -20 and an Away forward beyond it.
            for (int i = 0; i < 11; i++) At(sim, i, 45f, -30f + i * 5f);
            At(sim, 0, -50f); At(sim, 1, -20f, 20f); At(sim, 19, -30f, -8f); At(sim, 18, 0f, 0f);
            Touch(sim, 18);
            Touch(sim, 19);
            Assert.AreEqual(2, sim.Events.Journal.OfType<OffsideCalled>().Count());
        }

        [Test] public void OffsideIsLoggedByTheEventLog()
        {
            var sim = Standard(out _);
            Touch(sim, Receiver);
            var e = sim.Events.Journal.OfType<OffsideCalled>().Single();
            StringAssert.Contains("Offside", Diagnostics.EventLog.Describe(e, 60));
        }
    }
}
