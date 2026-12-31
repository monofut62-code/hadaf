using System;

namespace Hadaf.Sim.Street
{
    /// The players nobody is holding: keepers, team-mates and the whole of an AI side.
    public sealed partial class StreetMatch
    {
        void Think(StreetPlayer p)
        {
            if (p.Keeper) { KeeperThink(p); return; }
            if (Owner == p.Id) { CarrierThink(p); return; }
            if (Owner >= 0 && Players[Owner].Side == p.Side) { Support(p); return; }
            if (Owner < 0)
            {
                // A rival's kick is read only after a moment; until then he goes on defending.
                bool late = _lastKicker >= 0 && Players[_lastKicker].Side != p.Side && Tick - _kickTick < Ai[p.Side].React;
                if (p.Id == PassTo || !late && p.Id == Chaser(p.Side)) { RunTo(p, Meet(p), true, 0.25f); return; }
                if (_lastKicker >= 0 && Players[_lastKicker].Side == p.Side) { Support(p); return; }
            }
            Defend(p);
        }

        void RunTo(StreetPlayer p, Vec3 at, bool sprint, float close = 0.5f)
        {
            var d = (at - p.Pos).Flat; float l = d.Length;
            if (l < 0.12f) return;
            p.Move = l > close ? d / l : d / close * 0.8f;
            p.Sprint = sprint && l > 1.5f;
        }

        /// The outfielder of a side who gets to the loose ball first. One the human holds counts too, so a team-mate does not crowd him.
        int Chaser(int side)
        {
            int best = -1; float bd = float.MaxValue;
            for (int i = side * PerSide + 1; i < (side + 1) * PerSide; i++)
            {
                if (Players[i].Off) continue;
                float d = Vec3.Distance(Players[i].Pos, Meet(Players[i])) + (Players[i].Act == StreetAct.Stumble ? 4f : 0f);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        // ------------------------------------------------------------------ with the ball
        void CarrierThink(StreetPlayer p)
        {
            var skill = Ai[p.Side]; int dir = Dir(p.Side);
            var goal = GoalOf(1 - p.Side);
            p.Move = p.SpotTick > _gainTick ? p.Spot : (goal - p.Pos).Flat.Normalized;
            float near = NearestRival(p.Pos, p.Side, out int rival);
            p.Sprint = near > 2.5f;
            if (_pendTick >= 0 || !Free(p)) return;
            // A tackle on its way in is the moment to dodge; how often he sees it coming is his skill.
            if (rival >= 0 && near < 2f && Players[rival].Act == StreetAct.Tackle && Tick - Players[rival].ActTick == 3 && Tick >= p.SkillReady && _rng.NextFloat() < (skill.Dodge + p.Gift.Dodge) * 1.6f)
            {
                var a = (Players[rival].Pos - p.Pos).Flat.Normalized; var q = new Vec3(-a.Z, 0f, a.X);
                if (Vec3.Dot(q, (goal - p.Pos).Flat) < 0f) q = -q;
                // A foot he rolls it away from, a slide he drags it back from; or by him, which beats both.
                StartSkill(p, _rng.NextFloat() < 0.5f ? (a * 0.5f + q).Normalized : Players[rival].Kind == 1 ? -a : q);
                return;
            }
            // Their keeper is coming out at him: over him, past him along the floor, or round him when he is near.
            var gk = Players[(1 - p.Side) * PerSide]; float gd = Vec3.Distance(gk.Pos, p.Pos);
            if (skill.Wise && Rushing(1 - p.Side) && gd < 6f && Vec3.Distance(p.Pos, goal) < 11f)
            {
                if (gd < 2.6f && Tick >= p.SkillReady && _rng.NextFloat() < (skill.Dodge + p.Gift.Dodge) * 0.35f) { var a = (gk.Pos - p.Pos).Flat.Normalized; var q = new Vec3(-a.Z, 0f, a.X); if (q.Z * p.Pos.Z > 0f) q = -q; StartSkill(p, (a * 0.6f + q).Normalized); return; }
                if (gd > 2.4f && _rng.NextFloat() < skill.First * 0.12f) { if (CanChip(p) && _rng.NextFloat() < 0.5f) Chip(p, skill.Aim * 0.6f); else Shoot(p, KeeperGap(p.Side) * (T.GoalWidth * 0.5f - 0.4f), 0.5f, skill.Aim); return; }
            }
            int since = Tick - _gainTick;
            bool first = since == 2;                                     // a chance to play it first time
            if (first && _rng.NextFloat() >= skill.First) return;
            if (!first && (since < skill.Settle || (Tick + p.Id) % skill.Think != 0)) return;

            float dist = Vec3.Distance(p.Pos, goal);
            // shoot?
            float shot = -1f, z = KeeperGap(p.Side) * (T.GoalWidth * 0.5f - 0.4f), here = 0f;
            if (dist < skill.Range && Math.Abs(p.Pos.Z) < 3f + (goal.X * dir - p.Pos.X * dir) * 1.4f)
            {
                float open; if (skill.Wise) { z = Corner(p, out open); here = Chance(p.Pos, p.Side); } else open = LaneOpen(Ball.Pos.Flat, new Vec3(goal.X, 0f, z), p.Side, false);
                shot = 1.0f - dist / (skill.Range * 1.3f) + 0.35f * Math.Min(1f, open) - (open < 0.55f ? 0.6f : 0f) + _rng.Range(-0.12f, 0.12f);
            }
            // pass?
            float bestPass = -1f; int to = -1; bool wall = false, lob = false; Vec3 bounce = Vec3.Zero; var ball = Ball.Pos.Flat;
            foreach (var m in Men)
            {
                if (m.Side != p.Side || m.Id == p.Id || m.Keeper) continue;
                var at = Lead(p, m); float d = Vec3.Distance(ball, at);
                if (d < 2.5f) continue;
                float room = Math.Min(1f, NearestRival(at, p.Side, out _) / 3.5f), gain = (at.X - p.Pos.X) * dir / 14f;
                float baseScore = 0.40f * room + 0.55f * gain + _rng.Range(-0.08f, 0.08f);
                // A man better placed than he is himself is worth giving it to.
                if (skill.Wise) baseScore += 0.75f * Math.Max(0f, Chance(at, p.Side) - here) + (Tick < m.RunUntil && gain > 0f ? 0.12f : 0f);
                float lane = PassMargin(ball, at, p.Side, 0f);
                if (lane > 0.5f && baseScore + 0.25f > bestPass) { bestPass = baseScore + 0.25f; to = m.Id; wall = lob = false; }
                // A leg in the way and room behind it: over the top.
                if (skill.Wise && lane < 0.3f && d > 5f && d < 14f && room > 0.6f && gain > 0.1f && near > 1.4f && baseScore + 0.04f > bestPass) { bestPass = baseScore + 0.04f; to = m.Id; wall = false; lob = true; }
                for (int w = 0; w < 2; w++)
                {
                    if (!Bank(ball, at, w, p.Side, out var b)) continue;
                    float l2 = Math.Min(PassMargin(ball, b, p.Side, 0f), PassMargin(b, at, p.Side, Vec3.Distance(ball, b) / PassPace));
                    if (l2 > 0.4f && baseScore + 0.22f > bestPass) { bestPass = baseScore + 0.22f; to = m.Id; wall = true; lob = false; bounce = b; }
                }
            }
            float carry = 0.50f + (near > 3f ? 0.25f : 0f) - (near < 1.5f ? 0.38f : 0f) + (since < 40 ? 0.12f : 0f);
            if (first) { if (shot > 0.75f) { Shoot(p, z, AiPower(dist), skill.Aim); return; } if (bestPass > 0.70f && !lob && _rng.NextFloat() < 0.4f) Pass(p, to, wall, bounce); return; }

            if (shot > 0.62f && shot > bestPass) { Shoot(p, z, AiPower(dist), skill.Aim); return; }
            if (near < 2.1f && Tick >= p.SkillReady && Vec3.Dot((Players[rival].Pos - p.Pos).Flat, p.Forward) > 0f && _rng.NextFloat() < (skill.Dodge + p.Gift.Dodge) * 0.3f)
            {
                // Round him on the side with more room, or straight through his legs when he has committed.
                var a = (Players[rival].Pos - p.Pos).Flat.Normalized; var side = new Vec3(-a.Z, 0f, a.X);
                if (side.Z * p.Pos.Z > 0f) side = -side;
                // Legs that stand still are shut: not through those.
                StartSkill(p, _rng.NextFloat() < 0.35f ? Players[rival].Still >= T.StillTicks || Players[rival].Keeper ? side : a : (a * 0.75f + side * 0.66f).Normalized);
                return;
            }
            if (to >= 0 && bestPass > carry) { if (lob) Lob(p, to); else Pass(p, to, wall, bounce); return; }
            p.Spot = Path(p, goal); p.SpotTick = Tick;
        }

        float AiPower(float dist) => Clamp(0.35f + dist * 0.045f + _rng.Range(-0.15f, 0.15f), 0.2f, 0.95f);

        /// The best of twelve directions to dribble in: toward goal, away from rivals and walls.
        Vec3 Path(StreetPlayer p, Vec3 goal)
        {
            var toGoal = (goal - p.Pos).Flat.Normalized; Vec3 best = toGoal; float bs = float.MinValue;
            for (int k = 0; k < 12; k++)
            {
                float a = k * MathF.PI / 6f; var d = new Vec3(MathF.Cos(a), 0f, MathF.Sin(a));
                var at = p.Pos + d * 2.4f;
                float s = Vec3.Dot(d, toGoal) * 0.9f + 0.45f * Math.Min(3f, NearestRival(at, p.Side, out _));
                s += 0.8f * Math.Min(1.3f, NearestRival(p.Pos + d * 1.1f, p.Side, out _));
                if (Math.Abs(at.Z) > HalfWidth - 0.8f || Math.Abs(at.X) > HalfLength - 0.8f) s -= 1.5f;
                if (s > bs) { bs = s; best = d; }
            }
            return best;
        }

        /// How far (m) the nearest rival is from the line a-b; a rival at b counts only when `whole`.
        float LaneOpen(Vec3 a, Vec3 b, int side, bool whole)
        {
            var ab = b - a; float len = ab.LengthSq, best = 9f;
            foreach (var q in Men)
            {
                if (q.Side == side || q.Keeper) continue;
                float t = len < 1e-4f ? 0f : Vec3.Dot(q.Pos - a, ab) / len;
                if (t < 0.04f || t > (whole ? 1f : 0.96f)) continue;
                best = Math.Min(best, Vec3.Distance(q.Pos, a + ab * t) / (0.7f + 0.6f * t));
            }
            return best;
        }

        /// How far (m) short of the ball the best-placed rival arrives on the way a-b, when it leaves a after `delay` seconds
        /// at pass pace. Below zero: he cuts it out.
        float PassMargin(Vec3 a, Vec3 b, int side, float delay)
        {
            var ab = b - a; float len = ab.Length, best = 9f; if (len < 0.1f) return best;
            foreach (var q in Men)
            {
                if (q.Side == side) continue;
                float t = Clamp(Vec3.Dot(q.Pos - a, ab) / (len * len), 0.05f, 1f), time = delay + t * len / PassPace;
                best = Math.Min(best, Vec3.Distance(q.Pos, a + ab * t) - 0.55f - 6.2f * Math.Max(0f, time - 0.22f));
            }
            return best;
        }
        const float PassPace = 14.8f;

        /// How good a shot from there would be, 0 to 1: near, in front of the goal, and nobody in the way.
        float Chance(Vec3 at, int side)
        {
            var goal = GoalOf(1 - side); var d = (goal - at).Flat; float l = d.Length; if (l > 13f) return 0f;
            float square = Math.Abs(d.X) / Math.Max(0.5f, l); return Clamp(1.25f - l / 11f, 0f, 1f) * Clamp(square * 1.6f - 0.4f, 0f, 1f) * Clamp(LaneOpen(at, goal, side, false) * 1.1f, 0.15f, 1f);
        }

        /// Where in the goal to put it: the corner further from the keeper, unless a leg is in the way of that one and not of the other.
        float Corner(StreetPlayer p, out float open)
        {
            float hw = T.GoalWidth * 0.5f - 0.35f, x = Dir(p.Side) * HalfLength, best = float.MinValue, z = 0f; var k = Players[(1 - p.Side) * PerSide]; open = 0f;
            for (int i = -1; i <= 1; i += 2)
            {
                float at = i * hw, lane = Math.Min(1.2f, LaneOpen(Ball.Pos.Flat, new Vec3(x, 0f, at), p.Side, false)), s = lane + 0.35f * Math.Abs(at - k.Pos.Z);
                if (s > best) { best = s; z = at; open = lane; }
            }
            return z;
        }

        // ------------------------------------------------------------------ team-mate has it
        void Support(StreetPlayer p)
        {
            if (Tick - p.SpotTick > 24 + p.Id % PerSide * 3)
            {
                p.SpotTick = Tick; int dir = Dir(p.Side); var ball = Ball.Pos.Flat;
                // A loose diamond round the ball: one behind it, one on each side, one high.
                int role = p.Id % PerSide; var home = role switch
                {
                    1 => new Vec3(Math.Max(ball.X * dir - 6.5f, -HalfLength * 0.75f), 0f, ball.Z * 0.35f),
                    2 => new Vec3(ball.X * dir + 3.5f, 0f, -HalfWidth * 0.62f),
                    3 => new Vec3(ball.X * dir + 3.5f, 0f, HalfWidth * 0.62f),
                    _ => new Vec3(ball.X * dir + 8.5f, 0f, -ball.Z * 0.35f),
                };
                bool wise = Ai[p.Side].Wise, run = wise && Tick < p.RunUntil && role != 1; float front = HalfLength - ball.X * dir;
                if (wise)
                {
                    // Near their goal: one at the far post, one at the near one, one on the edge for the ball pulled back, one behind it all.
                    float far = ball.Z > 0f ? -1f : 1f; bool farMan = role == 2 && far < 0f || role == 3 && far > 0f;
                    if (front < 10f && role != 1) home = role == 4 ? new Vec3(HalfLength - 7f, 0f, far * 1.2f) : farMan ? new Vec3(HalfLength - 2.6f, 0f, far * 2.1f) : new Vec3(HalfLength - 4.5f, 0f, -far * 3.2f);
                    // The man who has just given it goes on past his marker for the return.
                    else if (run) home = new Vec3(Math.Max(p.Pos.X * dir, ball.X * dir) + 5.5f, 0f, p.Pos.Z * 0.8f);
                    // The high man breaks in behind when the one on the ball has time to look up.
                    else if (role == 4 && Owner >= 0 && NearestRival(Players[Owner].Pos, p.Side, out _) > 1.8f) home.X += 3f;
                }
                home = Inside(new Vec3(Math.Min(home.X, HalfLength - 3.5f) * dir, 0f, home.Z), 1.2f);
                float bs = float.MinValue; Vec3 best = home;
                for (int k = 0; k < 9; k++)
                {
                    float a = k * MathF.PI / 4f; var at = k == 8 ? home : Inside(home + new Vec3(MathF.Cos(a), 0f, MathF.Sin(a)) * 2.6f, 1f);
                    float s = Math.Min(4f, NearestRival(at, p.Side, out _)) + 1.6f * Clamp(PassMargin(ball, at, p.Side, 0f), -1f, 1.2f) - (run ? 0.1f : 0.25f) * Vec3.Distance(at, p.Pos) + _rng.Range(0f, 0.5f) + (wise ? 2.2f * Chance(at, p.Side) : 0f);
                    foreach (var m in Men) if (m.Side == p.Side && m.Id != p.Id && Vec3.Distance(m.Pos, at) < 2.5f) s -= 2f;
                    if (s > bs) { bs = s; best = at; }
                }
                p.Spot = best;
            }
            RunTo(p, p.Spot, true, 1f);
        }

        // ------------------------------------------------------------------ without it
        void Defend(StreetPlayer p)
        {
            var skill = Ai[p.Side]; var own = GoalOf(p.Side); var ball = Ball.Pos.Flat;
            if (Tick < p.SetUntil && p.Act == StreetAct.None && Owner >= 0 && Players[Owner].Side != p.Side)
            {
                p.Move = p.SetWay; p.Sprint = true; if (p.SetWay.LengthSq > 0.1f && Open(Players[Owner]) && Vec3.Distance(p.Pos, ball) < 1.5f) StartTackle(p); return;
            }
            int first = Presser(p.Side);
            // Nothing to win from a keeper with the ball in his hands: leave him room and wait for the throw.
            if (p.Id == first && _held) { RunTo(p, Inside(ball + (own - ball).Flat.Normalized * 5f, 0.8f), false, 0.8f); return; }
            if (p.Id == first)
            {
                // Close down on the goal side of the ball, hold off an arm's length, then bite.
                var toGoal = (own - ball).Flat.Normalized; float d = Vec3.Distance(p.Pos, ball);
                bool rivalHas = Owner >= 0 && Players[Owner].Side != p.Side;
                RunTo(p, ball + toGoal * (rivalHas ? T.StandOff : 0.1f), true, 0.6f);
                p.Move *= skill.Press;
                if (!rivalHas || Players[Owner].Keeper || p.Act != StreetAct.None || d > 1.95f) return;
                var c = Players[Owner];
                // What stops each dodge: a slide the roll, a foot the drag back, patience the other two.
                bool dodging = Safe(c), slide = dodging && c.Trick == StreetTrick.Side; float known = 4f + 10f * _habit[c.Side, (int)c.Trick], eager = dodging ? c.Trick >= StreetTrick.Side ? known : 0.3f : Open(c) ? known : _pendTick >= 0 ? 0.3f : c.Vel.Length < 1.5f ? 2.5f : 1f;
                if (_rng.NextFloat() < skill.Tackle * (1f + p.Gift.Tackle) * eager) StartTackle(p, slide);
                return;
            }
            // The others take a man each, goal side and inside him, nearest to goal first; one spare man covers the middle.
            int man = Mark(p, first);
            // The nearest of them to goal steps into the line of a shot that is about to come.
            if (skill.Wise && man >= 0 && Owner >= 0 && Vec3.Distance(ball, own) < 9f && Vec3.Distance(p.Pos, own) < Vec3.Distance(ball, own) && Last(p, first) && Vec3.Distance(Players[man].Pos, own) > 5f)
            { RunTo(p, Inside(own + (ball - own) * 0.45f, 0.8f), true, 0.5f); return; }
            Vec3 at = man < 0 ? own * 0.62f + ball * 0.38f : Players[man].Pos + (own - Players[man].Pos).Flat.Normalized * 1.5f + (ball - Players[man].Pos).Flat.Normalized * 0.6f;
            RunTo(p, Inside(at, 0.8f), true, 0.8f);
        }

        bool Last(StreetPlayer p, int presser)
        {
            var own = GoalOf(p.Side); float d = Vec3.Distance(p.Pos, own);
            for (int i = p.Side * PerSide + 1; i < (p.Side + 1) * PerSide; i++) if (i != p.Id && i != presser && !Players[i].Off && Vec3.Distance(Players[i].Pos, own) < d) return false;
            return true;
        }

        int Presser(int side)
        {
            int best = -1; float bd = float.MaxValue; var ball = Ball.Pos.Flat; var own = GoalOf(side);
            for (int i = side * PerSide + 1; i < (side + 1) * PerSide; i++)
            {
                if (Players[i].Off || HandOf(Players[i]) >= 0) continue;       // he may press or not: a team-mate always does
                var q = Players[i];
                float d = Vec3.Distance(q.Pos, ball) + (q.Act == StreetAct.Stumble ? 4f : 0f) + ((q.Pos.X - ball.X) * Dir(side) > 0.3f ? Ai[side].Wise ? 2.5f : 1.5f : 0f);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        int Mark(StreetPlayer p, int presser)
        {
            // Greedy and stable: rivals in order of danger, each taken by the nearest free defender.
            Span<bool> used = stackalloc bool[Count]; Span<bool> taken = stackalloc bool[Count];
            if (presser >= 0) used[presser] = true;
            for (int h = 0; h < 2; h++) if (Controlled[h] >= 0 && SideOf(h) == p.Side) used[Controlled[h]] = true;
            var own = GoalOf(p.Side);
            for (int n = 0; n < PerSide - 1; n++)
            {
                int man = -1; float md = float.MaxValue;
                foreach (var q in Men)
                    if (q.Side != p.Side && !q.Keeper && q.Id != Owner && !taken[q.Id]) { float d = Vec3.Distance(q.Pos, own); if (d < md) { md = d; man = q.Id; } }
                if (man < 0) return -1;
                taken[man] = true;
                int who = -1; float bd = float.MaxValue;
                for (int i = p.Side * PerSide + 1; i < (p.Side + 1) * PerSide; i++)
                    if (!used[i] && !Players[i].Off) { float d = Vec3.Distance(Players[i].Pos, Players[man].Pos); if (d < bd) { bd = d; who = i; } }
                if (who < 0) return -1;
                used[who] = true;
                if (who == p.Id) return man;
            }
            return -1;
        }

        // ------------------------------------------------------------------ keeper
        void KeeperThink(StreetPlayer k)
        {
            var own = GoalOf(k.Side); int dir = Dir(k.Side); var ball = Ball.Pos.Flat;
            if (Owner == k.Id)
            {
                if (Tick < _holdUntil || _pendTick >= 0) return;
                // Roll it out to the freest man.
                int to = -1; float bs = float.MinValue;
                foreach (var m in Men)
                {
                    if (m.Side != k.Side || m.Keeper) continue;
                    float s = Math.Min(5f, NearestRival(m.Pos, k.Side, out _)) + 3f * Clamp(PassMargin(ball, m.Pos, k.Side, 0f), -1.5f, 1f) - 0.08f * Vec3.Distance(m.Pos, k.Pos);
                    if (s > bs) { bs = s; to = m.Id; }
                }
                k.Act = StreetAct.None; Pass(k, to, false, Vec3.Zero); k.Kind = Vec3.Distance(Players[to].Pos, k.Pos) > 11f && Math.Abs(Players[to].Pos.X - k.Pos.X) > 4f ? 1 : 0;
                return;
            }
            if (k.Act != StreetAct.None) return;
            bool coming = _readTick >= 0 && Owner < 0 && Ball.Vel.X * dir < 0f;
            if (coming && _onTarget)
            {
                // Caught on the move the ball will pass him elsewhere than he first saw.
                if (Math.Abs(k.Vel.X) > 0.6f && FlyTo(Ball.Pos, Ball.Vel, k.Pos.X, out float cy, out float cz, out float when)) { _crossY = cy; _crossZ = cz; _crossTick = Tick + (int)(when * Hz + 0.5f); }
                if (Tick - _readTick < T.KeeperReact + Ai[k.Side].Late) return;
                float dz = _crossZ + k.Guess - k.Pos.Z; int left = _crossTick - Tick;
                if (Ball.Vel.Length > 9f && left < 45 && left > -4)
                {
                    bool dive = Math.Abs(dz) > 0.55f; Begin(k, dive ? StreetAct.Dive : StreetAct.Save, Math.Max(1, left) + (dive ? 56 : 16), new Vec3(0f, 0f, dz < 0f ? -1f : 1f));
                    k.ActHit = Math.Max(Tick + 1, _crossTick); k.ActAt = new Vec3(k.Pos.X, _crossY, _crossZ + k.Guess); return;
                }
                RunTo(k, new Vec3(k.Pos.X, 0f, _crossZ), false, 0.3f);
                return;
            }
            // A man about to strike: he stops and sets himself.
            if (_pendTick >= 0 && _pendShot && Owner >= 0 && Players[Owner].Side != k.Side) return;
            if (!_human[k.Side] && Alone(k)) _rushUntil[k.Side] = Tick + 14;
            if (Rushing(k.Side)) { ComeOut(k); return; }
            // A loose ball in front of him is his, further out too when he is there first.
            if (Owner < 0 && Ball.Vel.Length < 9f)
            {
                var at0 = Meet(k); float out0 = Vec3.Distance(at0, own); if (out0 < 4.5f || out0 < 8.5f && PassTo < 0 && NearestRival(at0, k.Side, out _) > Vec3.Distance(at0, k.Pos) + 1.2f) { RunTo(k, at0, true, 0.2f); return; }
            }
            // Otherwise on the line from the ball to the goal, further out the nearer the ball.
            var line = (ball - own).Flat; float l = line.Length, outBy = Clamp(2.6f - l * 0.06f, 0.9f, 1.9f); if (Ai[k.Side].Wise && l > 5f && Alone(k)) outBy = 2.9f;
            var at = own + line.Normalized * Math.Min(outBy, l * 0.5f);
            at.Z = Clamp(at.Z, -T.GoalWidth * 0.5f, T.GoalWidth * 0.5f);
            RunTo(k, at, false, 0.6f);
        }

        /// A rival comes at goal with the ball and nobody but the keeper is left to stop him.
        bool Alone(StreetPlayer k)
        {
            if (Owner < 0 || _held || Players[Owner].Side == k.Side || Players[Owner].Keeper || !Ai[k.Side].Wise) return false;
            var c = Players[Owner]; var own = GoalOf(k.Side); var d = (own - c.Pos).Flat; float l = d.Length; if (l > (_human[k.Side] ? 9f : Ai[k.Side].Out) || l < 2.5f || Vec3.Dot(c.Vel, d) < l * 1.5f) return false;
            foreach (var q in Men)
            {
                if (q.Side != k.Side || q.Keeper || q.Act == StreetAct.Stumble) continue; var to = (q.Pos - c.Pos).Flat; float t = Vec3.Dot(to, d) / (l * l);
                if (t > -0.02f && t < 1f && Vec3.Distance(q.Pos, c.Pos + d * t) < 1.8f || to.Length < 1.3f) return false;
            }
            return true;
        }

        /// Off his line and at the ball: fast while it is far, on short steps near a man who may shoot, and down at his feet once in reach.
        void ComeOut(StreetPlayer k)
        {
            var own = GoalOf(k.Side); var ball = Ball.Pos.Flat; bool theirs = Owner >= 0 && Players[Owner].Side != k.Side; var c = theirs ? Players[Owner] : null;
            var at = theirs ? ball + c.Vel * 0.12f : Meet(k); float far = Vec3.Distance(at, own), d = Vec3.Distance(ball, k.Pos);
            // He sweeps up in front of his goal; he does not run the length of the court.
            if (far > 12f) at = own + (at - own).Flat.Normalized * 5.5f;
            RunTo(k, at, !theirs || d > 3.6f, 0.3f);
            if (d > T.SmotherFrom || Ball.Pos.Y > 0.7f || theirs && c.Keeper || !theirs && (Ball.Vel.Length > 10f || NearestRival(ball, k.Side, out _) > 1.6f)) return;
            const int down = 9; var to = theirs ? c.Vel : Ball.Vel; var aim = ball + to.Flat * (down * Dt * 0.8f); var f = (aim - k.Pos).Flat; f = f.LengthSq > 0.01f ? f.Normalized : k.Forward;
            var side = new Vec3(-f.Z, 0f, f.X); if (Vec3.Dot(side, to) < 0f) side = -side;
            Begin(k, StreetAct.Dive, down + 40, side); k.Kind = 1; k.ActHit = Tick + down; k.ActAt = aim + new Vec3(0f, 0.2f, 0f); k.TackleFooled = false; k.Heading = MathF.Atan2(f.Z, f.X);
        }
    }
}
