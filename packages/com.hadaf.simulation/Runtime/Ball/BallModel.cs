using System;
using System.Collections.Generic;
using Hadaf.Sim.Data;

namespace Hadaf.Sim.Ball
{
    public enum BallContact : byte { None, Ground, Woodwork, Net }

    /// Ball flight and contact model on the fixed ball tick (Physics Specification §2).
    /// Forces: gravity; quadratic drag with drag-crisis Cd(v); Magnus lift Cl(S) along ω×v;
    /// exponential spin decay; seeded knuckle force for low-spin fast balls.
    /// Contacts: ground bounce with friction and spin transfer, rolling with resistance,
    /// continuous (swept) collision with posts and crossbars, a cheap damping net.
    public sealed class BallModel
    {
        public Vec3 Pos, Vel, Spin;
        public BallContact LastContact;
        public float LastContactSpeed;
        public Vec3 LastContactPoint;

        /// When set, every start, contact and end position of each step is appended (tests, debug overlay).
        public List<Vec3> PathLog;

        readonly BallConfig _b;
        readonly GoalFrame _frame;
        SurfacePreset _surface;
        readonly float _r, _m, _area;
        float _knucklePhase, _time;

        public float Radius => _r;
        public GoalFrame Frame => _frame;

        public BallModel(SimConfig cfg, string surface = "dry")
        {
            _b = cfg.Ball; _frame = new GoalFrame(cfg.Rules);
            _r = cfg.Rules.BallRadius; _m = cfg.Rules.BallMass;
            _area = 3.14159265f * _r * _r;
            SetSurface(cfg.Surfaces[surface]);
            Pos = new Vec3(0f, _r, 0f);
        }

        public void SetSurface(SurfacePreset s) => _surface = s;
        public SurfacePreset Surface => _surface;

        public void Place(Vec3 p) { Pos = p; Vel = Vec3.Zero; Spin = Vec3.Zero; }

        /// Copies the full dynamic state of another ball (for prediction on a separate instance).
        public void CopyStateFrom(BallModel o)
        {
            Pos = o.Pos; Vel = o.Vel; Spin = o.Spin; _surface = o._surface;
            _knucklePhase = o._knucklePhase; _time = o._time;
        }

        public void Kick(Vec3 velocity, Vec3 spin, DetRng rng)
        {
            Vel = velocity; Spin = spin;
            _knucklePhase = rng.Range(0f, 6.2831853f);
        }

        public float DragCoefficient(float speed)
        {
            float t = (speed - _b.CrisisStart) / (_b.CrisisEnd - _b.CrisisStart);
            t = Math.Max(0f, Math.Min(1f, t));
            t = t * t * (3f - 2f * t);
            return _b.CdLow + (_b.CdHigh - _b.CdLow) * t;
        }

        /// Deceleration from air drag alone at this speed (m/s²). Read-only helper for ball-control planning.
        public float DragDecel(float speed) => 0.5f * _b.AirDensity * _area / _m * DragCoefficient(speed) * speed * speed;

        public float LiftCoefficient(float spinParameter) => Math.Max(0f, Math.Min(_b.LiftMax, _b.LiftSlope * spinParameter));

        public Vec3 Acceleration(Vec3 vel, Vec3 spin, bool airborne)
        {
            Vec3 acc = new Vec3(0f, -9.81f, 0f);
            float speed = vel.Length;
            if (speed < 0.01f) return acc;
            float q = 0.5f * _b.AirDensity * _area / _m;
            acc += vel * (-q * DragCoefficient(speed) * speed);
            float w = spin.Length;
            if (w > 0.01f)
            {
                Vec3 dir = Vec3.Cross(spin, vel).Normalized;
                acc += dir * (q * LiftCoefficient(_r * w / speed) * speed * speed);
            }
            if (airborne && speed > _b.KnuckleMinSpeed && w < _b.KnuckleMaxSpin)
            {
                Vec3 side = Vec3.Cross(Vec3.Up, vel).Normalized;
                acc += side * (_b.KnuckleAmp * (float)Math.Sin(_time * 9f + _knucklePhase));
            }
            return acc;
        }

        /// Advance one ball tick. Returns the first contact of the step (for events).
        public BallContact Step(float dt)
        {
            _time += dt;
            LastContact = BallContact.None;
            Vec3 p0 = Pos;
            PathLog?.Add(p0);

            bool airborne = Pos.Y > _r + 1e-4f || Vel.Y > 0.01f;
            // Semi-implicit Euler (same scheme as the validated spike).
            Vel += Acceleration(Vel, Spin, airborne) * dt;
            Vec3 p1 = Pos + Vel * dt;

            // Continuous collision against posts and crossbars.
            float remaining = 1f;
            int iter = 0;
            for (; iter < 4 && _frame.Sweep(p0, p1, _r, out float t, out int part); iter++)
            {
                Vec3 hit = p0 + (p1 - p0) * t;
                var cap = _frame.Parts[part];
                Vec3 n = (hit - cap.ClosestPoint(hit)).Normalized;
                if (n.LengthSq < 0.5f) n = (p0 - hit).Normalized;
                hit = cap.ClosestPoint(hit) + n * (cap.Radius + _r + 1e-4f);    // resolve exactly to contact distance
                float vn = Vec3.Dot(Vel, n);
                if (vn < 0f)
                {
                    LastContactSpeed = -vn;
                    Vel -= n * ((1f + _b.WoodRestitution) * vn);
                    Vel *= 0.97f;                                                 // tangential loss on the round frame
                    Spin *= 0.6f;
                }
                if (LastContact == BallContact.None) { LastContact = BallContact.Woodwork; LastContactPoint = hit; }
                PathLog?.Add(hit);
                remaining *= (1f - t);
                p0 = hit;
                p1 = hit + Vel * (dt * remaining);
            }
            // Still colliding after the iteration budget (e.g. wedged in the post–bar corner):
            // stop at the first contact rather than move through the frame.
            if (iter == 4 && _frame.Sweep(p0, p1, _r, out float tLast, out _)) p1 = p0 + (p1 - p0) * (tLast * 0.99f);
            Pos = p1;

            Spin *= (float)Math.Exp(-dt / _b.SpinDecayTau);
            Net();
            Ground(dt);
            PathLog?.Add(Pos);
            return LastContact;
        }

        /// Cheap net: inside the goal volume, the back, side and roof planes absorb the ball.
        /// Applies only when the ball centre is inside the goal mouth's footprint; a ball beside
        /// or above the goal (outside the frame) is never pulled in. Outer side netting: M4.
        void Net()
        {
            float ax = Math.Abs(Pos.X), gl = _frame.HalfLength;
            if (ax <= gl + _r) return;
            if (Math.Abs(Pos.Z) > _frame.GoalHalfWidth || Pos.Y > _frame.GoalHeight) return;
            float s = Math.Sign(Pos.X);
            bool hit = false;
            if (ax > gl + _frame.Depth - _r) { Pos.X = s * (gl + _frame.Depth - _r); if (Vel.X * s > 0) { Vel.X *= -0.1f; hit = true; } }
            if (Math.Abs(Pos.Z) > _frame.GoalHalfWidth - _r) { float sz = Math.Sign(Pos.Z); Pos.Z = sz * (_frame.GoalHalfWidth - _r); if (Vel.Z * sz > 0) { Vel.Z *= -0.1f; hit = true; } }
            if (Pos.Y > _frame.GoalHeight - _r) { Pos.Y = _frame.GoalHeight - _r; if (Vel.Y > 0) { Vel.Y *= -0.1f; hit = true; } }
            if (hit)
            {
                Vel *= 0.35f; Spin *= 0.3f;
                if (LastContact == BallContact.None) { LastContact = BallContact.Net; LastContactPoint = Pos; }
            }
        }

        void Ground(float dt)
        {
            if (Pos.Y > _r) return;
            Pos.Y = _r;
            var n = Vec3.Up;
            if (Vel.Y < -0.4f)
            {
                float vyIn = -Vel.Y;
                Vel.Y = vyIn * _surface.Restitution;
                Vec3 vt = Vel.Flat;
                Vec3 slip = vt + Vec3.Cross(Spin, n * -_r);
                float sl = slip.Length;
                if (sl > 1e-4f)
                {
                    float k = Math.Min(_surface.Friction * (1f + _surface.Restitution) * vyIn / sl, 2f / 7f);
                    Vec3 dv = slip * -k;
                    Vel += dv;
                    Spin += Vec3.Cross(-n, dv) * (5f / (2f * _r));
                }
                if (LastContact == BallContact.None) { LastContact = BallContact.Ground; LastContactSpeed = vyIn; LastContactPoint = Pos; }
            }
            else
            {
                Vec3 vt = Vel.Flat;
                float s = vt.Length;
                if (s > 1e-4f) vt = vt * (Math.Max(s - _surface.RollResist * 9.81f * dt, 0f) / s);
                Vel = vt;
                Vec3 roll = Vec3.Cross(n, vt) / _r;
                Spin = new Vec3(roll.X, Spin.Y * 0.98f, roll.Z);
            }
        }

        public void Hash(ref StateHasher h) { h.Add(Pos); h.Add(Vel); h.Add(Spin); h.Add(_knucklePhase); h.Add(_time); }
    }
}
