using System;
using Hadaf.Sim.Ball;
using Hadaf.Sim.Data;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// Physics Specification §5 acceptance bands. Bands were set from published data before
    /// the model was run against them; see docs/physics-spec.md for sources.
    public class BallTrajectoryTests
    {
        SimConfig _cfg;
        [SetUp] public void Setup() => _cfg = TestUtil.LoadConfig();

        struct Flight { public float Range, Apex, Lateral, Time; public Vec3 Landing; }

        Flight Fly(Vec3 v0, Vec3 w0, SimConfig cfg = null, ulong seed = 7)
        {
            cfg ??= _cfg;
            var b = new BallModel(cfg);
            b.Place(new Vec3(-30f, b.Radius, 0f));         // clear of both goal frames
            b.Kick(v0, w0, new DetRng(seed));
            var f = new Flight(); float dt = cfg.Clock.BallDt; int n = 0;
            while (n++ < 2400)
            {
                b.Step(dt);
                f.Apex = Math.Max(f.Apex, b.Pos.Y - b.Radius);
                if (b.LastContact == BallContact.Ground) break;
            }
            f.Landing = b.Pos; f.Time = n * dt;
            f.Range = b.Pos.X + 30f; f.Lateral = b.Pos.Z;
            return f;
        }

        [Test] public void ConfigLoadsFromDataFiles()
        {
            Assert.AreEqual("2026/27", _cfg.Rules.Edition);
            Assert.AreEqual(105f, _cfg.Rules.PitchLength);
            Assert.AreEqual(7.32f, _cfg.Rules.GoalWidth, 1e-6f);
            Assert.AreEqual(0.1098f, _cfg.Rules.BallRadius, 1e-3f);
            CollectionAssert.IsSupersetOf(_cfg.Surfaces.Keys, new[] { "dry", "wet", "worn", "snow" });
        }

        [Test] public void DragCrisisCurve()
        {
            var b = new BallModel(_cfg);
            Assert.AreEqual(0.45f, b.DragCoefficient(8f), 1e-5f);
            Assert.AreEqual(0.17f, b.DragCoefficient(20f), 1e-5f);
            float prev = 1f;
            for (float v = 10f; v <= 17f; v += 0.25f) { float c = b.DragCoefficient(v); Assert.LessOrEqual(c, prev + 1e-6f); prev = c; }
        }

        [Test] public void VacuumMatchesAnalyticRange()
        {
            var cfg = TestUtil.LoadConfig();
            cfg.Ball.CdLow = cfg.Ball.CdHigh = 0f; cfg.Ball.LiftMax = 0f; cfg.Ball.KnuckleAmp = 0f;
            var f = Fly(TestUtil.Launch(20f, 30f), Vec3.Zero, cfg);
            double analytic = 20.0 * 20.0 * Math.Sin(2 * 30 * Math.PI / 180.0) / 9.81;
            Assert.AreEqual(analytic, f.Range, analytic * 0.01, "semi-implicit Euler within 1% of the vacuum solution");
        }

        [Test] public void LongPassRangeAndApexInBand()
        {
            // Band: 25 m/s at 20°, no spin: range 30–37 m, apex 3.0–4.0 m (vacuum: 41 m, 3.8 m).
            var f = Fly(TestUtil.Launch(25f, 20f), Vec3.Zero);
            TestContext.WriteLine($"range {f.Range:F2} m, apex {f.Apex:F2} m, flight {f.Time:F2} s");
            Assert.That(f.Range, Is.InRange(30f, 37f));
            Assert.That(f.Apex, Is.InRange(3.0f, 4.0f));
        }

        [Test] public void CurlingFreeKickDeviationInBand()
        {
            // Band: 25 m/s, 16°, sidespin 8 rev/s (≈50 rad/s): lateral deviation 2–5.5 m measured
            // where the ball has travelled 18.3 m downrange (the free-kick distance used by Bray & Kerwin 2003).
            var b = new BallModel(_cfg);
            b.Place(new Vec3(-30f, b.Radius, 0f));
            b.Kick(TestUtil.Launch(25f, 16f), new Vec3(0f, 50f, 0f), new DetRng(7));
            float lateral = float.NaN;
            for (int n = 0; n < 2400 && float.IsNaN(lateral); n++)
            {
                float zBefore = b.Pos.Z, xBefore = b.Pos.X;
                b.Step(_cfg.Clock.BallDt);
                if (b.Pos.X + 30f >= 18.3f) lateral = zBefore + (b.Pos.Z - zBefore) * (18.3f - (xBefore + 30f)) / (b.Pos.X - xBefore);
            }
            TestContext.WriteLine($"lateral {lateral:F2} m at 18.3 m downrange");
            Assert.That(Math.Abs(lateral), Is.InRange(2.0f, 5.5f));
        }

        [Test] public void TopspinDipsBackspinFloats()
        {
            var top = Fly(TestUtil.Launch(25f, 20f), new Vec3(0f, 0f, -30f));   // ω × v points down
            var back = Fly(TestUtil.Launch(25f, 20f), new Vec3(0f, 0f, 30f));
            Assert.Less(top.Apex, back.Apex);
            Assert.Less(top.Range, back.Range);
        }

        float Roll(string surface, float speed)
        {
            var b = new BallModel(_cfg, surface);
            b.Place(new Vec3(-40f, b.Radius, 0f));
            b.Kick(new Vec3(speed, 0f, 0f), Vec3.Zero, new DetRng(1));
            int n = 0; while (b.Vel.Length > 0.02f && n++ < 40000) b.Step(_cfg.Clock.BallDt);
            return b.Pos.X + 40f;
        }

        [Test] public void BallRollMatchesFifaRampBand()
        {
            // FIFA Quality Pro ball-roll band: ball released down a 1 m ramp rolls 4–8 m
            // on an elite-standard (dry or worn) pitch (older FIFA Quality band: 4–10 m). Exit speed of a thin-shell ball rolling down 1 m:
            // v = sqrt(6/5 · g · h) ≈ 3.43 m/s.
            float v = (float)Math.Sqrt(1.2 * 9.81 * 1.0);
            float dry = Roll("dry", v), worn = Roll("worn", v), wet = Roll("wet", v), snow = Roll("snow", v);
            TestContext.WriteLine($"ramp roll: dry {dry:F1} m, worn {worn:F1} m, wet {wet:F1} m, snow {snow:F1} m");
            Assert.That(dry, Is.InRange(4f, 8f));
            Assert.That(worn, Is.InRange(4f, 8f));
            Assert.Greater(wet, dry, "wet grass is faster");
            Assert.Less(snow, worn, "snow is slowest");
        }

        [Test] public void VerticalReboundMatchesFifaBand()
        {
            // FIFA vertical ball rebound: ball dropped from 2 m (bottom of ball), rebound height
            // 0.60–1.00 m (FIFA natural pitch rating system 2022, top band). Air drag included.
            var b = new BallModel(_cfg, "dry");
            b.Place(new Vec3(-40f, 2f + b.Radius, 0f));
            float dt = _cfg.Clock.BallDt; int n = 0; bool bounced = false; float peak = 0f;
            while (n++ < 4000)
            {
                b.Step(dt);
                if (!bounced) { bounced = b.LastContact == BallContact.Ground; continue; }
                peak = Math.Max(peak, b.Pos.Y - b.Radius);
                if (b.Vel.Y < 0f) break;
            }
            TestContext.WriteLine($"rebound from 2 m (dry): {peak:F3} m");
            Assert.IsTrue(bounced);
            Assert.That(peak, Is.InRange(0.60f, 1.00f));
        }

        [Test] public void SameSeedSameFlightBitExact()
        {
            var a = Fly(TestUtil.Launch(30f, 12f), new Vec3(0.1f, 0.2f, 0f), null, 42);
            var b = Fly(TestUtil.Launch(30f, 12f), new Vec3(0.1f, 0.2f, 0f), null, 42);
            Assert.AreEqual(a.Landing, b.Landing);
        }
    }
}
