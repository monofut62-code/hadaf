using System;

namespace Hadaf.Sim.Players
{
    /// Attribute-driven locomotion (GDD §6 mappings; Master Prompt §7D: animation follows this root).
    /// Speed follows the Furusawa–Hill–Parkinson sprint model v(t) = vmax (1 − e^(−t/τ)), integrated
    /// exactly per tick, so the time to 95% of top speed is 3τ independent of the tick rate.
    /// Constants are first estimates for elite football (top speed about 9–10 m/s) and are
    /// recalibrated with data in M3 (B-005).
    public static class LocomotionModel
    {
        public const float SprintMin = 6.8f, SprintMax = 9.6f;     // m/s at SprintSpeed 0 and 99
        public const float TauSlow = 1.4f, TauFast = 1.0f;         // s at Acceleration 0 and 99 (t95 = 4.2 s .. 3.0 s)
        public const float RunFraction = 0.65f;                    // speed without the sprint button
        public const float BrakeTauFactor = 0.5f;                  // deceleration is twice as quick
        public const float TurnRateStill = 720f;                   // deg/s when standing
        public const float TurnRateTopMin = 120f, TurnRateTopMax = 300f;  // deg/s at top speed, Agility 0 and 99
        public const float TurnLossMax = 2.4f, TurnLossMin = 0.8f; // 1/s speed loss in a 180° turn, Balance 0 and 99

        public static float TopSpeed(in PlayerAttributes a) => SprintMin + (SprintMax - SprintMin) * PlayerAttributes.N(a.SprintSpeed);
        public static float Tau(in PlayerAttributes a) => TauSlow + (TauFast - TauSlow) * PlayerAttributes.N(a.Acceleration);
        public static float TimeTo95(in PlayerAttributes a) => 3f * Tau(a);
        public static float TurnRateAtTop(in PlayerAttributes a) => TurnRateTopMin + (TurnRateTopMax - TurnRateTopMin) * PlayerAttributes.N(a.Agility);
        public static float TurnLoss(in PlayerAttributes a) => TurnLossMax + (TurnLossMin - TurnLossMax) * PlayerAttributes.N(a.Balance);

        /// One tick. desired: stick direction in pitch space, length 0..1 (sets the wanted speed).
        public static void Step(ref Vec3 pos, ref Vec3 vel, ref float heading, Vec3 desired, bool sprint, in PlayerAttributes a, float dt)
        {
            float vmax = TopSpeed(a);
            float amount = Math.Min(desired.Length, 1f);
            float want = amount * (sprint ? vmax : vmax * RunFraction);
            float speed = vel.Length;
            float tau = Tau(a) * (want < speed ? BrakeTauFactor : 1f);
            speed += (want - speed) * (1f - (float)Math.Exp(-dt / tau));
            if (amount > 0.1f)
            {
                float target = (float)Math.Atan2(desired.Z, desired.X);
                float frac = Math.Min(speed / vmax, 1f);
                float rate = (TurnRateStill + (TurnRateAtTop(a) - TurnRateStill) * frac) * 0.0174532925f;
                float diff = (float)Math.IEEERemainder(target - heading, 2.0 * Math.PI);
                heading += Math.Max(-rate * dt, Math.Min(rate * dt, diff));
                speed *= 1f - Math.Min(Math.Abs(diff) / 3.14159265f, 1f) * TurnLoss(a) * dt;
            }
            speed = Math.Max(speed, 0f);
            vel = new Vec3((float)Math.Cos(heading), 0f, (float)Math.Sin(heading)) * speed;
            pos += vel * dt;
        }
    }
}
