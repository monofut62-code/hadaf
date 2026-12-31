using System;

namespace Hadaf.Sim.Street
{
    /// Solid bodies: players against each other, and the ball against legs, chests and whoever is on the floor.
    public sealed partial class StreetMatch
    {
        void Separate()
        {
            // Several passes: in a crowd, moving two apart pushes one of them into a third.
            for (int pass = 0; pass < 4; pass++)
                for (int i = 0; i < Men.Length; i++)
                    for (int j = i + 1; j < Men.Length; j++) Part2(Men[i], Men[j], pass == 0);
        }

        /// Where the middle of him is for someone at `from`: a man on the floor is long, not round.
        Vec3 Middle(StreetPlayer p, Vec3 from)
        {
            int since = Tick - p.ActTick;
            bool flat = p.Act == StreetAct.Dive && Tick >= p.ActHit || p.Act == StreetAct.Catch && p.Kind == 1 && p.ActUntil - Tick > 16 || p.Act == StreetAct.Stumble && (p.Kind == 1 && p.ActUntil - Tick > 12 || p.Kind == 3 && since > 16 && p.ActUntil - Tick > 12);
            return flat ? p.Pos + p.ActDir * Clamp(Vec3.Dot(from - p.Pos, p.ActDir), -0.55f, 0.6f) : p.Pos;
        }

        void Part2(StreetPlayer a, StreetPlayer b, bool first)
        {
            var d = (Middle(b, a.Pos) - Middle(a, b.Pos)).Flat; float l = d.Length, gap = T.BodyGap;
            if (l >= gap) return;
            // A dodge brushes past; a leg put in for the ball gets nearer than a body does.
            if (a.Act == StreetAct.Skill || b.Act == StreetAct.Skill) gap = T.SkillGap; else if (a.Act == StreetAct.Tackle || b.Act == StreetAct.Tackle || Owner == a.Id || Owner == b.Id) gap = T.DuelGap;
            if (l >= gap) return;
            var n = l > 1e-3f ? d / l : new Vec3(0f, 0f, 1f);
            // The man on the ball holds his ground; it is the other who gives way.
            float share = Owner == a.Id ? T.CarrierShare : Owner == b.Id ? 1f - T.CarrierShare : 0.5f, push = gap - l;
            a.Pos = Inside(a.Pos - n * (push * share), 0.4f); b.Pos = Inside(b.Pos + n * (push * (1f - share)), 0.4f);
            if (!first) return;
            // And they do not run on through each other: the speed at which they close is lost.
            float vn = Vec3.Dot(b.Vel - a.Vel, n);
            if (a.Side != b.Side && Phase == StreetPhase.Play && OnFeet(a) && OnFeet(b)) { a.LeanTick = b.LeanTick = Tick; if (vn < -T.BumpFrom) Knock(a, b, n, -vn); }
            if (vn < 0f) { a.Vel += n * (vn * share); b.Vel -= n * (vn * (1f - share)); }
        }

        static bool OnFeet(StreetPlayer p) => !p.Keeper && (p.Act == StreetAct.None || p.Act == StreetAct.Pass || p.Act == StreetAct.Shoot);

        /// Shoulder into shoulder. Whoever ran into it with less of his own speed behind him feels it more; the man on the ball is braced for it.
        void Knock(StreetPlayer a, StreetPlayer b, Vec3 n, float speed)
        {
            if (Tick - a.BumpTick < 24 || Tick - b.BumpTick < 24) return; a.BumpTick = b.BumpTick = Tick;
            float into = Math.Max(0f, Vec3.Dot(a.Vel, n)) + 1f + (Owner == a.Id ? 1.2f : 0f), back = Math.Max(0f, -Vec3.Dot(b.Vel, n)) + 1f + (Owner == b.Id ? 1.2f : 0f), forA = back / (into + back);
            a.JoltUntil = Tick + Jolt(speed * forA * 2f); b.JoltUntil = Tick + Jolt(speed * (1f - forA) * 2f);
            var hurt = forA > 0.5f ? a : b; Say(StreetEventType.Bump, hurt.Side, hurt.Id, speed);
        }
        int Jolt(float speed) => Math.Min(T.JoltMost, (int)(speed * T.JoltPerSpeed));

        /// His body is between the ball and the man who wants it.
        bool Covered(StreetPlayer c, StreetPlayer d)
        {
            var way = (Ball.Pos - d.Pos).Flat; float len = way.Length; if (len < 0.3f) return false; way = way / len; var to = (c.Pos - d.Pos).Flat; float along = Vec3.Dot(to, way); return along > 0f && along < len && (to - way * along).Length < 0.24f;
        }

        /// Nobody runs into a man he can see: off the ball he steers round whoever is close in front of him, and keeps an arm's length from the rest.
        void Steer(StreetPlayer p)
        {
            if (p.Act != StreetAct.None || p.Keeper || Owner == p.Id) return;
            if (Tick < p.SetUntil) { p.Sway = p.Move; return; }          // he answers a dodge he has read
            bool duel = Owner >= 0 && p.Id == Presser(p.Side); float want = p.Move.Length; var push = Vec3.Zero; var way = want > 0.05f ? p.Move / want : Vec3.Zero;
            foreach (var q in Men)
            {
                if (q.Id == p.Id || q.Id == Owner && duel) continue;
                var d = (p.Pos - Middle(q, p.Pos)).Flat; float l = d.Length; if (l > T.Room || l < 1e-3f) continue;
                float near = 1f - l / T.Room; d = d / l;
                // Straight in his way: to one side, the side he is already on.
                float ahead = -Vec3.Dot(d, way); if (ahead > 0.4f) { var side = new Vec3(-way.Z, 0f, way.X); float s = Vec3.Dot(d, side); if (Math.Abs(s) < 0.05f) s = p.Id < q.Id ? 1f : -1f; push += side * (Math.Sign(s) * near * ahead * 1.1f); }
                push += d * (near * near * 1.3f);
            }
            if (push.LengthSq > 1e-6f) { var m = p.Move + push; float l = m.Length, max = Math.Max(want, 0.45f); p.Move = l > max ? m / l * max : m; }
            // A change of mind takes a few steps, not one tick.
            p.Sway += (p.Move - p.Sway) * T.Settle; p.Move = p.Sway;
        }

        /// Puts the ball in flight as if `kicker` had just struck it (tests and drills).
        public void Loose(int kicker, Vec3 from, Vec3 velocity, bool shot)
        {
            Owner = -1; _held = false; _pendTick = -1; PassTo = -1; Ball.Place(from); Ball.Kick(velocity, Vec3.Zero, _rng); LastTouch = _lastKicker = kicker; _kickTick = Tick; _kickWasShot = shot; _kickOneTouch = _wallHit = false;
            if (shot) { _shotBy = kicker; _shotTick = Tick; } ReadShot();
        }

        struct Part { public Vec3 A, B; public float R, Bounce; }

        /// The capsules a player is made of this tick; returns how many.
        int PartsOf(StreetPlayer p, Span<Part> s)
        {
            Vec3 At(float along, float y) => p.Pos + p.ActDir * along + new Vec3(0f, y, 0f);
            int since = Tick - p.ActTick;
            if (p.Act == StreetAct.Tackle && p.Kind == 1 || p.Act == StreetAct.Stumble && (p.Kind == 1 && p.ActUntil - Tick > 14 || p.Kind == 3 && since > 16 && p.ActUntil - Tick > 12))
            {
                s[0] = new Part { A = At(-0.55f, 0.22f), B = At(p.Kind == 1 ? 0.75f : 0.5f, 0.16f), R = 0.16f, Bounce = T.LegBounce }; return 1;
            }
            if (p.Act == StreetAct.Dive && Tick >= p.ActHit - 3)
            {
                s[0] = new Part { A = At(-0.4f, 0.35f), B = At(0.45f, 0.45f + 0.4f * Clamp(p.ActAt.Y, 0f, 1.6f)), R = 0.19f, Bounce = T.ChestBounce }; return 1;
            }
            s[0] = new Part { A = p.Pos + new Vec3(0f, 0.12f, 0f), B = p.Pos + new Vec3(0f, 0.85f, 0f), R = 0.17f, Bounce = T.LegBounce };
            s[1] = new Part { A = p.Pos + new Vec3(0f, 1.0f, 0f), B = p.Pos + new Vec3(0f, 1.62f, 0f), R = 0.21f, Bounce = T.ChestBounce };
            if (p.Act != StreetAct.Tackle) return 2;
            s[2] = new Part { A = At(0.1f, 0.4f), B = At(0.62f, 0.14f), R = 0.10f, Bounce = T.LegBounce }; return 3;
        }

        static Vec3 Closest(in Part c, Vec3 p)
        {
            var ab = c.B - c.A; float t = Vec3.Dot(p - c.A, ab) / Math.Max(1e-6f, ab.LengthSq); return c.A + ab * Clamp(t, 0f, 1f);
        }

        /// The ball on its way from `from` to where it is now, against everyone in between: it comes off the point it meets.
        void Bodies(Vec3 from)
        {
            var to = Ball.Pos; var way = to - from; float len = way.Length; int steps = Math.Max(1, (int)MathF.Ceiling(len / 0.05f)); Span<Part> parts = stackalloc Part[3];
            foreach (var p in Men)
            {
                if (p.Id == _lastKicker && Tick - _kickTick < 14 || Vec3.Distance(p.Pos, to.Flat) > 1.6f) continue;
                int n = PartsOf(p, parts);
                for (int s = 1; s <= steps; s++)
                {
                    var at = from + way * (s / (float)steps);
                    for (int i = 0; i < n; i++)
                    {
                        var c = Closest(parts[i], at); var d = at - c; float gap = parts[i].R + Ball.Radius, l = d.Length;
                        if (l >= gap) continue;
                        var nrm = l > 1e-4f ? d / l : way * (-1f / Math.Max(len, 1e-4f)); var rel = Ball.Vel - p.Vel; float vn = Vec3.Dot(rel, nrm);
                        if (vn >= 0f) continue;
                        // Into the body: part of the speed comes back, the rest of it slides on past with a little lost.
                        var slide = rel - nrm * vn; Ball.Vel = p.Vel * 0.5f + slide * T.BodyGrip - nrm * (vn * parts[i].Bounce);
                        var pos = c + nrm * (gap + 1e-3f); pos.Y = Math.Max(Ball.Radius, pos.Y); Ball.Pos = pos; Ball.Spin = Vec3.Zero;
                        if (-vn < 2.5f) return;
                        LastTouch = p.Id; _lastKicker = p.Id; _kickTick = Tick - 9; if (Ball.Vel.Length < 14f) _kickWasShot = false; _kickOneTouch = false; PassTo = -1; ReadShot();
                        Say(StreetEventType.Block, p.Side, p.Id, -vn);
                        return;
                    }
                }
            }
        }
    }
}
