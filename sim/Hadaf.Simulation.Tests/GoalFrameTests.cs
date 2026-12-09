using System;
using System.Collections.Generic;
using Hadaf.Sim.Ball;
using Hadaf.Sim.Data;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    public class GoalFrameTests
    {
        SimConfig _cfg;
        [SetUp] public void Setup() => _cfg = TestUtil.LoadConfig();

        /// Closest distance between segments p0-p1 and q0-q1 (independent of the model's sweep code).
        static float SegSegDistance(Vec3 p0, Vec3 p1, Vec3 q0, Vec3 q1)
        {
            Vec3 d1 = p1 - p0, d2 = q1 - q0, r = p0 - q0;
            double a = Vec3.Dot(d1, d1), e = Vec3.Dot(d2, d2), f = Vec3.Dot(d2, r);
            double s, t;
            if (a < 1e-12 && e < 1e-12) return r.Length;
            if (a < 1e-12) { s = 0; t = Math.Clamp(f / e, 0, 1); }
            else
            {
                double c = Vec3.Dot(d1, r);
                if (e < 1e-12) { t = 0; s = Math.Clamp(-c / a, 0, 1); }
                else
                {
                    double b = Vec3.Dot(d1, d2), den = a * e - b * b;
                    s = den > 1e-12 ? Math.Clamp((b * f - c * e) / den, 0, 1) : 0;
                    t = (b * s + f) / e;
                    if (t < 0) { t = 0; s = Math.Clamp(-c / a, 0, 1); }
                    else if (t > 1) { t = 1; s = Math.Clamp((b - c) / a, 0, 1); }
                }
            }
            return ((p0 + d1 * (float)s) - (q0 + d2 * (float)t)).Length;
        }

        [Test] public void PostReflectsBall()
        {
            var b = new BallModel(_cfg);
            var post = b.Frame.Parts[4];                                        // +X goal, +Z post
            b.Place(new Vec3(post.A.X - 6f, 1.0f, post.A.Z));
            b.Kick(new Vec3(30f, 0f, 0f), Vec3.Zero, new DetRng(3));
            bool hit = false;
            for (int i = 0; i < 120 && !hit; i++) hit = b.Step(_cfg.Clock.BallDt) == BallContact.Woodwork;
            Assert.IsTrue(hit, "ball aimed at the post must hit it");
            Assert.Less(b.Vel.X, 0f, "ball rebounds back into the pitch");
        }

        [Test] public void NoTunnellingIn10000FastShots()
        {
            var rng = new DetRng(20261209);
            var b = new BallModel(_cfg);
            b.PathLog = new List<Vec3>();
            float minAllowed = b.Radius - 1e-3f;                                // centre-to-surface clearance
            int hits = 0, violations = 0; float worst = float.MaxValue;
            for (int shot = 0; shot < 10000; shot++)
            {
                // Aim at a random point near the +X frame (posts and bar ± 0.4 m), from 6–30 m, at 20–45 m/s.
                var frame = b.Frame;
                float side = rng.NextFloat() < 0.5f ? -1f : 1f;
                Vec3 target = rng.NextFloat() < 0.6f
                    ? new Vec3(frame.HalfLength, rng.Range(0.1f, 2.6f), side * (frame.GoalHalfWidth + rng.Range(-0.4f, 0.4f)))
                    : new Vec3(frame.HalfLength, frame.GoalHeight + rng.Range(-0.4f, 0.4f), rng.Range(-4f, 4f));
                float dist = rng.Range(6f, 30f), ang = rng.Range(-0.7f, 0.7f);
                Vec3 start = new Vec3(target.X - dist * (float)Math.Cos(ang), b.Radius, target.Z - dist * (float)Math.Sin(ang));
                float speed = rng.Range(20f, 45f);
                Vec3 dir = (target - start).Normalized;
                b.Place(start);
                b.Kick(dir * speed + new Vec3(0f, 9.81f * dist / speed * 0.5f, 0f), new Vec3(rng.Range(-5f, 5f), rng.Range(-20f, 20f), rng.Range(-5f, 5f)), rng);
                for (int i = 0; i < 90; i++)
                {
                    b.PathLog.Clear();
                    if (b.Step(_cfg.Clock.BallDt) == BallContact.Woodwork) hits++;
                    for (int k = 0; k + 1 < b.PathLog.Count; k++)
                        foreach (var cap in b.Frame.Parts)
                        {
                            float clear = SegSegDistance(b.PathLog[k], b.PathLog[k + 1], cap.A, cap.B) - cap.Radius;
                            worst = Math.Min(worst, clear);
                            if (clear < minAllowed) violations++;
                        }
                }
            }
            TestContext.WriteLine($"woodwork contacts {hits}, worst clearance {worst * 1000f:F2} mm vs ball radius {b.Radius * 1000f:F1} mm, violations {violations}");
            Assert.Greater(hits, 2000, "the test must actually exercise the frame");
            Assert.AreEqual(0, violations);
        }
    }
}
