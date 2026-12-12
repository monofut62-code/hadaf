using System;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;

namespace Hadaf.Sim.AI
{
    /// Where a goalkeeper stands. Behind an interface so a learned model can replace the rule-based one without
    /// changing callers (GDD §9, Stretch; AI Architecture §4).
    public interface IGoalkeeperPositioner
    {
        /// World position for <paramref name="keeper"/> given the ball as the AI perceives it.
        Vec3 Position(MatchSimulation s, int keeper, Vec3 ball, float lineHeight);
    }

    /// Angle-bisector positioning: on the bisector of the angle the ball makes with the two posts, at a depth
    /// that is small when a shot is likely (the ball close and central) and grows with the ball's distance, so
    /// the keeper can sweep behind a high line.
    public sealed class AngleBisectorKeeper : IGoalkeeperPositioner
    {
        public const float NearDepth = 1.0f, NearSlope = 0.05f;   // m off the line, and per m of ball distance inside 20 m
        public const float FarSlope = 0.14f, MaxDepth = 6f;       // beyond 20 m; MaxDepth grows with the line height

        public static float Depth(float ballDistance, float lineHeight)
        {
            if (ballDistance < 20f) return NearDepth + NearSlope * ballDistance;
            float d = NearDepth + NearSlope * 20f + FarSlope * (ballDistance - 20f);
            return Math.Min(d, MaxDepth + 6f * lineHeight);
        }

        public Vec3 Position(MatchSimulation s, int keeper, Vec3 ball, float lineHeight)
        {
            var side = s.Players[keeper].Side;
            float goalX = -s.AttackSign(side) * s.HalfLength, inward = -Math.Sign(goalX);
            float half = s.Config.Rules.GoalWidth * 0.5f;
            var b = ball.Flat;
            var l = new Vec3(goalX, 0f, -half); var r = new Vec3(goalX, 0f, half);
            Vec3 ul = l - b, ur = r - b;
            Vec3 bis = (ul.Length > 1e-3f ? ul.Normalized : ul) + (ur.Length > 1e-3f ? ur.Normalized : ur);
            float dist = (b - new Vec3(goalX, 0f, 0f)).Length;
            float depth = Depth(dist, lineHeight);
            float x = goalX + inward * depth;
            // Point on the bisector line from the ball with that x (the bisector points from the ball to the goal).
            Vec3 p;
            if (Math.Abs(bis.X) > 1e-3f) { float t = (x - b.X) / bis.X; p = b + bis * t; }
            else p = new Vec3(x, 0f, b.Z);
            if ((b.X - goalX) * inward < depth) p = new Vec3(x, 0f, Math.Max(-half, Math.Min(half, b.Z)));   // ball level with or behind the keeper's line
            float zLim = half + 0.5f * depth;
            return new Vec3(p.X, 0f, Math.Max(-zLim, Math.Min(zLim, p.Z)));
        }
    }
}
