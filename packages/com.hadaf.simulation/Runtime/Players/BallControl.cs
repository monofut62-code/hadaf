using System;
using Hadaf.Sim.Ball;

namespace Hadaf.Sim.Players
{
    /// Possession and touch-based dribbling (M2 P2; mappings in GDD §6). Engine-free and deterministic.
    /// A touch sets the ball's velocity so that the ball, slowed by rolling resistance and air drag
    /// (the same terms as BallModel), runs ahead of a player at constant speed v to a peak separation L.
    /// The push is found by bisection on that 1-D model (PeakLead). The player then catches up and
    /// touches again. The ball physics itself is unchanged.
    public static class BallControl
    {
        public const float ControlRadius = 0.6f;            // m, flat distance from the player to the ball centre
        public const float ControlHeight = 0.5f;            // m, ball centre height for a foot touch
        public const float LoseDistance = 4.0f;             // m: further than this, the ball is loose (above the largest lead)
        public const int MinTouchInterval = 6;              // ticks between two touches by the same player
        public const float LeadBase = 0.35f;                // m, lead at standstill
        public const float LeadPerSpeedMax = 0.30f, LeadPerSpeedMin = 0.15f;   // s: lead grows with speed; BallControl 0..99
        public const float DribbleErrorMaxDeg = 4f, DribbleErrorMinDeg = 0.5f; // touch direction error, BallControl 0..99
        public const float TrapMaxSlow = 10f, TrapMaxFast = 25f;               // m/s relative ball speed a player can control
        public const float FirstTouchLeadMax = 0.08f, FirstTouchLeadMin = 0.01f; // extra lead per m/s of incoming speed
        public const float FirstTouchErrorMaxDeg = 12f, FirstTouchErrorMinDeg = 2f;
        public const float ContestBonus = 0.15f;            // m of effective distance per unit of BallControl in a contest

        /// Documented peak lead of the ball ahead of a dribbler at speed v.
        public static float Lead(float speed, in PlayerAttributes a) =>
            LeadBase + speed * (LeadPerSpeedMax + (LeadPerSpeedMin - LeadPerSpeedMax) * PlayerAttributes.N(a.BallControl));

        public static float TrapMax(in PlayerAttributes a) => TrapMaxSlow + (TrapMaxFast - TrapMaxSlow) * PlayerAttributes.N(a.BallControl);

        public static float RollDecel(BallModel ball) => ball.Surface.RollResist * 9.81f;

        /// Peak separation reached by a ball rolled from s0 at speed u ahead of a player running at constant v.
        public static float PeakLead(BallModel ball, float s0, float u, float v)
        {
            const float h = 1f / 120f;
            float s = s0, b = u, roll = RollDecel(ball);
            for (int i = 0; i < 1200 && b > v; i++) { b -= (roll + ball.DragDecel(b)) * h; s += (b - v) * h; }
            return s;
        }

        /// Ball speed needed so the ball peaks <paramref name="lead"/> ahead of a player at speed v.
        public static float PushSpeed(BallModel ball, float s0, float lead, float v)
        {
            if (lead <= s0) return v;
            float lo = v, hi = v + 15f;
            for (int i = 0; i < 20; i++) { float mid = 0.5f * (lo + hi); if (PeakLead(ball, s0, mid, v) < lead) lo = mid; else hi = mid; }
            return 0.5f * (lo + hi);
        }

        /// Can this player touch the ball now (position and height only)?
        public static bool InReach(Vec3 player, BallModel ball) =>
            ball.Pos.Y <= ControlHeight && (ball.Pos.Flat - player.Flat).Length <= ControlRadius;

        /// Contest score: lower wins (distance, less a bonus for ball control).
        public static float ContestScore(Vec3 player, BallModel ball, in PlayerAttributes a) =>
            (ball.Pos.Flat - player.Flat).Length - ContestBonus * PlayerAttributes.N(a.BallControl);

        /// Plays a touch in direction <paramref name="heading"/> for a player moving at <paramref name="playerVel"/>.
        /// <paramref name="incoming"/> is the ball's speed relative to the player before the touch (0 for a dribble touch).
        public static Vec3 Touch(BallModel ball, Vec3 playerPos, Vec3 playerVel, float heading, in PlayerAttributes a, float incoming, DetRng rng)
        {
            float n = PlayerAttributes.N(a.BallControl);
            float v = playerVel.Length;
            float lead = Lead(v, a) + incoming * (FirstTouchLeadMax + (FirstTouchLeadMin - FirstTouchLeadMax) * n);
            float errDeg = DribbleErrorMaxDeg + (DribbleErrorMinDeg - DribbleErrorMaxDeg) * n;
            if (incoming > 0f) errDeg += (FirstTouchErrorMaxDeg + (FirstTouchErrorMinDeg - FirstTouchErrorMaxDeg) * n) * Math.Min(incoming / 10f, 1f);
            float h = heading + rng.Range(-errDeg, errDeg) * 0.0174532925f;
            var dir = new Vec3((float)Math.Cos(h), 0f, (float)Math.Sin(h));
            float s0 = (ball.Pos.Flat - playerPos.Flat).X * dir.X + (ball.Pos.Flat - playerPos.Flat).Z * dir.Z;
            float vAlong = Math.Max(playerVel.X * dir.X + playerVel.Z * dir.Z, 0f);
            Vec3 u = dir * PushSpeed(ball, s0, lead, vAlong);
            ball.Vel = u; ball.Spin = Vec3.Cross(Vec3.Up, u) * (1f / ball.Radius);   // rolling without slip: no sliding phase
            ball.Pos = new Vec3(ball.Pos.X, ball.Radius, ball.Pos.Z);   // a foot touch keeps the ball on the ground
            return u;
        }
    }
}
