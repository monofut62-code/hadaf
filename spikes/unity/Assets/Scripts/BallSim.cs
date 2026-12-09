using UnityEngine;

namespace Spike
{
    /// Custom ball integrator (spike port of the Godot version; same constants).
    /// Unity axes: +Y up, metres, seconds, radians. (tune) = starting value.
    public class BallSim
    {
        public const float R = 0.11f, M = 0.43f, Rho = 1.225f;
        public static readonly float Area = Mathf.PI * R * R;
        static readonly Vector3 G = new Vector3(0f, -9.81f, 0f);

        public Vector3 Pos = new Vector3(0f, R, 0f), Vel, Spin;
        public float Restitution = 0.62f, Friction = 0.55f, RollResist = 0.045f, SpinTau = 8f, KnuckleAmp = 1.2f;
        int _seed = 1;
        float _t;

        public void Reset(Vector3 p, int seed = 1) { Pos = p; Vel = Vector3.zero; Spin = Vector3.zero; _seed = seed; _t = 0f; }
        public void Kick(Vector3 v, Vector3 w) { Vel = v; Spin = w; }

        public static float DragCoefficient(float speed)
        {
            float t = Mathf.Clamp01((speed - 12f) / 3f);
            t = t * t * (3f - 2f * t);
            return Mathf.Lerp(0.45f, 0.17f, t);
        }

        public static float LiftCoefficient(float s) => Mathf.Clamp(1.2f * s, 0f, 0.35f);

        public void Step(float dt)
        {
            _t += dt;
            float speed = Vel.magnitude;
            Vector3 acc = G;
            if (speed > 0.01f)
            {
                acc += -0.5f * Rho * Area * DragCoefficient(speed) * speed * Vel / M;
                float w = Spin.magnitude;
                if (w > 0.01f)
                {
                    float cl = LiftCoefficient(R * w / speed);
                    acc += 0.5f * Rho * Area * cl * speed * speed * Vector3.Cross(Spin, Vel).normalized / M;
                }
                else if (speed > 15f && Pos.y > R + 0.05f)
                {
                    Vector3 side = Vector3.Cross(Vector3.up, Vel).normalized;
                    acc += side * KnuckleAmp * Mathf.Sin(_t * 9f + (_seed % 997) * 0.37f);
                }
            }
            Vel += acc * dt;
            Pos += Vel * dt;
            Spin *= Mathf.Exp(-dt / SpinTau);
            Ground(dt);
        }

        void Ground(float dt)
        {
            if (Pos.y > R) return;
            Pos.y = R;
            Vector3 n = Vector3.up;
            if (Vel.y < -0.4f)
            {
                float vyIn = -Vel.y;
                Vel.y = vyIn * Restitution;
                Vector3 vt = new Vector3(Vel.x, 0f, Vel.z);
                Vector3 slip = vt + Vector3.Cross(Spin, -R * n);
                float sl = slip.magnitude;
                if (sl > 1e-4f)
                {
                    float k = Mathf.Min(Friction * (1f + Restitution) * vyIn / sl, 2f / 7f);
                    Vector3 dv = -slip * k;
                    Vel += dv;
                    Spin += (5f / (2f * R)) * Vector3.Cross(-n, dv);
                }
            }
            else
            {
                Vector3 vt = new Vector3(Vel.x, 0f, Vel.z);
                float s = vt.magnitude;
                if (s > 1e-4f) vt = vt * Mathf.Max(s - RollResist * 9.81f * dt, 0f) / s;
                Vel = vt;
                Vector3 roll = Vector3.Cross(n, vt) / R;
                Spin = new Vector3(roll.x, Spin.y * 0.98f, roll.z);
            }
        }
    }
}
