using System;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// M2 P2: possession, touch-based dribbling, first touch, loose-ball contests (BallControl; GDD §6).
    public class PossessionTests
    {
        const int Me = 5;

        static MatchSimulation NewSim() => new MatchSimulation(TestUtil.LoadConfig(), 9) { AutoSwitch = false, AiEnabled = false };

        static InputFrame Stick(float x, float z, ActionButtons held = ActionButtons.None) =>
            new InputFrame { Commands = new[] { PlayerCommand.FromStick(0, x, z, held) } };

        /// Player 5 at (-35, 25) facing +X with the ball at its feet; everybody else far away.
        static MatchSimulation Setup(byte ballControl = 70, float startSpeed = 0f)
        {
            var sim = NewSim();
            for (int i = 0; i < 22; i++) { sim.Players[i].Pos = new Vec3(40f, 0f, -30f + i * 0.5f); sim.Players[i].Vel = Vec3.Zero; sim.Players[i].Target = sim.Players[i].Pos; }
            var a = PlayerAttributes.Uniform(70); a.BallControl = ballControl;
            sim.Teams.Players[Me].Attr = a;
            sim.Players[Me].Pos = new Vec3(-35f, 0f, 25f); sim.Players[Me].Vel = new Vec3(startSpeed, 0f, 0f); sim.Players[Me].Heading = 0f;
            sim.Ball.Place(new Vec3(-34.6f, sim.Ball.Radius, 25f));
            sim.SetControl(0, Me);
            return sim;
        }

        /// Runs a straight dribble and returns the largest ball lead and whether possession was kept throughout.
        static (float maxLead, bool kept, int touches) Dribble(byte ballControl, bool sprint, int ticks)
        {
            var sim = Setup(ballControl);
            float maxLead = 0f; bool kept = true; int touches = 0;
            for (int t = 0; t < ticks; t++)
            {
                int before = sim.Events.Count<BallTouched>();
                sim.Step(Stick(1f, 0f, sprint ? ActionButtons.Sprint : ActionButtons.None));
                touches += sim.Events.Count<BallTouched>() - before;
                if (t > 30)
                {
                    if (sim.Possessor != Me) kept = false;
                    maxLead = Math.Max(maxLead, (sim.Ball.Pos.Flat - sim.Players[Me].Pos.Flat).Length);
                }
            }
            return (maxLead, kept, touches);
        }

        [TestCase((byte)30, false)] [TestCase((byte)30, true)] [TestCase((byte)90, false)] [TestCase((byte)90, true)]
        public void DribbleKeepsTheBallWithinTheDocumentedLead(byte ballControl, bool sprint)
        {
            var attr = PlayerAttributes.Uniform(70); attr.BallControl = ballControl;
            float v = LocomotionModel.TopSpeed(attr) * (sprint ? 1f : LocomotionModel.RunFraction);
            float lead = BallControl.Lead(v, attr);
            var r = Dribble(ballControl, sprint, 360);
            TestContext.WriteLine($"BC {ballControl}, {(sprint ? "sprint" : "run")} {v:0.00} m/s: documented lead {lead:0.00} m, max measured {r.maxLead:0.00} m, touches {r.touches}");
            Assert.IsTrue(r.kept, "possession kept for the whole dribble");
            Assert.AreEqual(lead, r.maxLead, 0.25f, "peak lead matches the documented lead (±0.25 m)");
            Assert.Greater(r.touches, 3, "dribbling is a series of touches");
        }

        [Test] public void BetterBallControlKeepsTheBallCloser()
        {
            Assert.Less(Dribble(95, true, 360).maxLead, Dribble(20, true, 360).maxLead);
        }

        [Test] public void StandingOnTheBallDoesNotSpamTouches()
        {
            var sim = Setup();
            sim.Step(new InputFrame());                                  // first touch takes possession
            Assert.AreEqual(Me, sim.Possessor);
            for (int i = 0; i < 120; i++) sim.Step(new InputFrame());
            Assert.LessOrEqual(sim.Events.Count<BallTouched>(), 3);
            Assert.AreEqual(Me, sim.Possessor);
        }

        [Test] public void KickReleasesPossessionAndBallBecomesLoose()
        {
            var sim = Setup();
            sim.Step(new InputFrame());
            Assert.AreEqual(Me, sim.Possessor);
            sim.Ball.Place(sim.Players[Me].Pos + new Vec3(0.3f, sim.Ball.Radius, 0f));
            sim.Step(Stick(0f, 0f, ActionButtons.Shoot));
            Assert.AreEqual(-1, sim.Possessor);
            Assert.Greater(sim.Ball.Vel.Length, 10f);
        }

        [Test] public void FirstTouchControlsASlowBallButNotABlisteringOne()
        {
            var sim = Setup();
            sim.Ball.Place(new Vec3(-34.6f, sim.Ball.Radius, 25f)); sim.Ball.Vel = new Vec3(-8f, 0f, 0f);
            sim.Step(new InputFrame());
            Assert.AreEqual(Me, sim.Possessor, "8 m/s is within the trap limit");
            Assert.Less(sim.Ball.Vel.Length, 4f, "first touch takes the pace off");

            var fast = Setup(ballControl: 10);
            float limit = BallControl.TrapMax(fast.Teams.Players[Me].Attr);
            fast.Ball.Vel = new Vec3(-(limit + 2f), 0f, 0f);
            fast.Step(new InputFrame());
            Assert.AreNotEqual(Me, fast.Possessor, "faster than the trap limit is not controlled");
        }

        [Test] public void BetterFirstTouchKeepsTheBallCloser()
        {
            float Lead(byte bc)
            {
                float worst = 0f;
                for (int k = 0; k < 20; k++)
                {
                    var sim = new MatchSimulation(TestUtil.LoadConfig(), (ulong)(100 + k)) { AutoSwitch = false, AiEnabled = false };
                    for (int i = 0; i < 22; i++) { sim.Players[i].Pos = new Vec3(40f, 0f, -30f + i * 0.5f); sim.Players[i].Target = sim.Players[i].Pos; }
                    var a = PlayerAttributes.Uniform(70); a.BallControl = bc; sim.Teams.Players[Me].Attr = a;
                    sim.Players[Me].Pos = new Vec3(-35f, 0f, 25f); sim.Players[Me].Vel = Vec3.Zero; sim.Players[Me].Heading = 0f;
                    sim.SetControl(0, Me);
                    sim.Ball.Place(new Vec3(-34.6f, sim.Ball.Radius, 25f)); sim.Ball.Vel = new Vec3(-9f, 0f, 0f);
                    sim.Step(new InputFrame());
                    float far = 0f;
                    for (int t = 0; t < 90; t++) { sim.Step(new InputFrame()); far = Math.Max(far, (sim.Ball.Pos.Flat - sim.Players[Me].Pos.Flat).Length); }
                    worst += far;
                }
                return worst / 20f;
            }
            Assert.Less(Lead(95), Lead(15));
        }

        [Test] public void LooseBallGoesToTheCloserPlayer()
        {
            var sim = Setup();
            sim.Players[Me].Pos = new Vec3(-35.5f, 0f, 25f);             // 0.5 m from the ball
            sim.Players[14].Pos = new Vec3(-34.4f, 0f, 25f);             // Away player 0.2 m from the ball
            sim.Step(new InputFrame());
            Assert.AreEqual(14, sim.Possessor);
        }

        [Test] public void BallControlWinsAContestAtEqualDistance()
        {
            var sim = Setup();
            sim.Teams.Players[Me].Attr.BallControl = 99; sim.Teams.Players[14].Attr = PlayerAttributes.Uniform(10);
            sim.Players[Me].Pos = new Vec3(-35f, 0f, 25f);
            sim.Players[14].Pos = new Vec3(-34.2f, 0f, 25f);             // both 0.4 m from the ball at -34.6
            sim.Step(new InputFrame());
            Assert.AreEqual(Me, sim.Possessor);
        }

        [Test] public void PossessionChangesArePublishedAndRestartsClearPossession()
        {
            var sim = Setup();
            sim.Step(new InputFrame());
            Assert.AreEqual(1, sim.Events.Count<PossessionChanged>());
            sim.Ball.Place(new Vec3(0f, sim.Ball.Radius, 40f));          // over the touchline
            sim.Step(new InputFrame());
            Assert.AreEqual(Restart.ThrowIn, sim.LastRestart.Type);
            Assert.AreEqual(-1, sim.Possessor);
        }

        [Test] public void PossessorIsPartOfTheStateHash()
        {
            var a = Setup(); var b = Setup();
            b.Step(new InputFrame());
            a.Players[Me].Pos = new Vec3(-60f, 0f, 25f);                 // out of reach: no touch in a
            a.Step(new InputFrame());
            Assert.AreNotEqual(a.StateHash(), b.StateHash());
        }
    }
}
