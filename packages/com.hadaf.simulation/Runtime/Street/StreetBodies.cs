using System;

namespace Hadaf.Sim.Street
{
    /// Solid bodies: players against each other, and the ball against legs, chests and whoever is on the floor.
    public sealed partial class StreetMatch
    {
        void Separate()
        {
            for (int i = 0; i < Count; i++)
                for (int j = i + 1; j < Count; j++)
                {
                    var a = Players[i]; var b = Players[j];
                    if (a.Act == StreetAct.Skill || b.Act == StreetAct.Skill) continue;      // a dodge slips past
                    var d = (b.Pos - a.Pos).Flat; float l = d.Length;
                    if (l >= T.BodyGap) continue;
                    var n = l > 1e-3f ? d / l : new Vec3(0f, 0f, 1f);
                    // The man on the ball holds his ground; it is the other who gives way.
                    float share = Owner == i ? T.CarrierShare : Owner == j ? 1f - T.CarrierShare : 0.5f, push = T.BodyGap - l;
                    a.Pos = Inside(a.Pos - n * (push * share), 0.4f); b.Pos = Inside(b.Pos + n * (push * (1f - share)), 0.4f);
                    // And they do not run on through each other: the speed at which they close is lost.
                    float vn = Vec3.Dot(b.Vel - a.Vel, n);
                    if (vn < 0f) { a.Vel += n * (vn * share); b.Vel -= n * (vn * (1f - share)); }
                }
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
            foreach (var p in Players)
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
