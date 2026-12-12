using System;
using Hadaf.Sim.Events;
using Hadaf.Sim.Match;

namespace Hadaf.Sim.AI
{
    /// Pitch control for the debug heat map (AI Architecture §2 and §7): for each cell of a grid over the pitch, the
    /// Home team's share of control, from the difference between the two teams' fastest time to reach the cell
    /// (PitchValue.ReachTime, Spearman-style). 1 = Home reaches it clearly first, 0 = Away does. Read-only.
    public static class PitchControl
    {
        public const float TimeScale = 0.45f;   // s: a time advantage of this much gives about 73% control

        /// Fills <paramref name="homeShare"/> (cols × rows, row-major, row 0 at z = −halfWidth, column 0 at
        /// x = −halfLength) with the Home team's control of each cell centre.
        public static void Compute(MatchSimulation s, int cols, int rows, float[] homeShare)
        {
            if (homeShare == null || homeShare.Length < cols * rows) throw new ArgumentException("grid too small", nameof(homeShare));
            float hl = s.HalfLength, hw = s.HalfWidth;
            float cw = 2f * hl / cols, ch = 2f * hw / rows;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    var p = new Vec3(-hl + (c + 0.5f) * cw, 0f, -hw + (r + 0.5f) * ch);
                    float home = float.MaxValue, away = float.MaxValue;
                    for (int i = 0; i < 22; i++)
                    {
                        if (s.SentOff(i)) continue;
                        float t = PitchValue.ReachTime(s.Players[i].Pos, p);
                        if (s.Players[i].Side == TeamSide.Home) home = Math.Min(home, t); else away = Math.Min(away, t);
                    }
                    homeShare[r * cols + c] = PitchValue.Sigmoid((away - home) / TimeScale);
                }
        }
    }
}
