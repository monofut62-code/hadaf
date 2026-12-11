using System;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Players;

namespace Hadaf.Sim.Match
{
    /// M2 P7 placeholder team behaviour: just enough to make a match playable. It is NOT the M3 AI.
    /// It drives every player no human controls by writing a PlayerCommand, so AI players use exactly
    /// the same actions, cones and physics as humans. Deterministic: all randomness comes from the match's AI RNG.
    ///
    /// Rules:
    /// - Shape: each player holds a formation slot, shifted with the ball and pushed up when the team has the ball.
    /// - One chaser per team (the outfield player nearest the predicted ball) when the team does not have it.
    /// - Ball carrier: shoots inside ShootRange, passes when pressed (or now and then), otherwise dribbles at goal.
    /// - Intended pass receiver runs to the pass target.
    /// - Restarts: the nearest player of the awarded team goes to the ball and plays it; opponents keep 9.15 m.
    /// - Goalkeeper: stands on the ball–goal line at a depth that grows with the ball's distance; holds a caught
    ///   ball for HoldSeconds, then distributes; claims loose balls in its area.
    public sealed class PlaceholderAI
    {
        public const float ShootRange = 24f;               // m from the goal
        public const float PressureRadius = 3.5f;
        public const int DecisionTicks = 12;               // carrier re-decides five times a second
        public const int RestartWaitTicks = 30;            // the taker settles for 0.5 s before playing a restart
        public const float HoldSeconds = 1.0f;

        readonly int[] _nextDecision = new int[22];
        readonly int[] _atSpotSince = new int[22];
        readonly Vec3[] _lastMove = new Vec3[22];
        readonly bool[] _lastSprint = new bool[22];

        public void Hash(ref StateHasher h)
        {
            for (int i = 0; i < 22; i++) { h.Add(_nextDecision[i]); h.Add(_atSpotSince[i]); h.Add(_lastMove[i]); h.Add(_lastSprint[i] ? 1 : 0); }
        }

        public void Decide(MatchSimulation s, PlayerCommand[] cmd, bool[] human)
        {
            int chaserHome = Chaser(s, TeamSide.Home, human), chaserAway = Chaser(s, TeamSide.Away, human);
            for (int i = 0; i < 22; i++)
            {
                if (human[i]) continue;
                var c = Plan(s, i, i < 11 ? chaserHome : chaserAway);
                cmd[i] = c;
            }
        }

        static TeamSide? TeamInPossession(MatchSimulation s)
        {
            if (s.KeeperHolding >= 0) return s.Players[s.KeeperHolding].Side;
            if (s.Possessor >= 0) return s.Players[s.Possessor].Side;
            return null;
        }

        static Vec3 PredictedBall(MatchSimulation s) => s.Ball.Pos.Flat + s.Ball.Vel.Flat * 0.4f;

        /// The outfield player of the team nearest the predicted ball (or -1 when the team has the ball or a human chases).
        static int Chaser(MatchSimulation s, TeamSide side, bool[] human)
        {
            if (TeamInPossession(s) == side || s.RestartPending) return -1;
            Vec3 b = PredictedBall(s);
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < 22; i++)
            {
                if (s.Players[i].Side != side || s.Teams.Players[i].Role == Role.GK) continue;
                float d = (s.Players[i].Pos.Flat - b).Length;
                if (d < bd) { bd = d; best = i; }
            }
            return best >= 0 && human[best] ? -1 : best;
        }

        static PlayerCommand Cmd(Vec3 move, bool sprint, ActionButtons press = ActionButtons.None, float power = 0f)
        {
            var held = press | (sprint ? ActionButtons.Sprint : ActionButtons.None);
            return PlayerCommand.FromStick(255, move.X, move.Z, held, power);
        }

        static PlayerCommand GoTo(MatchSimulation s, int i, Vec3 target, float sprintBeyond = 12f)
        {
            Vec3 d = (target - s.Players[i].Pos).Flat;
            float dist = d.Length;
            if (dist < 0.3f) return Cmd(Vec3.Zero, false);
            float amount = Math.Min(1f, dist / 3f);
            return Cmd(d.Normalized * amount, dist > sprintBeyond);
        }

        /// Formation slot in world space, shifted with the ball and the phase of play.
        public static Vec3 Slot(MatchSimulation s, int i)
        {
            var side = s.Players[i].Side;
            int sgn = s.AttackSign(side);
            var b = s.Teams.Formation[i % 11];
            float hl = s.HalfLength, hw = s.HalfWidth;
            if (s.Teams.Players[i].Role == Role.GK) return new Vec3(-sgn * (hl - 1f), 0f, 0f);
            float bx = s.Ball.Pos.X * sgn / hl;
            bool attacking = TeamInPossession(s) == side;
            float x = b.X * 0.75f + 0.35f * bx + (attacking ? 0.2f : 0f);
            x = Math.Max(-0.9f, Math.Min(0.85f, x));
            float z = b.Z * hw * 0.8f + s.Ball.Pos.Z * 0.25f;
            z = Math.Max(-hw + 2f, Math.Min(hw - 2f, z));
            return new Vec3(x * hl * sgn, 0f, z);
        }

        PlayerCommand Plan(MatchSimulation s, int i, int chaser)
        {
            ref var p = ref s.Players[i];
            var side = p.Side;
            int sgn = s.AttackSign(side);
            var rng = s.AiRng;
            bool keeper = s.Teams.Players[i].Role == Role.GK;

            if (s.RestartPending) return Restart(s, i);
            _atSpotSince[i] = -1;

            if (keeper) return Keeper(s, i);

            // Ball carrier.
            if (s.Possessor == i)
            {
                if (s.Tick < _nextDecision[i]) return Cmd(_lastMove[i], _lastSprint[i]);
                _nextDecision[i] = s.Tick + DecisionTicks;
                Vec3 goal = new Vec3(sgn * s.HalfLength, 0f, 0f);
                Vec3 toGoal = (goal - p.Pos).Flat;
                float pressure = NearestOpponentDistance(s, i);
                if (toGoal.Length < ShootRange && Math.Abs(p.Pos.Z) < 18f && s.CanStrike(i))
                    return Cmd(new Vec3(0f, 0f, rng.Range(-1f, 1f)), false, ActionButtons.Shoot, rng.Range(0.3f, 1f));
                if (((pressure < PressureRadius && rng.NextFloat() < 0.6f) || rng.NextFloat() < 0.06f) && s.CanStrike(i))
                {
                    int r = PickTeammate(s, i, rng);
                    if (r >= 0)
                    {
                        Vec3 d = (s.Players[r].Pos - p.Pos).Flat;
                        var kind = d.Length > 30f ? ActionButtons.LobPass : rng.NextFloat() < 0.15f ? ActionButtons.ThroughPass : ActionButtons.Pass;
                        return Cmd(d.Normalized * 0.35f, false, kind, rng.Range(0.2f, 0.8f));
                    }
                }
                Vec3 move = toGoal.Normalized;
                int o = NearestOpponent(s, i);
                if (o >= 0)
                {
                    Vec3 away = (p.Pos - s.Players[o].Pos).Flat;
                    float ad = away.Length;
                    if (ad < 5f && ad > 1e-3f) move = (move + away.Normalized * (0.6f * (5f - ad) / 5f)).Normalized;
                }
                _lastMove[i] = move; _lastSprint[i] = pressure > 6f;
                return Cmd(move, _lastSprint[i]);
            }

            // Intended receiver of a pass in flight.
            if (s.PassReceiver == i && s.Possessor < 0 && s.Tick - s.PassTick < 180)
                return GoTo(s, i, s.PassTarget, 3f);

            // Chaser.
            if (i == chaser)
            {
                Vec3 b = PredictedBall(s);
                int poss = s.Possessor;
                if (poss >= 0 && s.Players[poss].Side != side && s.Tick >= _nextDecision[i])
                {
                    float ballDist = (s.Ball.Pos - p.Pos).Flat.Length;
                    if (ballDist < MatchSimulation.StandingReach(s.Attr(i)) && s.ApproachAngle(i, poss) <= MatchSimulation.FromBehindDeg)
                    {
                        _nextDecision[i] = s.Tick + DecisionTicks;
                        if (rng.NextFloat() < 0.5f) return Cmd((b - p.Pos).Flat.Normalized, true, ActionButtons.Tackle);
                    }
                    else if (ballDist < 2.2f && ballDist > 1.4f && s.ApproachAngle(i, poss) < 80f && rng.NextFloat() < 0.03f)
                    {
                        _nextDecision[i] = s.Tick + DecisionTicks;
                        return Cmd((b - p.Pos).Flat.Normalized, true, ActionButtons.SlideTackle);
                    }
                }
                return Cmd((b - p.Pos).Flat.Normalized, true);
            }

            // Loose ball: a teammate first to reach it (other than the chaser) still lets the chaser go.
            return GoTo(s, i, Slot(s, i));
        }

        PlayerCommand Keeper(MatchSimulation s, int i)
        {
            ref var p = ref s.Players[i];
            var side = p.Side;
            int sgn = s.AttackSign(side);
            var rng = s.AiRng;
            if (s.KeeperHolding == i || s.Possessor == i)
            {
                if ((s.KeeperHolding == i && s.HoldTicks < HoldSeconds * s.Config.Clock.GameplayHz) || !s.CanStrike(i))
                    return Cmd(new Vec3(sgn * 0.05f, 0f, 0f), false);
                int r = PickTeammate(s, i, rng);
                Vec3 d = r >= 0 ? (s.Players[r].Pos - p.Pos).Flat : new Vec3(sgn, 0f, 0f);
                var kind = d.Length > 30f || r < 0 ? ActionButtons.LobPass : ActionButtons.Pass;
                return Cmd(d.Normalized * 0.35f, false, kind, 0.5f);
            }
            Vec3 goal = new Vec3(-sgn * s.HalfLength, 0f, 0f);
            Vec3 b = s.Ball.Pos.Flat;
            // Claim a loose ball in the area when the keeper is nearer to it than any opponent.
            if (s.Possessor < 0 && s.InOwnPenaltyArea(b, side) && s.Ball.Vel.Length < 12f)
            {
                float mine = (b - p.Pos.Flat).Length;
                bool first = true;
                for (int j = 0; j < 22; j++)
                    if (s.Players[j].Side != side && (b - s.Players[j].Pos.Flat).Length < mine) { first = false; break; }
                if (first) return GoTo(s, i, b, 2f);
            }
            Vec3 toBall = b - goal;
            float dist = toBall.Length;
            float depth = Math.Max(0.5f, Math.Min(4f, dist * 0.1f));
            Vec3 spot = goal + (dist > 1e-3f ? toBall * (1f / dist) : new Vec3(sgn, 0f, 0f)) * depth;
            float lim = s.Config.Rules.GoalWidth * 0.5f;
            spot = new Vec3(spot.X, 0f, Math.Max(-lim, Math.Min(lim, spot.Z)));
            return GoTo(s, i, spot, 4f);
        }

        PlayerCommand Restart(MatchSimulation s, int i)
        {
            var r = s.LastRestart;
            ref var p = ref s.Players[i];
            int sgn = s.AttackSign(p.Side);
            var rng = s.AiRng;
            if (p.Side == r.Team && i == Taker(s))
            {
                // Stand just behind the ball, facing the play.
                Vec3 facing = r.Type == Events.Restart.ThrowIn ? new Vec3(sgn * 0.5f, 0f, -Math.Sign(r.Spot.Z)).Normalized : new Vec3(sgn, 0f, 0f);
                if (r.Type == Events.Restart.CornerKick) facing = (new Vec3(sgn * (s.HalfLength - 11f), 0f, 0f) - r.Spot.Flat).Normalized;
                Vec3 stand = r.Spot.Flat - facing * 0.45f;
                if ((stand - p.Pos.Flat).Length > 0.25f) { _atSpotSince[i] = -1; return GoTo(s, i, stand, 3f); }
                if (_atSpotSince[i] < 0) _atSpotSince[i] = s.Tick;
                if (s.Tick - _atSpotSince[i] < RestartWaitTicks || !s.CanStrike(i)) return Cmd(facing * 0.05f, false);
                _atSpotSince[i] = -1;
                switch (r.Type)
                {
                    case Events.Restart.Penalty:
                        return Cmd(new Vec3(0f, 0f, rng.NextFloat() < 0.5f ? -1f : 1f), false, ActionButtons.Shoot, rng.Range(0.2f, 0.7f));
                    case Events.Restart.CornerKick:
                        return Cmd(facing * 0.35f, false, ActionButtons.LobPass, 0.5f);
                    case Events.Restart.GoalKick:
                    {
                        int t = PickTeammate(s, i, rng);
                        Vec3 d = t >= 0 ? (s.Players[t].Pos - p.Pos).Flat : new Vec3(sgn, 0f, 0f);
                        return Cmd(d.Normalized * 0.35f, false, d.Length > 30f ? ActionButtons.LobPass : ActionButtons.Pass, 0.5f);
                    }
                    default:
                    {
                        int t = PickTeammate(s, i, rng);
                        Vec3 d = t >= 0 ? (s.Players[t].Pos - p.Pos).Flat : facing;
                        return Cmd(d.Normalized * 0.35f, false, d.Length > 30f ? ActionButtons.LobPass : ActionButtons.Pass, 0.5f);
                    }
                }
            }
            if (s.Teams.Players[i].Role == Role.GK && r.Type != Events.Restart.GoalKick) return Keeper(s, i);
            // Everybody else: formation slot; opponents of the restart keep the Law distance.
            Vec3 slot = Slot(s, i);
            if (p.Side != r.Team)
            {
                float keep = (r.Type == Events.Restart.ThrowIn ? 2f : s.Config.Rules.RestartDistance) + 0.5f;
                Vec3 off = (slot - r.Spot).Flat;
                if (off.Length < keep) slot = r.Spot.Flat + (off.Length > 1e-3f ? off.Normalized : new Vec3(-sgn, 0f, 0f)) * keep;
                if (r.Type == Events.Restart.Penalty || r.Type == Events.Restart.KickOff)
                {
                    // Law 14 / Law 8: outside the area and the arc / in own half.
                    if (r.Type == Events.Restart.KickOff) slot = new Vec3(sgn > 0 ? Math.Min(slot.X, -0.5f) : Math.Max(slot.X, 0.5f), 0f, slot.Z);
                    else if (s.InOwnPenaltyArea(slot, p.Side) || (slot - r.Spot).Flat.Length < keep) slot = new Vec3(-sgn * (s.HalfLength - 18f), 0f, slot.Z);
                }
            }
            else if (r.Type == Events.Restart.Penalty && s.InOwnPenaltyArea(slot, p.Side == TeamSide.Home ? TeamSide.Away : TeamSide.Home))
                slot = new Vec3(sgn * (s.HalfLength - 18f), 0f, slot.Z);
            if (r.Type == Events.Restart.KickOff) slot = new Vec3(sgn > 0 ? Math.Min(slot.X, -0.5f) : Math.Max(slot.X, 0.5f), 0f, slot.Z);
            return GoTo(s, i, slot);
        }

        /// Restart taker: the goalkeeper for goal kicks, else the outfield player of the awarded team nearest the spot.
        static int Taker(MatchSimulation s)
        {
            var r = s.LastRestart;
            if (r.Type == Events.Restart.GoalKick) return s.Keeper(r.Team);
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < 22; i++)
            {
                if (s.Players[i].Side != r.Team || s.Teams.Players[i].Role == Role.GK || s.IsHuman(i)) continue;
                float d = (s.Players[i].Pos - r.Spot).Flat.Length;
                if (d < bd) { bd = d; best = i; }
            }
            // A human of that team nearer than any AI player takes it themselves.
            for (int i = 0; i < 22; i++)
                if (s.IsHuman(i) && s.Players[i].Side == r.Team && (s.Players[i].Pos - r.Spot).Flat.Length < bd) return -1;
            return best;
        }

        /// A teammate to pass to: forward and open preferred, with some randomness.
        static int PickTeammate(MatchSimulation s, int i, DetRng rng)
        {
            ref var p = ref s.Players[i];
            int sgn = s.AttackSign(p.Side);
            int best = -1; float bestScore = float.MaxValue;
            for (int j = 0; j < 22; j++)
            {
                if (j == i || s.Players[j].Side != p.Side || s.Teams.Players[j].Role == Role.GK) continue;
                Vec3 d = (s.Players[j].Pos - p.Pos).Flat;
                float dist = d.Length;
                if (dist < 6f || dist > 45f) continue;
                float open = 99f;
                for (int k = 0; k < 22; k++)
                    if (s.Players[k].Side != p.Side) open = Math.Min(open, (s.Players[k].Pos - s.Players[j].Pos).Flat.Length);
                float score = -d.X * sgn * 0.3f - Math.Min(open, 8f) * 1.5f + Math.Abs(dist - 18f) * 0.2f + rng.Range(0f, 6f);
                if (score < bestScore) { bestScore = score; best = j; }
            }
            return best;
        }

        static int NearestOpponent(MatchSimulation s, int i)
        {
            int best = -1; float bd = float.MaxValue;
            for (int j = 0; j < 22; j++)
            {
                if (s.Players[j].Side == s.Players[i].Side) continue;
                float d = (s.Players[j].Pos - s.Players[i].Pos).Flat.Length;
                if (d < bd) { bd = d; best = j; }
            }
            return best;
        }

        static float NearestOpponentDistance(MatchSimulation s, int i)
        {
            int o = NearestOpponent(s, i);
            return o < 0 ? 99f : (s.Players[o].Pos - s.Players[i].Pos).Flat.Length;
        }
    }
}
