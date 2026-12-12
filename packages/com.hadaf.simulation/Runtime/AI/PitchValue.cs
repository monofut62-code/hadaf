using System;

namespace Hadaf.Sim.AI
{
    /// Value of the ball at a point, in the attacking team's frame: x in metres toward the opponents' goal
    /// (−hl at the own goal line, +hl at theirs), z across the pitch. All values are probabilities of a goal.
    ///
    /// - XG: chance that a shot from the point scores, from the angle the goal mouth subtends (θ):
    ///   1 − exp(−0.75 θ^2.2). Calibrated to open-play rules of thumb: about 0.6 at 6 m, 0.25 at the penalty
    ///   spot, 0.08 at 20 m and 0.03 at 30 m (central).
    /// - XT: expected threat, the chance that possession at the point leads to a goal: the larger of 0.9 × XG and
    ///   0.006 + 0.17 exp(−d / 17), with d the distance to the goal centre (about 0.006 at the own goal,
    ///   0.014 at halfway, 0.045 at 25 m). A smooth stand-in for a learned xT grid (Singh 2018).
    public static class PitchValue
    {
        public static float GoalAngle(float x, float z, float hl, float halfGoal)
        {
            float dx = Math.Max(0.1f, hl - x);
            float a1 = (float)Math.Atan2(halfGoal - z, dx), a2 = (float)Math.Atan2(-halfGoal - z, dx);
            return Math.Abs(a1 - a2);
        }

        public static float XG(float x, float z, float hl, float halfGoal)
        {
            float t = GoalAngle(x, z, hl, halfGoal);
            return 1f - (float)Math.Exp(-0.75 * Math.Pow(t, 2.2));
        }

        public static float XT(float x, float z, float hl, float halfGoal)
        {
            float dx = hl - x, d = (float)Math.Sqrt(dx * dx + z * z);
            return Math.Max(0.9f * XG(x, z, hl, halfGoal), 0.006f + 0.17f * (float)Math.Exp(-d / 17f));
        }

        /// Time for a player to reach a point (s): a reaction, then running at <paramref name="speed"/>; the first
        /// <paramref name="reach"/> metres need no running (a leg can stretch for the ball).
        public static float ReachTime(Vec3 from, Vec3 to, float speed = 7f, float react = 0.25f, float reach = 0.8f) =>
            Math.Max(0f, (to - from).Flat.Length - reach) / speed + react;

        public static float Sigmoid(float x) => 1f / (1f + (float)Math.Exp(-x));
    }
}
