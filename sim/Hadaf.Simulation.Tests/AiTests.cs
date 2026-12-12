using System;
using System.IO;
using System.Linq;
using Hadaf.Sim.AI;
using Hadaf.Sim.Ball;
using Hadaf.Sim.Diagnostics;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// M3 AI: difficulty table, formations, goalkeeper geometry, pitch value, fairness, determinism, and the
    /// possession, block and statistics rules added for the AI (docs/ai-architecture.md).
    public class AiTests
    {
        // ---- Difficulty (AI Architecture §5) ----

        [Test] public void DifficultyTableMatchesTheConfigFileAndTheSpecification()
        {
            var file = Difficulty.FromJson(File.ReadAllText(Path.Combine(TestUtil.RepoRoot, "data", "config", "ai.json")));
            Assert.AreEqual(5, file.Length);
            float[,] spec = { { 400, 0.30f, 0.4f, 1.6f }, { 300, 0.20f, 0.6f, 1.3f }, { 220, 0.12f, 0.8f, 1.1f }, { 160, 0.07f, 0.9f, 1.0f }, { 120, 0.04f, 1.0f, 0.9f } };
            for (int k = 0; k < 5; k++)
            {
                var a = Difficulty.Levels[k]; var f = file[k];
                Assert.AreEqual(k + 1, a.Level); Assert.AreEqual(k + 1, f.Level);
                Assert.AreEqual(spec[k, 0], a.PerceptionMs, 1e-4f); Assert.AreEqual(a.PerceptionMs, f.PerceptionMs, 1e-4f);
                Assert.AreEqual(spec[k, 1], a.Noise, 1e-4f); Assert.AreEqual(a.Noise, f.Noise, 1e-4f);
                Assert.AreEqual(spec[k, 2], a.Pressing, 1e-4f); Assert.AreEqual(a.Pressing, f.Pressing, 1e-4f);
                Assert.AreEqual(spec[k, 3], a.ErrorScale, 1e-4f); Assert.AreEqual(a.ErrorScale, f.ErrorScale, 1e-4f);
            }
            Assert.AreEqual(1, Difficulty.Of(0).Level, "levels clamp to 1..5");
            Assert.AreEqual(5, Difficulty.Of(9).Level);
            Assert.AreEqual(13, Difficulty.Of(3).PerceptionTicks(60), "220 ms at 60 Hz");
        }

        [Test] public void DifficultyNeverChangesPhysicsAttributesOrHumanStrikes()
        {
            Vec3 Shot(int level, out PlayerAttributes attr)
            {
                var sim = new MatchSimulation(TestUtil.LoadConfig(), 99, "dry") { AutoSwitch = false, AiEnabled = false };
                var brain = (FootballBrain)sim.Brain;
                brain.Teams[0].Difficulty = brain.Teams[1].Difficulty = Difficulty.Of(level);
                for (int i = 0; i < 22; i++) { sim.Players[i].Pos = new Vec3(i < 11 ? -75f : 75f, 0f, 45f); sim.Players[i].Vel = Vec3.Zero; }
                sim.Ball.Place(new Vec3(30f, sim.Ball.Radius, 5f));
                sim.Players[9].Pos = new Vec3(29.6f, 0f, 5f); sim.Players[9].Heading = 0f;
                sim.Step(new InputFrame());
                sim.SetControl(0, 9);
                sim.Step(new InputFrame { Commands = new[] { PlayerCommand.FromStick(0, 0f, 0.5f, ActionButtons.Shoot, 0.4f) } });
                attr = sim.Attr(9);
                return sim.Ball.Vel;
            }
            var easy = Shot(1, out var a1); var hard = Shot(5, out var a5);
            Assert.Greater(easy.Length, 10f, "setup: the shot was struck");
            Assert.AreEqual(easy.X, hard.X, 1e-6f); Assert.AreEqual(easy.Y, hard.Y, 1e-6f); Assert.AreEqual(easy.Z, hard.Z, 1e-6f);
            Assert.AreEqual(a1.Finishing, a5.Finishing); Assert.AreEqual(a1.SprintSpeed, a5.SprintSpeed);
            var b = new FootballBrain();
            b.Teams[1].Difficulty = Difficulty.Of(1);
            Assert.AreEqual(1.6f, b.ErrorScale(TeamSide.Away), 1e-6f, "the AI's own error cones scale with its level");
        }

        // ---- Formations ----

        [Test] public void FormationsLoadWithAGoalkeeperFirst()
        {
            var all = Formation.FromJson(File.ReadAllText(Path.Combine(TestUtil.RepoRoot, "data", "teams", "formations.json")));
            Assert.GreaterOrEqual(all.Count, 4);
            foreach (var f in all.Values)
            {
                Assert.AreEqual(11, f.Slots.Length, f.Name); Assert.AreEqual(11, f.Roles.Length, f.Name);
                Assert.AreEqual(Role.GK, f.Roles[0], $"{f.Name}: slot 0 is the goalkeeper");
                Assert.AreEqual(1, f.Roles.Count(r => r == Role.GK), $"{f.Name}: one goalkeeper");
                foreach (var s in f.Slots) { Assert.That(s.X, Is.InRange(-1f, 1f)); Assert.That(s.Z, Is.InRange(-1f, 1f)); }
            }
            Assert.IsTrue(all.ContainsKey("4-4-2"));
        }

        // ---- Goalkeeper positioning ----

        [Test] public void KeeperStandsOnTheAngleBisectorAtADepthThatGrowsWithDistance()
        {
            Assert.AreEqual(AngleBisectorKeeper.NearDepth, AngleBisectorKeeper.Depth(0f, 0.5f), 1e-6f);
            float last = 0f;
            for (float d = 0f; d <= 60f; d += 5f) { float v = AngleBisectorKeeper.Depth(d, 0.5f); Assert.GreaterOrEqual(v, last); last = v; }
            Assert.LessOrEqual(AngleBisectorKeeper.Depth(80f, 0.5f), AngleBisectorKeeper.MaxDepth + 3f + 1e-4f, "capped");
            Assert.Greater(AngleBisectorKeeper.Depth(80f, 1f), AngleBisectorKeeper.Depth(80f, 0f), "a high line pushes the keeper out");

            var sim = new MatchSimulation(TestUtil.LoadConfig(), 5);
            int k = sim.Keeper(TeamSide.Home);
            float goalX = -sim.AttackSign(TeamSide.Home) * sim.HalfLength;
            var pos = new AngleBisectorKeeper().Position(sim, k, new Vec3(goalX * 0.7f, 0f, 15f), 0.5f);
            Assert.Greater(pos.Z, 0f, "toward the side of the ball");
            Assert.Less(Math.Abs(pos.Z), sim.Config.Rules.GoalWidth * 0.5f, "inside the posts");
            Assert.Less(Math.Abs(pos.X), sim.HalfLength, "in front of the line");
            var central = new AngleBisectorKeeper().Position(sim, k, new Vec3(goalX * 0.7f, 0f, 0f), 0.5f);
            Assert.AreEqual(0f, central.Z, 1e-3f, "central ball: central keeper");
        }

        // ---- Pitch value ----

        [Test] public void ChanceValueRisesTowardTheGoalAndTheMiddle()
        {
            const float hl = 52.5f, half = 3.66f;
            float near = PitchValue.XG(hl - 8f, 0f, hl, half), far = PitchValue.XG(hl - 25f, 0f, hl, half), wide = PitchValue.XG(hl - 8f, 15f, hl, half);
            Assert.That(near, Is.InRange(0f, 1f)); Assert.Greater(near, far); Assert.Greater(near, wide);
            Assert.That(PitchValue.XG(hl - 11f, 0f, hl, half), Is.InRange(0.15f, 0.6f), "penalty-spot distance, open play");
            Assert.Greater(PitchValue.XT(20f, 0f, hl, half), PitchValue.XT(-20f, 0f, hl, half));
            Assert.Greater(PitchValue.ReachTime(new Vec3(0f, 0f, 0f), new Vec3(20f, 0f, 0f)), PitchValue.ReachTime(new Vec3(0f, 0f, 0f), new Vec3(5f, 0f, 0f)));
        }

        // ---- Determinism ----

        [Test] public void AiMatchesAreDeterministic()
        {
            ulong Run()
            {
                var sim = new MatchSimulation(TestUtil.LoadConfig(), 4242); sim.Unbind(0);
                var empty = new InputFrame();
                for (int t = 0; t < 6000; t++) sim.Step(empty);
                return sim.StateHash();
            }
            Assert.AreEqual(Run(), Run());
        }

        // ---- Possession: a controlled ball is won only with a tackle ----

        [Test] public void AControlledBallIsWonOnlyWithATackle()
        {
            var sim = new MatchSimulation(TestUtil.LoadConfig(), 8, "dry") { AutoSwitch = false, AiEnabled = false };
            for (int i = 0; i < 22; i++) { sim.Players[i].Pos = new Vec3(i < 11 ? -75f : 75f, 0f, 45f); sim.Players[i].Vel = Vec3.Zero; }
            const int carrier = 15, opponent = 5;
            sim.Ball.Place(new Vec3(10f, sim.Ball.Radius, 0f));
            sim.Players[carrier].Pos = new Vec3(9.6f, 0f, 0f); sim.Players[carrier].Heading = 0f;
            sim.Step(new InputFrame());
            Assert.AreEqual(carrier, sim.Possessor, "setup");
            sim.Players[opponent].Pos = sim.Ball.Pos.Flat + new Vec3(0.2f, 0f, 0.1f);   // nearer the ball than the carrier
            for (int t = 0; t < 5; t++) sim.Step(new InputFrame());
            Assert.AreEqual(carrier, sim.Possessor, "standing at a controlled ball does not win it");
            sim.Ball.Place(sim.Players[carrier].Pos + new Vec3(3f, sim.Ball.Radius, 0f));   // a heavy touch, out of control
            sim.Players[opponent].Pos = sim.Ball.Pos.Flat + new Vec3(0.2f, 0f, 0f);
            for (int t = 0; t < 3; t++) sim.Step(new InputFrame());
            Assert.AreEqual(opponent, sim.Possessor, "a loose ball goes to the nearer player");
        }

        // ---- Blocks: a ball a player cannot control is deflected off the body ----

        [Test] public void AFastBallIsDeflectedOffABody()
        {
            var sim = new MatchSimulation(TestUtil.LoadConfig(), 9, "dry") { AutoSwitch = false, AiEnabled = false };
            for (int i = 0; i < 22; i++) { sim.Players[i].Pos = new Vec3(i < 11 ? -75f : 75f, 0f, 45f); sim.Players[i].Vel = Vec3.Zero; }
            const int blocker = 4;
            sim.Ball.Place(new Vec3(0f, 0.9f, 0f));                         // above a foot touch, below the head
            sim.Players[blocker].Pos = new Vec3(3f, 0f, 0f);
            sim.Step(new InputFrame());
            sim.Ball.Vel = new Vec3(25f, 0f, 0f);
            bool blocked = false;
            sim.Events.Subscribe<BallTouched>(e => { if (e.PlayerId == blocker && e.Part == BodyPart.Other) blocked = true; });
            for (int t = 0; t < 30 && !blocked; t++) sim.Step(new InputFrame());
            Assert.IsTrue(blocked, "the ball struck the body");
            Assert.Less(sim.Ball.Vel.X, 25f * MatchSimulation.BlockKeep, "it lost pace and changed direction");
            Assert.AreNotEqual(blocker, sim.Possessor, "a block is not possession");
        }

        // ---- Statistics: a first-time pass completes the pass before it ----

        [Test] public void AFirstTimeTeammateTouchCompletesAPass()
        {
            var sim = new MatchSimulation(TestUtil.LoadConfig(), 1);
            var c = new MatchStatsCollector(sim);
            sim.Events.Publish(new PassAttempted(1, 2, 3, Vec3.Zero));
            sim.Events.Publish(new PassAttempted(2, 3, 4, Vec3.Zero));        // played on first time by the teammate
            sim.Events.Publish(new PassAttempted(3, 4, 9, Vec3.Zero));
            sim.Events.Publish(new PossessionChanged(4, 14, -1));             // intercepted
            Assert.AreEqual(3, c.Passes);
            Assert.AreEqual(2, c.PassesCompleted);
        }

        // ---- Team layer: phase and instructions (M3 criterion 5, P8) ----

        /// Plays one AI match (halves of <paramref name="halfSeconds"/>), calling <paramref name="each"/> every tick of open play.
        static MatchSimulation PlayAi(ulong seed, int halfSeconds, Action<FootballBrain> setup, Action<MatchSimulation, FootballBrain> each)
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = halfSeconds;
            var sim = new MatchSimulation(cfg, seed); sim.Unbind(0);
            var brain = (FootballBrain)sim.Brain;
            setup?.Invoke(brain);
            var empty = new InputFrame();
            while (sim.Period != Period.FullTime) { sim.Step(empty); if (!sim.RestartPending) each?.Invoke(sim, brain); }
            return sim;
        }

        [Test] public void PhaseFollowsPossession()
        {
            int samples = 0, agree = 0, lastPoss = -1, since = 0;
            PlayAi(11, 900, null, (sim, b) =>
            {
                int team = sim.Possessor >= 0 ? (int)sim.Players[sim.Possessor].Side : sim.KeeperHolding >= 0 ? (int)sim.Players[sim.KeeperHolding].Side : -1;
                if (team < 0) team = lastPoss;                                  // loose between passes: the team keeps it
                if (team != lastPoss) { lastPoss = team; since = sim.Tick; }
                if (team < 0 || sim.Tick - since < (FootballBrain.TransitionSeconds + 1f) * 60f || sim.Tick % 30 != 0) return;
                samples++;
                var have = b.Phase((TeamSide)team); var not = b.Phase((TeamSide)(1 - team));
                if ((have == TeamPhase.BuildUp || have == TeamPhase.Attack) && not == TeamPhase.Defence) agree++;
            });
            TestContext.WriteLine($"settled possession samples {samples}, phases agree {agree}");
            Assert.Greater(samples, 50);
            Assert.Greater(agree, samples * 0.9, "the team with the ball builds up or attacks; the other defends");
        }

        [Test] public void LineHeightInstructionMovesTheDefensiveLine()
        {
            double Line(float lh)
            {
                double sum = 0; int n = 0;
                PlayAi(12, 300, b => b.Teams[1].Instructions.LineHeight = lh, (sim, b) =>
                {
                    if (b.Phase(TeamSide.Away) != TeamPhase.Defence) return;
                    sum += b.DefensiveLine(TeamSide.Away); n++;
                });
                return sum / Math.Max(n, 1);
            }
            double deep = Line(0.1f), high = Line(0.9f);
            TestContext.WriteLine($"average defending line (attack coordinates): deep block {deep:0.0} m, high line {high:0.0} m");
            Assert.Greater(high, deep + 5.0);
        }

        [Test] public void WidthInstructionSpreadsTheTeamInPossession()
        {
            double Spread(float w)
            {
                double sum = 0; int n = 0;
                PlayAi(13, 300, b => b.Teams[0].Instructions.Width = w, (sim, b) =>
                {
                    var ph = b.Phase(TeamSide.Home);
                    if (ph != TeamPhase.BuildUp && ph != TeamPhase.Attack) return;
                    float lo = float.MaxValue, hi = float.MinValue;
                    for (int i = 1; i < 11; i++) { float z = b.Slot(sim, i).Z; lo = Math.Min(lo, z); hi = Math.Max(hi, z); }
                    sum += hi - lo; n++;
                });
                return sum / Math.Max(n, 1);
            }
            double narrow = Spread(0.1f), wide = Spread(0.9f);
            TestContext.WriteLine($"average width of the shape in possession: narrow {narrow:0.0} m, wide {wide:0.0} m");
            Assert.Greater(wide, narrow + 5.0);
        }

        [Test] public void PressingInstructionWinsMoreChallenges()
        {
            int Tackles(float press)
            {
                int n = 0;
                for (ulong seed = 20; seed < 24; seed++)
                {
                    var cfg = TestUtil.LoadConfig();
                    var sim = new MatchSimulation(cfg, seed); sim.Unbind(0);
                    ((FootballBrain)sim.Brain).Teams[0].Instructions.Pressing = press;
                    sim.Events.Subscribe<TackleAttempted>(e => { if (e.TacklerId < 11) n++; });
                    var empty = new InputFrame();
                    while (sim.Period != Period.FullTime) sim.Step(empty);
                }
                return n;
            }
            int low = Tackles(0f), high = Tackles(1f);
            TestContext.WriteLine($"Home challenges over 4 graybox matches: pressing 0 -> {low}, pressing 1 -> {high}");
            Assert.Greater(high, low);
        }

        // ---- Goalkeeper: sweeping and distribution (M3 criterion 6) ----

        static MatchSimulation KeeperPitch(ulong seed)
        {
            var sim = new MatchSimulation(TestUtil.LoadConfig(), seed, "dry") { AutoSwitch = false };
            sim.Unbind(0);
            for (int i = 0; i < 22; i++) { sim.Players[i].Pos = new Vec3(i < 11 ? -75f : 75f, 0f, 45f); sim.Players[i].Vel = Vec3.Zero; }
            return sim;
        }

        [Test] public void KeeperSweepsALooseBallInFrontOfGoal()
        {
            var sim = KeeperPitch(31);
            int k = sim.Keeper(TeamSide.Home);
            float goalX = -sim.AttackSign(TeamSide.Home) * sim.HalfLength, inward = Math.Sign(-goalX);
            sim.Players[k].Pos = new Vec3(goalX + inward * 2f, 0f, 0f);
            sim.Ball.Place(new Vec3(goalX + inward * 14f, sim.Ball.Radius, 3f));
            sim.Ball.Vel = new Vec3(-inward * 2f, 0f, 0f);                    // rolling slowly toward goal
            sim.Players[20].Pos = new Vec3(goalX + inward * 40f, 0f, 0f);       // the nearest attacker is far away
            int got = -1;
            for (int t = 0; t < 360 && got < 0; t++) { sim.Step(new InputFrame()); if (sim.KeeperHolding == k || sim.Possessor == k) got = t; }
            Assert.GreaterOrEqual(got, 0, "the keeper came off the line and collected the ball");
        }

        [Test] public void KeeperDistributesTheBallAfterACatch()
        {
            var sim = KeeperPitch(32);
            int k = sim.Keeper(TeamSide.Home);
            float goalX = -sim.AttackSign(TeamSide.Home) * sim.HalfLength, inward = Math.Sign(-goalX);
            sim.Players[k].Pos = new Vec3(goalX + inward * 3f, 0f, 0f);
            for (int i = 1; i < 11; i++) sim.Players[i].Pos = new Vec3(goalX + inward * (15f + 3f * i), 0f, (i % 2 == 0 ? 1 : -1) * (5f + i));
            sim.Ball.Place(new Vec3(goalX + inward * 3.5f, 1.2f, 0f));          // at hand height: a catch, not a foot touch
            int caught = -1, released = -1;
            for (int t = 0; t < 600 && released < 0; t++)
            {
                sim.Step(new InputFrame());
                if (caught < 0 && sim.KeeperHolding == k) caught = t;
                if (caught >= 0 && sim.KeeperHolding != k && sim.Possessor != k) released = t;
            }
            Assert.GreaterOrEqual(caught, 0, "setup: the keeper has the ball");
            Assert.GreaterOrEqual(released, 0, "the keeper plays the ball on");
            Assert.That((released - caught) / 60f, Is.InRange(0.5f, 6f), "after holding it briefly");
            Assert.Greater(sim.Ball.Vel.Length, 5f, "with a pass or a kick");
        }

        // ---- Pitch control (debug heat map) ----

        [Test] public void PitchControlFavoursTheTeamThatGetsThereFirst()
        {
            var sim = new MatchSimulation(TestUtil.LoadConfig(), 3) { AiEnabled = false };
            for (int i = 0; i < 22; i++) sim.Players[i].Pos = new Vec3(i < 11 ? -40f : 40f, 0f, 0f);   // Home all on the left, Away on the right
            const int cols = 21, rows = 13;
            var g = new float[cols * rows];
            PitchControl.Compute(sim, cols, rows, g);
            Assert.Greater(g[6 * cols + 1], 0.95f, "near the Home players");
            Assert.Less(g[6 * cols + cols - 2], 0.05f, "near the Away players");
            Assert.AreEqual(0.5f, g[6 * cols + 10], 0.02f, "halfway between them");
            Assert.Throws<ArgumentException>(() => PitchControl.Compute(sim, cols, rows, new float[10]));
        }

        [Test] public void EstimatedLaunchSpeedMatchesTheExactIntegration()
        {
            var sim = new MatchSimulation(TestUtil.LoadConfig(), 1);
            float worst = 0f;
            for (float d = 1f; d <= 70f; d += 0.37f)
            {
                float exact = Strike.RollingLaunchSpeed(sim.Ball, d, Strike.ArrivalSpeed(d));
                worst = Math.Max(worst, Math.Abs(Strike.EstimatedPassLaunchSpeed(sim.Ball, d) - exact));
            }
            Assert.Less(worst, 0.05f, "table error (m/s)");
            Assert.AreEqual(Strike.EstimatedPassLaunchSpeed(sim.Ball, 0.2f), Strike.EstimatedPassLaunchSpeed(sim.Ball, 1f), "short passes clamp to 1 m");
        }
    }
}
