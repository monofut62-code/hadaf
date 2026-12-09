using System;
using Hadaf.Sim.Data;

namespace Hadaf.Sim.Ball
{
    /// Capsule (segment + radius) for posts and crossbars.
    public readonly struct Capsule
    {
        public readonly Vec3 A, B; public readonly float Radius;
        public Capsule(Vec3 a, Vec3 b, float r) { A = a; B = b; Radius = r; }

        public Vec3 ClosestPoint(Vec3 p)
        {
            Vec3 ab = B - A;
            float t = Vec3.Dot(p - A, ab) / Vec3.Dot(ab, ab);
            t = Math.Max(0f, Math.Min(1f, t));
            return A + ab * t;
        }
    }

    /// Both goal frames (two posts + crossbar each) built from the rules data.
    /// Posts sit on the goal line (axis at |x| = L/2); inner edges are GoalWidth apart.
    public sealed class GoalFrame
    {
        public readonly Capsule[] Parts;
        public readonly float HalfLength, HalfWidth, GoalHalfWidth, GoalHeight, Depth;

        public GoalFrame(RulesConfig r)
        {
            HalfLength = r.PitchLength * 0.5f; HalfWidth = r.PitchWidth * 0.5f;
            GoalHalfWidth = r.GoalWidth * 0.5f; GoalHeight = r.GoalHeight; Depth = r.GoalDepth;
            float pr = r.PostRadius, zPost = GoalHalfWidth + pr, top = GoalHeight + pr;
            Parts = new Capsule[6];
            int i = 0;
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * HalfLength;
                Parts[i++] = new Capsule(new Vec3(x, 0f, -zPost), new Vec3(x, top, -zPost), pr);
                Parts[i++] = new Capsule(new Vec3(x, 0f, zPost), new Vec3(x, top, zPost), pr);
                Parts[i++] = new Capsule(new Vec3(x, top, -zPost), new Vec3(x, top, zPost), pr);
            }
        }

        /// Earliest time t in [0,1] at which a sphere of radius r moving from p0 to p1 touches
        /// any frame part. Returns false if none. Analytic ray–capsule test (capsule radius inflated by r).
        public bool Sweep(Vec3 p0, Vec3 p1, float r, out float tHit, out int part)
        {
            tHit = float.MaxValue; part = -1;
            Vec3 d = p1 - p0;
            for (int i = 0; i < Parts.Length; i++)
            {
                float t = RayCapsule(p0, d, Parts[i].A, Parts[i].B, Parts[i].Radius + r);
                if (t >= 0f && t <= 1f && t < tHit) { tHit = t; part = i; }
            }
            return part >= 0;
        }

        /// Ray o + d*t against capsule a-b radius rad. Returns smallest t >= 0, or -1.
        /// Starts-inside returns 0 so the caller can resolve the overlap.
        public static float RayCapsule(Vec3 o, Vec3 d, Vec3 a, Vec3 b, float rad)
        {
            Vec3 ba = b - a, oa = o - a;
            float baba = Vec3.Dot(ba, ba), bard = Vec3.Dot(ba, d), baoa = Vec3.Dot(ba, oa);
            float rdoa = Vec3.Dot(d, oa), oaoa = Vec3.Dot(oa, oa), dd = Vec3.Dot(d, d);

            // Already overlapping?
            float tc = Math.Max(0f, Math.Min(1f, baoa / baba));
            if ((o - (a + ba * tc)).LengthSq <= rad * rad) return 0f;
            if (dd < 1e-12f) return -1f;

            float best = -1f;
            float qa = baba * dd - bard * bard;
            if (qa > 1e-12f)
            {
                float qb = baba * rdoa - baoa * bard;
                float qc = baba * oaoa - baoa * baoa - rad * rad * baba;
                float h = qb * qb - qa * qc;
                if (h >= 0f)
                {
                    float t = (-qb - (float)Math.Sqrt(h)) / qa;
                    float y = baoa + t * bard;
                    if (t >= 0f && y > 0f && y < baba) best = t;
                }
            }
            // End caps (spheres at a and b)
            best = MinPositive(best, RaySphere(o, d, dd, a, rad));
            best = MinPositive(best, RaySphere(o, d, dd, b, rad));
            return best;
        }

        static float MinPositive(float a, float b) => b < 0f ? a : (a < 0f || b < a) ? b : a;

        static float RaySphere(Vec3 o, Vec3 d, float dd, Vec3 c, float rad)
        {
            Vec3 oc = o - c;
            float hb = Vec3.Dot(d, oc), hc = Vec3.Dot(oc, oc) - rad * rad;
            float h = hb * hb - dd * hc;
            if (h < 0f) return -1f;
            float t = (-hb - (float)Math.Sqrt(h)) / dd;
            return t >= 0f ? t : -1f;
        }
    }
}
