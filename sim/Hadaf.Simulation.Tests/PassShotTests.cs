using System;
using Hadaf.Sim.Ball;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// M2 P3 passing and P4 shooting: GDD §5.1 criteria and the documented error cones (GDD §6).
    public class PassShotTests
    {
        const int Passer = 5, Receiver = 6;

        /// A sim in play with no AI, every player parked on the far touchline, the passer at the ball.
        static MatchSimulation Pitch(ulong seed, byte attr = 50, PassAssist assist = PassAssist.Medium)
        {
            var sim = new MatchSimulation(TestUtil.LoadConfig(), seed, "dry", MatchTeams.Uniform(attr)) { AutoSwitch = false, AiEnabled = false, Assist = assist };
            for (int i = 0; i < 22; i++) { sim.Players[i].Pos = new Vec3(i < 11 ? -75f : 75f, 0f, 45f); sim.Players[i].Vel = Vec3.Zero; }   // parked off the pitch
            return sim;
        }

        static void PlaceAtBall(MatchSimulation sim, int id, Vec3 ballAt, Vec3 facing)
        {
            sim.Ball.Place(new Vec3(ballAt.X, sim.Ball.Radius, ballAt.Z));
            sim.Players[id].Pos = ballAt.Flat - facing * 0.4f;
            sim.Players[id].Heading = (float)Math.Atan2(facing.Z, facing.X);
            sim.Step(new InputFrame());                                  // ball displaced from the kick-off spot: in play
            sim.SetControl(0, id);
        }

        static InputFrame Press(Vec3 stick, ActionButtons b, float power = 0.5f) =>
            new InputFrame { Commands = new[] { PlayerCommand.FromStick(0, stick.X, stick.Z, b, power) } };

        // ---- GDD §5.1 ground pass ----

        [Test] public void ThousandGroundPassesArriveWithinOneAndAHalfMetres()
        {
            var rng = new DetRng(777);
            int ok = 0;
            const int N = 1000;
            for (int k = 0; k < N; k++)
            {
                var sim = Pitch((ulong)(1000 + k));
                float d = rng.Range(10f, 30f), a = rng.Range(-3.14159f, 3.14159f);
                var dir = new Vec3((float)Math.Cos(a), 0f, (float)Math.Sin(a));
                var from = new Vec3(rng.Range(-15f, 15f), 0f, rng.Range(-8f, 8f));
                PlaceAtBall(sim, Passer, from, dir);
                var target = from + dir * d;
                sim.Players[Receiver].Pos = target; sim.Players[Receiver].Vel = Vec3.Zero;
                sim.Step(Press(dir, ActionButtons.Pass));
                Assert.AreEqual(Receiver, sim.PassReceiver, "assisted pass picks the teammate");
                float best = float.MaxValue;
                for (int t = 0; t < 300 && sim.Possessor != Receiver; t++)
                {
                    best = Math.Min(best, (sim.Ball.Pos.Flat - target).Length);
                    sim.Step(new InputFrame());
                }
                if (sim.Possessor == Receiver || best <= 1.5f) ok++;
            }
            TestContext.WriteLine($"ground passes 10–30 m, attributes 50, medium assistance: {ok}/{N} within 1.5 m");
            Assert.GreaterOrEqual(ok, 900);
        }

        // ---- Lofted pass and through ball cones (exit criterion 2) ----

        [Test] public void LoftedPassesLandInsideTheDocumentedCone()
        {
            var rng = new DetRng(778);
            int ok = 0; const int N = 1000;
            for (int k = 0; k < N; k++)
            {
                var sim = Pitch((ulong)(3000 + k));
                float d = rng.Range(20f, 45f);
                var dir = new Vec3(1f, 0f, rng.Range(-0.3f, 0.3f)).Normalized;
                var from = new Vec3(-30f, 0f, rng.Range(-10f, 10f));
                PlaceAtBall(sim, Passer, from, dir);
                var target = from + dir * d;
                sim.Players[Receiver].Pos = target;
                var ballBefore = new BallModel(sim.Config, "dry"); ballBefore.CopyStateFrom(sim.Ball);
                sim.Step(Press(dir, ActionButtons.LobPass));
                Assert.AreEqual(Receiver, sim.PassReceiver);
                Vec3 aim = sim.PassTarget, start = from;
                // Follow the free flight at the ball rate (120 Hz) to the first ground contact.
                var ghost = new BallModel(sim.Config, "dry"); ghost.CopyStateFrom(sim.Ball);
                bool up = false; Vec3 land = ghost.Pos;
                for (int t = 0; t < 800; t++)
                {
                    var c = ghost.Step(sim.Config.Clock.BallDt);
                    if (ghost.Pos.Y > 1f) up = true;
                    if (up && c == BallContact.Ground) { land = ghost.LastContactPoint; break; }
                }
                Vec3 u = (aim - start).Flat; float dist = u.Length; u = u * (1f / dist);
                Vec3 e = (land - aim).Flat;
                float along = e.X * u.X + e.Z * u.Z, across = Math.Abs(-e.X * u.Z + e.Z * u.X);
                var attr = PlayerAttributes.Uniform(50);
                float coneAcross = dist * (float)Math.Tan(Strike.LobCone(attr, PassAssist.Medium) * 0.0174533f) + 0.3f;
                float coneAlong = Strike.LobDistErr(attr, PassAssist.Medium) * dist + 0.3f;
                if (up && across <= coneAcross && Math.Abs(along) <= coneAlong) ok++;
            }
            TestContext.WriteLine($"lofted passes 20–45 m: {ok}/{N} land inside the documented cone (+0.3 m)");
            Assert.GreaterOrEqual(ok, 950);
        }

        [Test] public void ThroughBallsRunInsideTheDocumentedCone()
        {
            var rng = new DetRng(779);
            int ok = 0; const int N = 1000;
            for (int k = 0; k < N; k++)
            {
                var sim = Pitch((ulong)(5000 + k));
                var from = new Vec3(-20f, 0f, rng.Range(-10f, 10f));
                PlaceAtBall(sim, Passer, from, new Vec3(1f, 0f, 0f));
                var recv = from + new Vec3(rng.Range(10f, 25f), 0f, rng.Range(-8f, 8f));
                sim.Players[Receiver].Pos = recv; sim.Players[Receiver].Vel = new Vec3(6f, 0f, 0f);
                sim.Step(Press((recv - from).Normalized, ActionButtons.ThroughPass, rng.NextFloat()));
                Assert.AreEqual(Receiver, sim.PassReceiver);
                Vec3 aim = sim.PassTarget;
                sim.Players[Receiver].Pos = new Vec3(0f, 0f, -33f);
                float best = float.MaxValue;
                for (int t = 0; t < 300; t++) { sim.Step(new InputFrame()); best = Math.Min(best, (sim.Ball.Pos.Flat - aim).Length); if (sim.Ball.Vel.Length < 0.2f) break; }
                float dist = (aim - from).Flat.Length;
                float cone = dist * (float)Math.Tan(Strike.ThroughCone(PlayerAttributes.Uniform(50), PassAssist.Medium) * 0.0174533f) + 0.3f;
                if (best <= cone) ok++;
            }
            TestContext.WriteLine($"through balls: {ok}/{N} pass the target inside the documented cone (+0.3 m)");
            Assert.GreaterOrEqual(ok, 950);
        }

        [Test] public void BetterPassersAndMoreAssistanceAreMoreAccurate()
        {
            Assert.Less(Strike.GroundCone(PlayerAttributes.Uniform(90), PassAssist.Medium), Strike.GroundCone(PlayerAttributes.Uniform(30), PassAssist.Medium));
            Assert.Less(Strike.GroundCone(PlayerAttributes.Uniform(50), PassAssist.High), Strike.GroundCone(PlayerAttributes.Uniform(50), PassAssist.Low));
        }

        // ---- GDD §5.1 shooting ----

        static bool CrossGoalPlane(BallModel ball, float dt, float planeX, out Vec3 hit)
        {
            Vec3 prev = ball.Pos;
            for (int i = 0; i < 600; i++)
            {
                ball.Step(dt);
                if ((ball.Pos.X - planeX) * Math.Sign(planeX) >= 0f)
                {
                    float t = (planeX - prev.X) / (ball.Pos.X - prev.X);
                    hit = prev + (ball.Pos - prev) * t; return true;
                }
                prev = ball.Pos;
            }
            hit = ball.Pos; return false;
        }

        [Test] public void ZeroErrorShotFromThePenaltySpotLandsInTheAimedSquare()
        {
            var cfg = TestUtil.LoadConfig();
            float hl = cfg.Rules.PitchLength / 2f;
            var strike = new Strike(cfg, "dry");
            foreach (var aim in new[] { (z: 0f, y: 1.2f), (z: 3f, y: 0.5f), (z: -3f, y: 0.5f), (z: 3f, y: 2.0f), (z: -3f, y: 2.0f) })
                foreach (float speed in new[] { 18f, 28f })
                {
                    var ball = new BallModel(cfg, "dry");
                    ball.Place(new Vec3(hl - cfg.Rules.PenaltyMarkDistance, ball.Radius, 0f));
                    strike.Shoot(ball, hl, aim.z, aim.y, speed, 0f, new DetRng(1));
                    Assert.IsTrue(CrossGoalPlane(ball, cfg.Clock.BallDt, hl, out var hit));
                    TestContext.WriteLine($"aim ({aim.z:0.0},{aim.y:0.0}) at {speed} m/s: crossed at ({hit.Z:0.000},{hit.Y:0.000})");
                    Assert.AreEqual(aim.z, hit.Z, 0.25f, "inside the 0.5 m square (z)");
                    Assert.AreEqual(aim.y, hit.Y, 0.25f, "inside the 0.5 m square (y)");
                }
        }

        [TestCase(false)] [TestCase(true)]
        public void ShotSpreadMatchesTheDocumentedCone(bool powerShot)
        {
            var rng = new DetRng(780);
            int ok = 0; const int N = 1000;
            for (int k = 0; k < N; k++)
            {
                var sim = Pitch((ulong)(7000 + k));
                float hl = sim.HalfLength;
                sim.Players[11].Pos = new Vec3(0f, 0f, 30f);            // no goalkeeper: measure the shot itself
                var from = new Vec3(hl - rng.Range(11f, 25f), 0f, rng.Range(-12f, 12f));
                var toGoal = (new Vec3(hl, 0f, 0f) - from).Normalized;
                PlaceAtBall(sim, Passer, from, toGoal);
                float stickZ = rng.Range(-1f, 1f), power = powerShot ? 0.9f : rng.Range(0.1f, 0.6f);
                if (Math.Abs(stickZ) < 0.25f) stickZ = 0.25f * Math.Sign(stickZ + 1e-3f);
                var ball0 = sim.Ball.Pos;
                sim.Step(Press(new Vec3(0f, 0f, stickZ), ActionButtons.Shoot, power));
                float q = (float)Math.Round(stickZ * 127f) / 127f, pq = (float)Math.Round(power * 255f) / 255f;
                float aimZ = q * (sim.Config.Rules.GoalWidth * 0.5f - 0.5f);
                float aimY = powerShot ? 1.0f : 0.5f + 0.6f * pq;
                var ghost = new BallModel(sim.Config, "dry"); ghost.CopyStateFrom(sim.Ball);
                // Measured just in front of the goal frame, so shots near a post are not deflected before the plane.
                if (!CrossGoalPlane(ghost, sim.Config.Clock.BallDt, hl - 0.15f, out var hit)) continue;
                float D = (new Vec3(hl, aimY, aimZ) - ball0).Length;
                float r = D * (float)Math.Tan(Strike.ShotCone(PlayerAttributes.Uniform(50), powerShot) * 0.0174533f) + 0.1f;   // +0.1 m: plane offset and solver tolerance
                if (Math.Sqrt((hit.Z - aimZ) * (hit.Z - aimZ) + (hit.Y - aimY) * (hit.Y - aimY)) <= r) ok++;
            }
            TestContext.WriteLine($"{(powerShot ? "power" : "placed")} shots 11–25 m: {ok}/{N} inside the documented cone (+0.1 m)");
            Assert.GreaterOrEqual(ok, 950);
        }

        // ---- Placeholder goalkeeper ----

        [Test] public void KeeperSavesAShotAtItAndCannotReachTheCorner()
        {
            float Shoot(float aimZ, out int saves, out int goals)
            {
                var sim = Pitch(42, attr: 70);
                float hl = sim.HalfLength;
                sim.Players[11].Pos = new Vec3(hl - 1f, 0f, 0f); sim.Players[11].Heading = 3.14159f;
                var from = new Vec3(hl - 16f, 0f, 0f);
                PlaceAtBall(sim, Passer, from, new Vec3(1f, 0f, 0f));
                sim.Step(Press(new Vec3(0f, 0f, aimZ), ActionButtons.Shoot, 0.4f));
                for (int t = 0; t < 120; t++) sim.Step(new InputFrame());
                saves = sim.Events.Count<SaveMade>(); goals = sim.HomeGoals;
                return sim.KeeperHolding;
            }
            Shoot(0.25f, out int s1, out int g1);                       // 0.8 m from the keeper
            Assert.AreEqual(1, s1, "a shot at the keeper is saved"); Assert.AreEqual(0, g1);
            Shoot(1f, out int s2, out int g2);
            Assert.AreEqual(0, s2, "the corner is out of reach"); Assert.AreEqual(1, g2);
        }

        [Test] public void KeeperMayNotHandleADeliberatePassFromATeammate()
        {
            var sim = Pitch(43);
            float hl = sim.HalfLength;
            sim.Players[11].Pos = new Vec3(hl - 3f, 0f, 0f);
            const int awayDefender = 13;
            PlaceAtBall(sim, awayDefender, new Vec3(hl - 20f, 0f, 0f), new Vec3(1f, 0f, 0f));
            sim.SetControl(1, awayDefender);
            sim.Step(new InputFrame { Commands = new[] { PlayerCommand.FromStick(1, 1f, 0f, ActionButtons.Pass, 0.5f) } });
            Assert.AreEqual(11, sim.PassReceiver);
            for (int t = 0; t < 180 && sim.Possessor != 11; t++) sim.Step(new InputFrame());
            Assert.AreEqual(11, sim.Possessor, "the keeper receives it");
            Assert.AreEqual(-1, sim.KeeperHolding, "with the feet, not the hands (Law 12)");
        }
    }
}
