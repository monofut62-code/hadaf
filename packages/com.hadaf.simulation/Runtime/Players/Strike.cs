using System;
using Hadaf.Sim.Ball;
using Hadaf.Sim.Data;

namespace Hadaf.Sim.Players
{
    public enum PassAssist : byte { Low, Medium, High }

    /// Passing and shooting (M2 P3–P4; mappings and cones in GDD §6). Each strike has two steps:
    /// 1. the player's error is drawn inside the documented cone around the intended point;
    /// 2. the launch velocity that takes the ball to that (erred) point is solved against the same
    ///    ball physics on a private copy of the ball.
    /// So the spread of results is the documented cone, and the physics stays the single source of flight.
    /// Deterministic: the only randomness is the match's ball RNG.
    public sealed class Strike
    {
        // Error cones (half-angles, degrees). n = attribute / 99.
        public const float GroundConeMax = 5f, GroundConeMin = 1f;           // Short Passing
        public const float ThroughConeMax = 6f, ThroughConeMin = 1.5f;       // Short Passing
        public const float LobConeMax = 6f, LobConeMin = 1.5f;               // Long Passing (direction)
        public const float LobDistErrMax = 0.10f, LobDistErrMin = 0.03f;     // Long Passing (fraction of distance)
        public const float ShotConeMax = 6f, ShotConeMin = 1f;               // Finishing (placed shot)
        public const float PowerShotConeFactor = 1.6f;                       // power shots are less accurate
        public const float LobElevationDeg = 32f;
        public const float LobBackspin = 25f;                                // rad/s, keeps the ball out of the knuckle regime
        public const float ShotSpin = 12f;                                   // rad/s of topspin on shots (no knuckle)

        public static float AssistFactor(PassAssist a) => a == PassAssist.Low ? 1f : a == PassAssist.Medium ? 0.6f : 0.35f;
        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        public static float GroundCone(in PlayerAttributes a, PassAssist s) => Lerp(GroundConeMax, GroundConeMin, PlayerAttributes.N(a.ShortPassing)) * AssistFactor(s);
        public static float ThroughCone(in PlayerAttributes a, PassAssist s) => Lerp(ThroughConeMax, ThroughConeMin, PlayerAttributes.N(a.ShortPassing)) * AssistFactor(s);
        public static float LobCone(in PlayerAttributes a, PassAssist s) => Lerp(LobConeMax, LobConeMin, PlayerAttributes.N(a.LongPassing)) * AssistFactor(s);
        public static float LobDistErr(in PlayerAttributes a, PassAssist s) => Lerp(LobDistErrMax, LobDistErrMin, PlayerAttributes.N(a.LongPassing)) * AssistFactor(s);
        public static float ShotCone(in PlayerAttributes a, bool power) => Lerp(ShotConeMax, ShotConeMin, PlayerAttributes.N(a.Finishing)) * (power ? PowerShotConeFactor : 1f);
        public static float PlacedShotSpeed(in PlayerAttributes a) => 17f + 5f * PlayerAttributes.N(a.ShotPower);
        public static float PowerShotSpeed(in PlayerAttributes a, float power) => (22f + 10f * PlayerAttributes.N(a.ShotPower)) * (0.8f + 0.2f * power);
        /// Ground pass pace: speed with which the ball reaches the target.
        public static float ArrivalSpeed(float distance) => Math.Max(4f, Math.Min(8f, 3f + 0.15f * distance));

        readonly BallModel _ghost;
        readonly float _dt;
        public Strike(SimConfig cfg, string surface) { _ghost = new BallModel(cfg, surface); _dt = cfg.Clock.BallDt; }

        static float Rad(float deg) => deg * 0.0174532925f;
        static Vec3 Rotate(Vec3 d, float rad) { float c = (float)Math.Cos(rad), s = (float)Math.Sin(rad); return new Vec3(d.X * c - d.Z * s, 0f, d.X * s + d.Z * c); }

        /// Initial rolling speed that leaves the ball with <paramref name="arrive"/> m/s after <paramref name="distance"/> m.
        public static float RollingLaunchSpeed(BallModel ball, float distance, float arrive)
        {
            const float ds = 0.05f;
            float v = arrive, roll = ball.Surface.RollResist * 9.81f;
            for (float s = 0f; s < distance; s += ds) v += (roll + ball.DragDecel(v)) / v * ds;
            return v;
        }

        // ---- Estimate for planners (AI) ----
        // RollingLaunchSpeed integrates in 5 cm steps (about 1000 drag evaluations for a 50 m pass): exact, as the
        // physics needs, but far too slow for an AI that rates 30 candidate passes per decision (measured M3 P10:
        // 1.0 ms per decision on CoreCLR, several ms on Mono). Planners use this table instead: the launch speed for
        // a pass of each 0.5 m of distance up to 64 m (arriving at ArrivalSpeed), built once per ball and surface and
        // read with linear interpolation (error well under 0.05 m/s). The physics keeps the exact integration.
        const float TableStep = 0.5f, TableMax = 64f;
        sealed class LaunchTable { public SurfacePreset Surface; public float[] V; }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BallModel, LaunchTable> _tables =
            new System.Runtime.CompilerServices.ConditionalWeakTable<BallModel, LaunchTable>();

        /// Launch speed of a ground pass of <paramref name="distance"/> m that arrives at ArrivalSpeed, from a table
        /// (see above). Deterministic: the table is a pure function of the ball and surface.
        public static float EstimatedPassLaunchSpeed(BallModel ball, float distance)
        {
            float d = Math.Max(distance, 1f);
            if (d >= TableMax) return RollingLaunchSpeed(ball, d, ArrivalSpeed(d));
            var t = _tables.GetValue(ball, _ => new LaunchTable());
            var v = t.V;
            if (v == null || !ReferenceEquals(t.Surface, ball.Surface))
            {
                int n = (int)(TableMax / TableStep) + 1;
                v = new float[n];
                for (int k = 0; k < n; k++) { float dk = Math.Max(k * TableStep, 1f); v[k] = RollingLaunchSpeed(ball, dk, ArrivalSpeed(dk)); }
                lock (t) { t.V = v; t.Surface = ball.Surface; }
            }
            float x = d / TableStep;
            int i = (int)x;
            float f = x - i;
            return v[i] + (v[i + 1] - v[i]) * f;
        }

        static void Roll(BallModel ball, Vec3 dir, float speed)
        {
            ball.Pos = new Vec3(ball.Pos.X, ball.Radius, ball.Pos.Z);
            ball.Vel = dir * speed;
            ball.Spin = Vec3.Cross(Vec3.Up, ball.Vel) * (1f / ball.Radius);
        }

        /// Ground pass (also the through ball, with its own cone): rolls the ball toward <paramref name="target"/>.
        /// Returns the erred aim direction.
        public Vec3 GroundPass(BallModel ball, Vec3 target, float coneDeg, DetRng rng)
        {
            Vec3 d = (target - ball.Pos).Flat;
            float dist = Math.Max(d.Length, 1f);
            Vec3 dir = Rotate(d.Normalized, Rad(rng.Range(-coneDeg, coneDeg)));
            Roll(ball, dir, RollingLaunchSpeed(ball, dist, ArrivalSpeed(dist)));
            return dir;
        }

        /// Lofted pass: lands at the target, erred in direction and distance inside the documented cone.
        /// Returns the intended (erred) landing point.
        public Vec3 LobPass(BallModel ball, Vec3 target, float coneDeg, float distErr, DetRng rng)
        {
            Vec3 d = (target - ball.Pos).Flat;
            float dist = Math.Max(d.Length, 3f);
            Vec3 dir = Rotate(d.Normalized, Rad(rng.Range(-coneDeg, coneDeg)));
            dist *= 1f + rng.Range(-distErr, distErr);
            Vec3 land = new Vec3(ball.Pos.X, 0f, ball.Pos.Z) + dir * dist;
            float el = Rad(LobElevationDeg);
            Vec3 spin = Vec3.Cross(dir, Vec3.Up) * LobBackspin;
            float lo = 2f, hi = 40f;
            for (int i = 0; i < 24; i++)
            {
                float mid = 0.5f * (lo + hi);
                if (LandingDistance(ball, (dir * (float)Math.Cos(el) + Vec3.Up * (float)Math.Sin(el)) * mid, spin) < dist) lo = mid; else hi = mid;
            }
            float u = 0.5f * (lo + hi);
            ball.Vel = (dir * (float)Math.Cos(el) + Vec3.Up * (float)Math.Sin(el)) * u;
            ball.Spin = spin;
            return land;
        }

        float LandingDistance(BallModel ball, Vec3 v, Vec3 w)
        {
            _ghost.CopyStateFrom(ball); _ghost.Vel = v; _ghost.Spin = w;
            Vec3 start = ball.Pos.Flat;
            bool up = false;
            for (int i = 0; i < 1200; i++)
            {
                var c = _ghost.Step(_dt);
                if (_ghost.Pos.Y > ball.Radius + 0.05f) up = true;
                if (up && (c == BallContact.Ground || _ghost.Pos.Y <= ball.Radius + 1e-3f)) break;
            }
            return (_ghost.Pos.Flat - start).Length;
        }

        /// Shot: aim point on the goal-line plane x = goalX (z across, y height). The error is a point drawn
        /// uniformly in the disc of radius D·tan(cone) around the aim; the launch is then solved so the ball
        /// crosses the plane there. Returns the erred aim point.
        public Vec3 Shoot(BallModel ball, float goalX, float aimZ, float aimY, float speed, float coneDeg, DetRng rng)
        {
            float dx = goalX - ball.Pos.X;
            float D = (new Vec3(goalX, aimY, aimZ) - ball.Pos).Length;
            float r = D * (float)Math.Tan(Rad(coneDeg)) * (float)Math.Sqrt(rng.NextFloat());
            float a = rng.Range(0f, 6.2831853f);
            Vec3 aim = new Vec3(goalX, aimY + r * (float)Math.Sin(a), aimZ + r * (float)Math.Cos(a));
            SolveShot(ball, aim, speed, Math.Sign(dx));
            return aim;
        }

        /// Sets ball.Vel/Spin so the ball crosses x = aim.X at (aim.Y, aim.Z), at launch speed <paramref name="speed"/>.
        public void SolveShot(BallModel ball, Vec3 aim, float speed, float sign)
        {
            Vec3 target = aim;
            for (int it = 0; it < 8; it++)
            {
                Vec3 dir = (target - ball.Pos).Normalized;
                Vec3 v = dir * speed;
                Vec3 w = Vec3.Cross(Vec3.Up, dir.Flat.Normalized) * ShotSpin;   // topspin
                if (it == 0) { ball.Vel = v; ball.Spin = w; }
                if (!Crossing(ball, v, w, aim.X, sign, out Vec3 hit)) { target = target + Vec3.Up * 0.5f; continue; }
                Vec3 miss = new Vec3(0f, aim.Y - hit.Y, aim.Z - hit.Z);
                ball.Vel = v; ball.Spin = w;
                if (miss.Length < 0.01f) return;
                target = target + miss;
            }
        }

        bool Crossing(BallModel ball, Vec3 v, Vec3 w, float planeX, float sign, out Vec3 hit)
        {
            _ghost.CopyStateFrom(ball); _ghost.Vel = v; _ghost.Spin = w;
            Vec3 prev = _ghost.Pos;
            for (int i = 0; i < 1200; i++)
            {
                _ghost.Step(_dt);
                Vec3 p = _ghost.Pos;
                if ((p.X - planeX) * sign >= 0f)
                {
                    float t = (planeX - prev.X) / (p.X - prev.X);
                    hit = prev + (p - prev) * t;
                    return true;
                }
                prev = p;
            }
            hit = _ghost.Pos; return false;
        }
    }
}
