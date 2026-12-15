using System;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;

namespace Hadaf.Sim.AI
{
    public enum TeamPhase : byte { BuildUp, Attack, DefensiveTransition, Defence, AttackingTransition }
    public enum Duty : byte { Shape, Carrier, Receiver, Chaser, Presser, Cover, Marker, Runner, Keeper, Restart }
    public enum ActionKind : byte { None, Shot, Pass, ThroughPass, LobPass, Dribble, Clear }

    /// One scored option of the ball carrier (AI Architecture §3).
    public struct ActionOption
    {
        public ActionKind Kind; public int Receiver; public Vec3 Target; public float P, Value, Score;
    }

    /// The M3 football AI (AI Architecture §1–5). Four layers, each writing the same `PlayerCommand` a human
    /// produces, so AI and human players share one code path and replays stay exact:
    ///
    /// - Team (every 10 ticks): phase of play, defensive-line height and team depth from the instructions.
    /// - Role (every 5 ticks, staggered): target position per player. A formation slot shifted with the ball and the
    ///   phase; in possession refined toward open, valuable, onside space; out of possession marking goal-side,
    ///   holding the line (offside trap) or tracking runners, and blocking lanes.
    /// - Action (ball carrier): utility = P_success × V − (1 − P_success) × C + biases + noise, over shots, passes
    ///   to each teammate (ground, through, lob), dribbles in five directions and a clearance.
    /// - Steering: arrive with a slow sway (players are never frozen), separation from teammates.
    ///
    /// Deterministic: all randomness comes from the match's AI stream.
    public sealed class FootballBrain : IMatchBrain
    {
        public readonly TeamSetup[] Teams = { new TeamSetup(), new TeamSetup() };
        public IGoalkeeperPositioner KeeperPositioner = new AngleBisectorKeeper();

        public const int TeamTicks = 10, RoleTicks = 5, DecisionTicks = 20, RestartWaitTicks = 30, BufferTicks = 32;
        public const float TransitionSeconds = 3f;
        public const float ShootMinXG = 0.09f;             // the AI does not shoot below this chance
        public const float PossessionValue = 0.004f;       // value of simply keeping the ball, added to every safe option
        public const float CarryBias = 0.006f;             // extra value of keeping the ball at the feet (× (1 − tempo))
        public const float EngageRadius = 4f;              // m: a defender this close to the carrier engages it
        public const float RiskWeight = 2f;                // loss cost × (1 + RiskWeight × depth into the own half)
        public const float ClearWin = 0.35f;               // share of long clearances the team wins back

        // Perceived ball history (perception delay).
        readonly Vec3[] _ballPos = new Vec3[BufferTicks], _ballVel = new Vec3[BufferTicks];
        readonly TeamPhase[] _phase = new TeamPhase[2];
        readonly float[] _line = new float[2], _depth = new float[2];
        int _possTeam = -1, _possSince, _lastPossessor = -1;
        readonly Vec3[] _target = new Vec3[22];
        readonly int[] _nextDecision = new int[22], _atSpotSince = new int[22], _runUntil = new int[22], _runCooldown = new int[22], _mark = new int[22];
        readonly Vec3[] _lastMove = new Vec3[22];
        readonly bool[] _lastSprint = new bool[22];
        readonly Duty[] _duty = new Duty[22];
        readonly int[] _holdFor = new int[2];
        int _lastHolding = -1;
        readonly bool[] _taken = new bool[22];

        /// Debug: the last carrier decision of each team (for overlays and tests).
        public readonly ActionOption[] LastChoice = new ActionOption[2];
        public TeamPhase Phase(TeamSide side) => _phase[(int)side];
        public float DefensiveLine(TeamSide side) => _line[(int)side];
        public Duty DutyOf(int i) => _duty[i];
        public int MarkOf(int i) => _mark[i];

        public FootballBrain() { for (int i = 0; i < 22; i++) { _atSpotSince[i] = -1; _mark[i] = -1; } }

        public float ErrorScale(TeamSide side) => Teams[(int)side].Difficulty.ErrorScale;

        public void Hash(ref StateHasher h)
        {
            for (int k = 0; k < BufferTicks; k++) { h.Add(_ballPos[k]); h.Add(_ballVel[k]); }
            for (int t = 0; t < 2; t++) { h.Add((int)_phase[t]); h.Add(_line[t]); h.Add(_depth[t]); h.Add(_holdFor[t]); h.Add(Teams[t].Difficulty.Level); }
            h.Add(_possTeam); h.Add(_possSince); h.Add(_lastPossessor);
            for (int i = 0; i < 22; i++)
            {
                h.Add(_target[i]); h.Add(_nextDecision[i]); h.Add(_atSpotSince[i]); h.Add(_runUntil[i]); h.Add(_runCooldown[i]); h.Add(_mark[i]);
                h.Add(_lastMove[i]); h.Add(_lastSprint[i] ? 1 : 0); h.Add((int)_duty[i]);
            }
        }

        // ---- Helpers ----

        static int S(TeamSide s) => (int)s;
        static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        int Hz(MatchSimulation s) => s.Config.Clock.GameplayHz;

        /// Ball as team <paramref name="side"/> perceives it: as it was PerceptionMs ago.
        Vec3 PBall(MatchSimulation s, int side, out Vec3 vel)
        {
            int age = Math.Min(Math.Min(Teams[side].Difficulty.PerceptionTicks(Hz(s)), BufferTicks - 1), Math.Max(0, s.Tick - 1));
            int k = ((s.Tick - age) % BufferTicks + BufferTicks) % BufferTicks;
            vel = _ballVel[k];
            return _ballPos[k];
        }
        Vec3 PBall(MatchSimulation s, int side) => PBall(s, side, out _);

        static float Gauss(DetRng r) => (r.NextFloat() + r.NextFloat() + r.NextFloat() - 1.5f) * 2f;   // mean 0, σ 1 (Irwin–Hall)

        static PlayerCommand Cmd(Vec3 move, bool sprint, ActionButtons press = ActionButtons.None, float power = 0f)
        {
            var held = press | (sprint ? ActionButtons.Sprint : ActionButtons.None);
            return PlayerCommand.FromStick(255, move.X, move.Z, held, power);
        }

        internal static PlayerCommand GoTo(MatchSimulation s, int i, Vec3 target, float sprintBeyond = 10f)
        {
            Vec3 d = (target - s.Players[i].Pos).Flat;
            float dist = d.Length;
            if (dist < 0.15f) return Cmd(Vec3.Zero, false);
            float amount = Math.Min(1f, dist / 3f);
            return Cmd(d.Normalized * amount, dist > sprintBeyond);
        }

        /// A slow circle of radius <paramref name="r"/>, different for every player: players keep adjusting their
        /// position as real players do, instead of freezing on a spot.
        static Vec3 Sway(MatchSimulation s, int i, float r)
        {
            double a = s.Tick * (2.0 * Math.PI / (240 + 13 * i)) + i * 1.7;   // period 4–8.5 s
            return new Vec3((float)Math.Cos(a) * r, 0f, (float)Math.Sin(a) * r);
        }

        Role SlotRole(int i) => Teams[i < 11 ? 0 : 1].Formation.Roles[i % 11];

        int TeamInPossession(MatchSimulation s)
        {
            if (s.KeeperHolding >= 0) return S(s.Players[s.KeeperHolding].Side);
            if (s.Possessor >= 0) return S(s.Players[s.Possessor].Side);
            return -1;
        }

        float PressAmount(int side) => Teams[side].Instructions.Pressing * Teams[side].Difficulty.Pressing;

        // ---- Decide ----

        public void Decide(MatchSimulation s, PlayerCommand[] cmd, bool[] human)
        {
            int slot = s.Tick % BufferTicks;
            _ballPos[slot] = s.Ball.Pos; _ballVel[slot] = s.Ball.Vel;
            TrackPossession(s);
            for (int side = 0; side < 2; side++)
                if ((s.Tick + side * 5) % TeamTicks == 0 || s.Tick <= 2) UpdateTeam(s, side);
            AssignDuties(s, human);
            for (int i = 0; i < 22; i++)
            {
                if (human[i] || s.SentOff(i)) continue;
                cmd[i] = Plan(s, i);
            }
        }

        void TrackPossession(MatchSimulation s)
        {
            int team = TeamInPossession(s);
            if (team >= 0 && team != _possTeam) { _possTeam = team; _possSince = s.Tick; }
            int holder = s.KeeperHolding >= 0 ? s.KeeperHolding : s.Possessor;
            if (holder >= 0 && holder != _lastPossessor)
            {
                // Reaction: a new ball carrier decides after half the perception delay; unpressed, it first takes the
                // ball on for 0.3–0.8 s (first touch and a look up), as players do.
                var hs = s.Players[holder].Side;
                int react = Teams[S(hs)].Difficulty.PerceptionTicks(Hz(s)) / 2;
                if (NearestOpponentDistance(s, holder) > 4f && !s.IsKeeper(holder)) react += (int)(s.AiRng.Range(0.3f, 0.8f) * Hz(s));
                _nextDecision[holder] = s.Tick + react;
                int hsg = s.AttackSign(hs);
                _lastMove[holder] = (new Vec3(hsg * s.HalfLength, 0f, 0f) - s.Players[holder].Pos).Flat.Normalized * 0.7f;
                _lastSprint[holder] = false;
            }
            // A keeper picking the ball up (also after first controlling it with the feet) holds it 1-2 s.
            if (s.KeeperHolding >= 0 && s.KeeperHolding != _lastHolding)
                _holdFor[S(s.Players[s.KeeperHolding].Side)] = (int)((1.0f + s.AiRng.NextFloat()) * Hz(s));
            _lastPossessor = holder;
            _lastHolding = s.KeeperHolding;
        }

        // ---- Team layer ----

        void UpdateTeam(MatchSimulation s, int side)
        {
            var ins = Teams[side].Instructions;
            var ts = (TeamSide)side;
            int sgn = s.AttackSign(ts);
            float hl = s.HalfLength;
            float bx = PBall(s, side).X * sgn;
            bool have = _possTeam == side, recent = s.Tick - _possSince < TransitionSeconds * Hz(s);
            if (s.RestartPending) { have = s.LastRestart.Team == ts; recent = false; }
            _phase[side] = have ? (recent ? TeamPhase.AttackingTransition : bx < -hl / 3f ? TeamPhase.BuildUp : TeamPhase.Attack)
                                : (recent ? TeamPhase.DefensiveTransition : TeamPhase.Defence);
            if (have)
            {
                _depth[side] = 40f + 6f * ins.Width;
                _line[side] = Clamp(bx - 32f, -hl + 14f, -4f + 22f * ins.LineHeight);
            }
            else
            {
                _depth[side] = 30f;
                float drop = _phase[side] == TeamPhase.DefensiveTransition ? 4f : 0f;
                _line[side] = Clamp(bx - 24f - drop + (ins.LineHeight - 0.5f) * 12f, -hl + 7f, -6f + 20f * ins.LineHeight);
            }
        }

        /// The formation slot of player i in world space for the current phase.
        public Vec3 Slot(MatchSimulation s, int i)
        {
            int side = i < 11 ? 0 : 1, k = i % 11;
            var f = Teams[side].Formation;
            var ins = Teams[side].Instructions;
            int sgn = s.AttackSign((TeamSide)side);
            float hl = s.HalfLength, hw = s.HalfWidth;
            float minX = 0f, maxX = -1f;
            for (int j = 1; j < 11; j++) { if (f.Slots[j].X < minX) minX = f.Slots[j].X; if (f.Slots[j].X > maxX) maxX = f.Slots[j].X; }
            float u = maxX > minX ? (f.Slots[k].X - minX) / (maxX - minX) : 0.5f;
            bool have = _possTeam == side && (!s.RestartPending || s.LastRestart.Team == (TeamSide)side);
            if (s.RestartPending) have = s.LastRestart.Team == (TeamSide)side;
            float x = _line[side] + u * _depth[side];
            var b = PBall(s, side);
            float halfW = have ? hw * (0.62f + 0.3f * ins.Width) : hw * (0.40f + 0.15f * ins.Width);
            float shift = have ? 0.2f : 0.5f;
            float z = Clamp(f.Slots[k].Z * halfW + shift * b.Z, -hw + 1.5f, hw - 1.5f);
            x = Clamp(x, -hl + 3f, hl - 3f);
            return new Vec3(x * sgn, 0f, z);
        }

        // ---- Duties ----

        void AssignDuties(MatchSimulation s, bool[] human)
        {
            for (int i = 0; i < 22; i++) { _duty[i] = s.IsKeeper(i) ? Duty.Keeper : Duty.Shape; _mark[i] = -1; }
            if (s.RestartPending) { for (int i = 0; i < 22; i++) _duty[i] = Duty.Restart; return; }
            int holder = s.KeeperHolding >= 0 ? s.KeeperHolding : s.Possessor;
            if (holder >= 0 && !s.IsKeeper(holder)) _duty[holder] = Duty.Carrier;   // a keeper with the ball distributes (Keeper)
            if (s.PassReceiver >= 0 && s.Possessor < 0 && s.KeeperHolding < 0 && s.Tick - s.PassTick < 180) _duty[s.PassReceiver] = Duty.Receiver;
            for (int i = 0; i < 22; i++) if (_runUntil[i] > s.Tick && _duty[i] == Duty.Shape) _duty[i] = Duty.Runner;
            int team = TeamInPossession(s);
            for (int side = 0; side < 2; side++)
            {
                if (team == side) continue;
                var ts = (TeamSide)side;
                Vec3 pb = PBall(s, side, out var pv);
                pb = pb.Flat + pv.Flat * 0.4f;
                int first = Nearest(s, ts, pb, -1, -1), second = Nearest(s, ts, pb, first, -1);
                if (s.KeeperHolding >= 0)
                {
                    // Law 12.2: nobody may stop a keeper releasing the ball from the hands. Drop off and mark.
                    AssignMarkers(s, side);
                    continue;
                }
                if (first >= 0 && !human[first]) _duty[first] = team < 0 ? Duty.Chaser : Duty.Presser;
                if (team < 0) continue;                                   // loose ball: one chaser per team
                // Second presser on a trigger: back pass, heavy touch, near the touchline, or in the team's press zone.
                int c = holder;
                float press = PressAmount(side);
                int sgn = s.AttackSign(ts);
                bool trigger = false;
                if (c >= 0 && !s.IsKeeper(c))
                {
                    float oppSgn = -sgn;
                    bool backPass = s.Ball.Vel.X * oppSgn < -3f;
                    bool heavy = (s.Ball.Pos - s.Players[c].Pos).Flat.Length > 1.8f;
                    bool line = Math.Abs(s.Ball.Pos.Z) > s.HalfWidth - 8f;
                    bool zone = s.Ball.Pos.X * sgn > s.HalfLength * (0.55f - 1.2f * press);
                    bool deep = s.Ball.Pos.X * sgn < -s.HalfLength / 3f;
                    trigger = backPass || heavy || line || zone || deep;
                }
                if (trigger && second >= 0 && !human[second]) _duty[second] = Duty.Presser;
                else if (second >= 0 && !human[second]) _duty[second] = Duty.Cover;
                // Anyone the carrier comes close to engages it.
                if (c >= 0)
                    for (int j = 0; j < 22; j++)
                        if (s.Players[j].Side == ts && !human[j] && !s.IsKeeper(j) && !s.SentOff(j) && _duty[j] != Duty.Presser
                            && (s.Players[j].Pos - s.Players[c].Pos).Flat.Length < EngageRadius) _duty[j] = Duty.Presser;
                AssignMarkers(s, side);
            }
        }

        static int Nearest(MatchSimulation s, TeamSide side, Vec3 p, int exceptA, int exceptB)
        {
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < 22; i++)
            {
                if (s.Players[i].Side != side || i == exceptA || i == exceptB || s.IsKeeper(i) || s.SentOff(i)) continue;
                float d = (s.Players[i].Pos - p).Flat.Length;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// Defenders mark the opponents nearest their own goal that come into their zone, greedily, one each.
        void AssignMarkers(MatchSimulation s, int side)
        {
            var ts = (TeamSide)side;
            int sgn = s.AttackSign(ts);
            var taken = _taken; Array.Clear(taken, 0, 22);
            for (int pass = 0; pass < 6; pass++)
            {
                int bestD = -1, bestO = -1; float bestCost = float.MaxValue;
                for (int i = 0; i < 22; i++)
                {
                    if (s.Players[i].Side != ts || _duty[i] != Duty.Shape || SlotRole(i) != Role.DF || s.SentOff(i)) continue;
                    var slot = Slot(s, i);
                    for (int o = 0; o < 22; o++)
                    {
                        if (s.Players[o].Side == ts || taken[o] || s.SentOff(o) || s.IsKeeper(o)) continue;
                        float d = (s.Players[o].Pos - slot).Flat.Length;
                        if (d > 16f) continue;
                        float danger = s.Players[o].Pos.X * sgn;          // nearer our goal is more dangerous
                        float cost = d + danger * 0.15f;
                        if (cost < bestCost) { bestCost = cost; bestD = i; bestO = o; }
                    }
                }
                if (bestD < 0) break;
                _duty[bestD] = Duty.Marker; _mark[bestD] = bestO; taken[bestO] = true;
            }
        }

        // ---- Role layer and steering ----

        PlayerCommand Plan(MatchSimulation s, int i)
        {
            if (_duty[i] == Duty.Restart) return RestartPlan(s, i);
            _atSpotSince[i] = -1;
            switch (_duty[i])
            {
                case Duty.Keeper: return Keeper(s, i);
                case Duty.Carrier: return Carry(s, i);
                case Duty.Receiver: return Receive(s, i);
                case Duty.Chaser:
                {
                    if (DangerTouch(s, i)) return ClearAway(s, i);
                    Vec3 pb = PBall(s, S(s.Players[i].Side), out var pv);
                    return Cmd((pb.Flat + pv.Flat * 0.4f - s.Players[i].Pos).Flat.Normalized, true);
                }
                case Duty.Presser: return Press(s, i);
                case Duty.Cover:
                {
                    var side = s.Players[i].Side;
                    Vec3 goal = new Vec3(-s.AttackSign(side) * s.HalfLength, 0f, 0f);
                    Vec3 b = PBall(s, S(side)).Flat;
                    return GoTo(s, i, b + (goal - b).Normalized * 8f, 6f);
                }
                case Duty.Runner: return GoTo(s, i, _target[i], 2f);
                default: return Position(s, i);
            }
        }

        PlayerCommand Position(MatchSimulation s, int i)
        {
            if ((s.Tick + i) % RoleTicks == 0 || _target[i].LengthSq < 1e-6f) _target[i] = RoleTarget(s, i);
            return GoTo(s, i, _target[i] + Sway(s, i, 1.0f));
        }

        Vec3 RoleTarget(MatchSimulation s, int i)
        {
            var side = s.Players[i].Side; int si = S(side);
            int sgn = s.AttackSign(side);
            var ins = Teams[si].Instructions;
            Vec3 slot = Slot(s, i);
            Role role = SlotRole(i);
            bool have = _possTeam == si;
            var rng = s.AiRng;
            Vec3 t = slot;
            float offLine = s.SecondLastDefenderLine(side);           // in the team's frame
            if (have)
            {
                if (role != Role.DF) t = Refine(s, i, slot, offLine);
                // A forward makes a run in behind now and then when a teammate has the ball beyond the own third.
                int holder = s.Possessor;
                if (role == Role.FW && holder >= 0 && s.Players[holder].Side == side && s.Players[holder].Pos.X * sgn > -15f
                    && s.Tick >= _runCooldown[i] && s.Players[i].Pos.X * sgn > offLine - 8f && rng.NextFloat() < 0.012f + 0.012f * ins.Tempo)
                {
                    _runUntil[i] = s.Tick + 90; _runCooldown[i] = s.Tick + 600;
                    float rx = Math.Min(offLine + 14f, s.HalfLength - 8f);
                    _target[i] = new Vec3(rx * sgn, 0f, Clamp(s.Players[i].Pos.Z * 0.8f, -s.HalfWidth + 4f, s.HalfWidth - 4f));
                    return _target[i];
                }
                // Stay onside until the ball is played (steering constraint).
                float x = t.X * sgn;
                if (x > offLine - 0.5f && offLine > 0f) t = new Vec3((offLine - 0.5f) * sgn, 0f, t.Z);
            }
            else
            {
                Vec3 ownGoal = new Vec3(-sgn * s.HalfLength, 0f, 0f);
                int o = _mark[i];
                // The line is held (offside trap) only when the carrier is pressed or the ball goes backward; otherwise
                // the defenders drop to stay goal-side of the deepest attacker.
                bool hold = ins.OffsideTrap && HoldLine(s, side);
                float line = hold ? _line[si] : Math.Min(_line[si], DeepestAttacker(s, side) - 1.5f);
                line = Math.Max(line, -s.HalfLength + 5f);
                if (o >= 0)
                {
                    var op = s.Players[o].Pos.Flat;
                    t = op + (ownGoal - op).Normalized * 1.6f;
                    if (hold && t.X * sgn < line) t = new Vec3(line * sgn, 0f, t.Z);   // runners are left offside
                }
                else if (role == Role.DF) t = new Vec3(line * sgn, 0f, slot.Z);
                else if (role == Role.MF)
                {
                    // Block the lane between the ball and the opponent nearest the slot.
                    int near = -1; float nd = 14f;
                    for (int j = 0; j < 22; j++)
                    {
                        if (s.Players[j].Side == side || s.SentOff(j) || s.IsKeeper(j)) continue;
                        float d = (s.Players[j].Pos - slot).Flat.Length;
                        if (d < nd) { nd = d; near = j; }
                    }
                    if (near >= 0)
                    {
                        Vec3 b = PBall(s, si).Flat, mid = (b + s.Players[near].Pos.Flat) * 0.5f;
                        t = slot + (mid - slot) * 0.3f;
                    }
                }
            }
            return Separate(s, i, t);
        }

        /// The defending team may hold its line: the opposing carrier has an opponent within 3 m, or the ball is moving
        /// back toward the carrier's own goal.
        static bool HoldLine(MatchSimulation s, TeamSide defending)
        {
            int c = s.Possessor;
            int sgn = s.AttackSign(defending);
            if (s.Ball.Vel.X * sgn > 3f) return true;                // ball going back toward the attackers' goal
            if (c < 0 || s.Players[c].Side == defending) return false;
            return NearestOpponentDistance(s, c) < 3f;
        }

        /// The deepest opponent (outfield) in the defending team's frame (most negative x).
        static float DeepestAttacker(MatchSimulation s, TeamSide defending)
        {
            int sgn = s.AttackSign(defending);
            float m = float.MaxValue;
            for (int j = 0; j < 22; j++)
            {
                if (s.Players[j].Side == defending || s.SentOff(j) || s.IsKeeper(j)) continue;
                m = Math.Min(m, s.Players[j].Pos.X * sgn);
            }
            return m == float.MaxValue ? 0f : m;
        }

        /// Pushes a target away from teammates closer than 4 m to it.
        static Vec3 Separate(MatchSimulation s, int i, Vec3 t)
        {
            Vec3 push = Vec3.Zero;
            for (int j = 0; j < 22; j++)
            {
                if (j == i || s.Players[j].Side != s.Players[i].Side || s.SentOff(j)) continue;
                Vec3 d = (t - s.Players[j].Pos).Flat;
                float len = d.Length;
                if (len < 4f && len > 1e-3f) push += d * ((4f - len) / len * 0.5f);
            }
            var r = t + push;
            return new Vec3(Clamp(r.X, -s.HalfLength + 1f, s.HalfLength - 1f), 0f, Clamp(r.Z, -s.HalfWidth + 1f, s.HalfWidth - 1f));
        }

        /// In possession: the best of the slot and six points 5 m around it, scored by openness, threat, spacing,
        /// distance from the slot and the offside line (pitch-control-style refinement on a coarse ring).
        Vec3 Refine(MatchSimulation s, int i, Vec3 slot, float offLine)
        {
            var side = s.Players[i].Side;
            int sgn = s.AttackSign(side);
            float hl = s.HalfLength, half = s.Config.Rules.GoalWidth * 0.5f;
            Vec3 best = slot; float bestScore = float.MinValue;
            for (int k = 0; k < 7; k++)
            {
                Vec3 c = k == 0 ? slot : slot + new Vec3((float)Math.Cos(k * 1.0471976) * 5f, 0f, (float)Math.Sin(k * 1.0471976) * 5f);
                if (Math.Abs(c.X) > hl - 2f || Math.Abs(c.Z) > s.HalfWidth - 2f) continue;
                float open = 10f;
                for (int j = 0; j < 22; j++) if (s.Players[j].Side != side && !s.SentOff(j)) open = Math.Min(open, (s.Players[j].Pos - c).Flat.Length);
                float crowd = 0f;
                for (int j = 0; j < 22; j++)
                {
                    if (j == i || s.Players[j].Side != side) continue;
                    float d = (s.Players[j].Pos - c).Flat.Length;
                    if (d < 7f) crowd += (7f - d);
                }
                float x = c.X * sgn;
                float score = Math.Min(open, 8f) * 0.6f + PitchValue.XT(x, c.Z, hl, half) * 40f - crowd * 0.25f - (c - slot).Flat.Length * 0.25f;
                if (x > offLine && offLine > 0f) score -= 10f;
                if (score > bestScore) { bestScore = score; best = c; }
            }
            return best;
        }

        // ---- Defending ----

        PlayerCommand Press(MatchSimulation s, int i)
        {
            var side = s.Players[i].Side; int si = S(side);
            int sgn = s.AttackSign(side);
            int c = s.Possessor >= 0 && s.Players[s.Possessor].Side != side ? s.Possessor : -1;
            Vec3 pb = PBall(s, si, out var pv);
            if (c < 0) return Cmd((pb.Flat + pv.Flat * 0.4f - s.Players[i].Pos).Flat.Normalized, true);
            ref var p = ref s.Players[i];
            var cp = s.Players[c].Pos.Flat;
            Vec3 ownGoal = new Vec3(-sgn * s.HalfLength, 0f, 0f);
            float d = (cp - p.Pos).Flat.Length;
            var rng = s.AiRng;
            float aggress = 0.35f + 0.65f * PressAmount(si);
            if (s.Tick >= _nextDecision[i] && d < 2.6f)
            {
                _nextDecision[i] = s.Tick + DecisionTicks;
                float ballDist = (s.Ball.Pos - p.Pos).Flat.Length;
                float angle = s.ApproachAngle(i, c);
                Vec3 toBall = (s.Ball.Pos - p.Pos).Flat.Normalized;
                var a = s.Attr(i);
                if (ballDist <= MatchSimulation.StandingReach(a) && angle <= MatchSimulation.FromBehindDeg && s.Ball.Pos.Y < 0.8f)
                {
                    if (rng.NextFloat() < 0.30f + 0.35f * aggress * PlayerAttributes.N(a.StandingTackle)) return Cmd(toBall, true, ActionButtons.Tackle);
                }
                else if (angle > MatchSimulation.FromBehindDeg && d <= MatchSimulation.BodyContact)
                {
                    if (rng.NextFloat() < FoulRiskFromBehind * aggress) return Cmd(toBall, true, ActionButtons.Tackle);   // rash: a foul
                }
                else if (ballDist > 1.3f && ballDist < 2.3f && angle < 110f && s.Players[c].Vel.Length > 3.5f)
                {
                    if (rng.NextFloat() < SlideChance * aggress * PlayerAttributes.N(a.SlidingTackle)) return Cmd(toBall, true, ActionButtons.SlideTackle);
                }
            }
            // Approach goal-side of the carrier, then close down to tackling distance.
            Vec3 goalSide = cp + (ownGoal - cp).Normalized * (d > 3f ? 1.5f : 0.6f);
            return Cmd((goalSide - p.Pos).Flat.Normalized * Math.Min(1f, (goalSide - p.Pos).Flat.Length / 1.5f + 0.3f), d > 2f);
        }

        /// Per decision near the carrier: chance of a rash challenge from behind (×aggression) and of a slide.
        public static float FoulRiskFromBehind = 0.16f, SlideChance = 0.10f;

        // ---- Action layer ----

        PlayerCommand Carry(MatchSimulation s, int i)
        {
            ref var p = ref s.Players[i];
            if (DangerTouch(s, i)) return ClearAway(s, i);
            if (s.Tick < _nextDecision[i] || !s.CanStrike(i))
            {
                // Keep the ball under control: a ball running away is chased first, then the carry continues.
                Vec3 toBall = (s.Ball.Pos - p.Pos).Flat;
                if (toBall.Length > 0.7f) return Cmd(toBall.Normalized, toBall.Length > 2f || (s.Ball.Vel.Flat.Length > 5f));
                return Cmd(_lastMove[i], _lastSprint[i]);
            }
            _nextDecision[i] = s.Tick + DecisionTicks;
            var best = BestAction(s, i, false);
            int si = S(p.Side);
            LastChoice[si] = best;
            return Execute(s, i, best);
        }

        PlayerCommand Execute(MatchSimulation s, int i, in ActionOption a)
        {
            ref var p = ref s.Players[i];
            int sgn = s.AttackSign(p.Side);
            var rng = s.AiRng;
            switch (a.Kind)
            {
                case ActionKind.Shot:
                {
                    // Aim at the side away from the keeper; the sim aims by the stick Z (above its 0.2 dead zone; inside it, the far corner).
                    int k = s.Keeper(p.Side == TeamSide.Home ? TeamSide.Away : TeamSide.Home);
                    float aim = (s.Players[k].Pos.Z >= 0f ? -1f : 1f) * rng.Range(0.25f, 0.65f);
                    float dist = (new Vec3(sgn * s.HalfLength, 0f, 0f) - p.Pos).Flat.Length;
                    float power = Clamp(0.35f + dist / 40f + rng.Range(-0.1f, 0.1f), 0.3f, 0.95f);
                    return Cmd(new Vec3(0f, 0f, aim), false, ActionButtons.Shoot, power);
                }
                case ActionKind.Pass:
                case ActionKind.ThroughPass:
                case ActionKind.LobPass:
                {
                    Vec3 d = (s.Players[a.Receiver].Pos - p.Pos).Flat;
                    var button = a.Kind == ActionKind.Pass ? ActionButtons.Pass : a.Kind == ActionKind.ThroughPass ? ActionButtons.ThroughPass : ActionButtons.LobPass;
                    float power = a.Kind == ActionKind.ThroughPass ? Clamp(((a.Target - s.Players[a.Receiver].Pos).Flat.Length - 5f) / 6f, 0f, 1f) : 0.5f;
                    return Cmd(d.Normalized * 0.35f, false, button, power);
                }
                case ActionKind.Clear:
                {
                    var lb = LongBall(s, i);
                    if (lb.Receiver >= 0) return Execute(s, i, lb);
                    float zs = p.Pos.Z >= 0f ? 1f : -1f;
                    Vec3 dir = new Vec3(sgn * 0.65f, 0f, zs * 0.76f);             // about 50° toward the near touchline
                    return Cmd(dir * 0.35f, false, ActionButtons.LobPass, 1f);
                }
                default:
                {
                    Vec3 dir = (a.Target - p.Pos).Flat.Normalized;
                    float pressure = NearestOpponentDistance(s, i);
                    bool sprint = pressure > 5f && dir.X * sgn > 0.3f;
                    _lastMove[i] = dir; _lastSprint[i] = sprint;
                    _nextDecision[i] = s.Tick + DecisionTicks / 2 + 2;
                    return Cmd(dir, sprint);
                }
            }
        }

        /// In the own third, a player that can strike the ball while it or the player is moving toward the own goal
        /// would push it goalward with a dribble touch; it clears instead (first time), as defenders do.
        static bool DangerTouch(MatchSimulation s, int i)
        {
            ref var p = ref s.Players[i];
            int sgn = s.AttackSign(p.Side);
            if (s.IsKeeper(i) || p.Pos.X * sgn > -s.HalfLength + 25f || !s.CanStrike(i) || s.RestartPending) return false;
            return p.Vel.X * sgn < -0.5f || s.Ball.Vel.X * sgn < -2f;
        }

        PlayerCommand ClearAway(MatchSimulation s, int i)
        {
            ref var p = ref s.Players[i];
            int sgn = s.AttackSign(p.Side);
            float zs = p.Pos.Z >= 0f ? 1f : -1f;
            if (NearestOpponentDistance(s, i) < 4f)
                return Cmd(new Vec3(sgn * 0.65f, 0f, zs * 0.76f) * 0.35f, false, ActionButtons.LobPass, 1f);
            return Cmd(new Vec3(sgn * 0.5f, 0f, zs * 0.866f), false);     // unpressed: turn the ball away from goal
        }

        /// Receiving a pass: step onto the ball's path (the nearest point of its rolling line ahead of it) and meet it;
        /// a lofted ball is met at its landing target.
        PlayerCommand Receive(MatchSimulation s, int i)
        {
            ref var p = ref s.Players[i];
            Vec3 b = s.Ball.Pos.Flat, v = s.Ball.Vel.Flat;
            float sp = v.Length;
            if (s.Ball.Pos.Y > 1.5f || sp < 1f) return GoTo(s, i, s.Ball.Pos.Y > 1.5f ? s.PassTarget : b, 0.3f);
            Vec3 u = v * (1f / sp);
            Vec3 rel = (p.Pos - b).Flat;
            float along = Math.Max(rel.X * u.X + rel.Z * u.Z, 0f);
            Vec3 meet = b + u * along;
            // Come toward the ball a little rather than waiting on the line.
            Vec3 toBall = (b - meet);
            float tb = toBall.Length;
            if (tb > 1f) meet += toBall * (Math.Min(2f, tb * 0.3f) / tb);
            return GoTo(s, i, meet, 0.2f);
        }

        /// A long ball upfield: a lofted pass to the most advanced teammate 25–50 m away inside 60° of straight ahead.
        ActionOption LongBall(MatchSimulation s, int i)
        {
            ref var p = ref s.Players[i];
            int sgn = s.AttackSign(p.Side);
            int best = -1; float bx = float.MinValue;
            for (int j = 0; j < 22; j++)
            {
                if (j == i || s.Players[j].Side != p.Side || s.SentOff(j) || s.IsKeeper(j)) continue;
                Vec3 d = (s.Players[j].Pos - p.Pos).Flat;
                float len = d.Length;
                if (len < 25f || len > 50f || d.X * sgn < 0.5f * len) continue;
                float x = s.Players[j].Pos.X * sgn;
                if (x > 0f && x > s.Ball.Pos.X * sgn && x > s.SecondLastDefenderLine(p.Side)) continue;   // offside
                if (x > bx) { bx = x; best = j; }
            }
            return best < 0 ? new ActionOption { Kind = ActionKind.Clear, Receiver = -1 }
                            : new ActionOption { Kind = ActionKind.LobPass, Receiver = best, Target = s.Players[best].Pos.Flat, P = ClearWin };
        }

        static float NearestOpponentDistance(MatchSimulation s, int i)
        {
            float bd = 99f;
            for (int j = 0; j < 22; j++)
            {
                if (s.Players[j].Side == s.Players[i].Side || s.SentOff(j)) continue;
                bd = Math.Min(bd, (s.Players[j].Pos - s.Players[i].Pos).Flat.Length);
            }
            return bd;
        }

        /// Scores every option of the carrier and returns the best (with difficulty noise). <paramref name="restart"/>
        /// limits the options to passes and shots (a free kick, corner or throw-in).
        public ActionOption BestAction(MatchSimulation s, int i, bool restart)
        {
            ref var p = ref s.Players[i];
            var side = p.Side; int si = S(side);
            int sgn = s.AttackSign(side);
            float hl = s.HalfLength, half = s.Config.Rules.GoalWidth * 0.5f;
            var ins = Teams[si].Instructions;
            float sigma = Teams[si].Difficulty.Noise;
            var rng = s.AiRng;
            float px = p.Pos.X * sgn, pz = p.Pos.Z;
            float here = PitchValue.XT(px, pz, hl, half);
            // The opponents' threat if they win the ball here, weighted up to 3× near the own goal (risk aversion).
            float loseCost = PitchValue.XT(-px, pz, hl, half) * (1f + RiskWeight * Math.Max(0f, -px / hl));
            float offLine = s.SecondLastDefenderLine(side);
            var best = new ActionOption { Kind = ActionKind.Dribble, Receiver = -1, Target = p.Pos, Score = float.MinValue };
            void Consider(ActionOption o)
            {
                o.Score *= 1f + sigma * Gauss(rng);
                if (o.Score > best.Score) best = o;
            }

            // Shot.
            bool throwIn = restart && s.LastRestart.Type == Restart.ThrowIn;
            if (!throwIn && !(restart && s.LastRestart.Type == Restart.CornerKick) && s.CanStrike(i))
            {
                float xg = PitchValue.XG(px, pz, hl, half);
                float pressure = NearestOpponentDistance(s, i);
                xg *= 0.55f + 0.45f * Math.Min(1f, pressure / 3f);
                xg *= 0.8f + 0.4f * PlayerAttributes.N(s.Attr(i).Finishing);
                if (xg >= ShootMinXG && !s.IsKeeper(i))
                    Consider(new ActionOption { Kind = ActionKind.Shot, Receiver = -1, Target = new Vec3(sgn * hl, 0f, 0f), P = xg, Value = 1f, Score = xg * (1f + 0.3f * ins.Tempo) });
            }

            // Passes.
            for (int j = 0; j < 22; j++)
            {
                if (j == i || s.Players[j].Side != side || s.SentOff(j)) continue;
                ref var q = ref s.Players[j];
                Vec3 d = (q.Pos - p.Pos).Flat;
                float dist = d.Length;
                if (dist < 5f || dist > 50f) continue;
                if (s.IsKeeper(j) && (px > -hl * 0.4f || restart)) continue;         // back to the keeper only when deep
                float qx = q.Pos.X * sgn;
                if (!throwIn && qx > 0f && qx > s.Ball.Pos.X * sgn && qx > offLine && rng.NextFloat() >= sigma) continue;   // would be offside (misjudged now and then)
                // Ground pass to feet.
                float speed = 13f + 0.15f * dist;
                Vec3 target = q.Pos.Flat + q.Vel.Flat * (dist / speed);
                float pg = PassSuccess(s, i, j, target, speed, false);
                float vg = PitchValue.XT(target.X * sgn, target.Z, hl, half);
                float prog = (target.X * sgn - px) / 10f;
                Consider(new ActionOption { Kind = ActionKind.Pass, Receiver = j, Target = target, P = pg, Value = vg,
                    Score = pg * (vg + PossessionValue) - (1f - pg) * loseCost + 0.004f * ins.Tempo * prog });
                // Through ball into the run of a teammate moving forward.
                if (!throwIn && q.Vel.X * sgn > 2.5f && SlotRole(j) != Role.GK)
                {
                    Vec3 lead = q.Vel.Flat.Normalized;
                    for (int k = 0; k < 2; k++)
                    {
                        Vec3 tt = q.Pos.Flat + lead * (6f + 4f * k);
                        if (Math.Abs(tt.X) > hl - 1f || Math.Abs(tt.Z) > s.HalfWidth - 1f) continue;
                        float pt = PassSuccess(s, i, j, tt, speed + 2f, false);
                        float vt = PitchValue.XT(tt.X * sgn, tt.Z, hl, half);
                        Consider(new ActionOption { Kind = ActionKind.ThroughPass, Receiver = j, Target = tt, P = pt, Value = vt,
                            Score = pt * (vt + PossessionValue) - (1f - pt) * loseCost + 0.006f * ins.Tempo * (tt.X * sgn - px) / 10f });
                    }
                }
                // Lofted pass over the lines to a distant teammate.
                if (dist > 22f && !throwIn && !s.IsKeeper(j) && qx > px - 5f && qx > -hl + 25f)   // never lofted backwards or into the own box
                {
                    float pl = PassSuccess(s, i, j, q.Pos.Flat, 18f, true);
                    float vl = PitchValue.XT(q.Pos.X * sgn, q.Pos.Z, hl, half);
                    Consider(new ActionOption { Kind = ActionKind.LobPass, Receiver = j, Target = q.Pos.Flat, P = pl, Value = vl,
                        Score = pl * (vl + PossessionValue) - (1f - pl) * loseCost + 0.004f * ins.Tempo * (q.Pos.X * sgn - px) / 10f });
                }
            }
            if (restart) return best.Score > float.MinValue ? best : new ActionOption { Kind = ActionKind.Clear, Receiver = -1, Score = 0f };

            // Dribbles: toward goal, ±35°, ±70°, and away from the nearest opponent.
            Vec3 toGoal = (new Vec3(sgn * hl, 0f, 0f) - p.Pos).Flat.Normalized;
            for (int k = -2; k <= 3; k++)
            {
                Vec3 dir;
                if (k == 3)
                {
                    int o = -1; float od = 99f;
                    for (int j = 0; j < 22; j++) if (s.Players[j].Side != side && !s.SentOff(j)) { float dd = (s.Players[j].Pos - p.Pos).Flat.Length; if (dd < od) { od = dd; o = j; } }
                    if (o < 0 || od > 6f) continue;
                    dir = (p.Pos - s.Players[o].Pos).Flat.Normalized;
                    if (px < -hl / 3f && dir.X * sgn < -0.3f) continue;            // never dribble toward the own goal near it
                }
                else
                {
                    double a = Math.Atan2(toGoal.Z, toGoal.X) + k * 0.61;
                    dir = new Vec3((float)Math.Cos(a), 0f, (float)Math.Sin(a));
                }
                Vec3 q = p.Pos.Flat + dir * 4f;
                if (Math.Abs(q.X) > hl - 0.5f || Math.Abs(q.Z) > s.HalfWidth - 1f) continue;
                float tMe = 4f / 6f;
                float m = float.MaxValue;
                for (int j = 0; j < 22; j++)
                {
                    if (s.Players[j].Side == side || s.SentOff(j)) continue;
                    m = Math.Min(m, PitchValue.ReachTime(s.Players[j].Pos, q, 7f, 0.15f, 1.0f) - tMe);
                }
                float pk = PitchValue.Sigmoid(m / 0.2f) * (0.85f + 0.15f * PlayerAttributes.N(s.Attr(i).BallControl));
                float v = PitchValue.XT(q.X * sgn, q.Z, hl, half);
                Consider(new ActionOption { Kind = ActionKind.Dribble, Receiver = -1, Target = q, P = pk, Value = v, Score = pk * (v + PossessionValue + CarryBias * (1f - ins.Tempo)) - (1f - pk) * loseCost });
            }

            // Clearance: deep, under pressure.
            // Clearance: a long ball forward, contested where it lands (won about 40% of the time).
            if (px < -hl * 0.4f && NearestOpponentDistance(s, i) < 3f)
            {
                float lx = Math.Min(px + 40f, hl - 15f);
                float sc = ClearWin * PitchValue.XT(lx, 0f, hl, half) - (1f - ClearWin) * PitchValue.XT(-lx, 0f, hl, half);
                Consider(new ActionOption { Kind = ActionKind.Clear, Receiver = -1, Target = new Vec3(lx * sgn, 0f, p.Pos.Z * 0.5f), P = ClearWin, Value = 0f, Score = sc });
            }
            return best;
        }

        /// Chance a pass arrives: along the path, the ball must beat every opponent to each point (time-to-intercept
        /// against ball arrival time); at the end the receiver must beat them too. Lofted passes are only contested
        /// where they land. Execution error of the passer reduces it for long passes.
        public static float PassSuccess(MatchSimulation s, int passer, int receiver, Vec3 target, float speed, bool lofted)
        {
            var side = s.Players[passer].Side;
            Vec3 a = s.Ball.Pos.Flat;
            Vec3 path = target - a;
            float len = path.Length;
            float m = float.MaxValue;
            // Ground passes use the sim's own pace: launched so the ball arrives at Strike.ArrivalSpeed, decelerating
            // roughly linearly with distance on the way.
            float va = Strike.ArrivalSpeed(len), v0 = lofted ? speed : Strike.EstimatedPassLaunchSpeed(s.Ball, len);
            if (!lofted)
            {
                for (int k = 1; k <= 6; k++)
                {
                    float f = k / 6f;
                    Vec3 q = a + path * f;
                    float tb = len * f / (v0 - (v0 - va) * f * 0.5f);
                    for (int j = 0; j < 22; j++)
                    {
                        if (s.Players[j].Side == side || s.SentOff(j)) continue;
                        m = Math.Min(m, PitchValue.ReachTime(s.Players[j].Pos, q, 7f, 0.2f, 1.0f) - tb);
                    }
                }
            }
            float tEnd = lofted ? len / speed + 0.6f : len / ((v0 + va) * 0.5f);
            float tr = PitchValue.ReachTime(s.Players[receiver].Pos, target, 7f, 0f, 0.8f);
            float oppEnd = float.MaxValue;
            for (int j = 0; j < 22; j++)
            {
                if (s.Players[j].Side == side || s.SentOff(j)) continue;
                oppEnd = Math.Min(oppEnd, PitchValue.ReachTime(s.Players[j].Pos, target, 7f, 0.2f, 1.0f));
            }
            m = Math.Min(m, oppEnd - Math.Max(tr, tEnd) + 0.2f);
            var at = s.Attr(passer);
            float skill = PlayerAttributes.N(lofted ? at.LongPassing : at.ShortPassing);
            float accuracy = 1f - Math.Max(0f, len - 15f) * 0.006f * (1.3f - skill) - (lofted ? 0.12f : 0f);
            return PitchValue.Sigmoid(m / 0.18f) * Clamp(accuracy, 0.3f, 1f);
        }

        // ---- Goalkeeper ----

        PlayerCommand Keeper(MatchSimulation s, int i)
        {
            ref var p = ref s.Players[i];
            var side = p.Side; int si = S(side);
            int sgn = s.AttackSign(side);
            if (s.KeeperHolding == i || s.Possessor == i)
            {
                if ((s.KeeperHolding == i && s.HoldTicks < _holdFor[si]) || !s.CanStrike(i) || s.Tick < _nextDecision[i])
                    return Cmd(new Vec3(sgn * 0.05f, 0f, 0f), false);
                // Distribution: a safe short pass when one is on, else a long kick to the best distant target.
                var best = BestAction(s, i, true);
                if (best.Kind == ActionKind.Pass && best.P < 0.8f) best = LongBall(s, i);
                if (best.Kind == ActionKind.Clear || best.Receiver < 0) return Cmd(new Vec3(sgn, 0f, 0f) * 0.35f, false, ActionButtons.LobPass, 1f);
                LastChoice[si] = best;
                return Execute(s, i, best);
            }
            Vec3 goal = new Vec3(-sgn * s.HalfLength, 0f, 0f);
            Vec3 b = PBall(s, si, out var bv).Flat;
            float toward = bv.X * -sgn;
            // A ball passed to the keeper, or a slow ball rolling toward his goal: go and collect it.
            if (s.Possessor < 0 && s.KeeperHolding < 0 && toward <= 8f)
            {
                bool passedToMe = s.PassReceiver == i && s.Tick - s.PassTick < 240;
                bool intoGoal = false;
                if (toward > 0.5f && (b - goal).Length < 30f)
                {
                    float tl = (b.X - goal.X) / -bv.X;                       // time to reach the goal line
                    float zl = b.Z + bv.Z * tl;
                    intoGoal = tl > 0f && Math.Abs(zl) < s.Config.Rules.GoalWidth * 0.5f + 1f;
                }
                if (passedToMe || intoGoal) return Receive(s, i);
            }
            // Shot reaction: a fast ball heading for goal; move along the keeper's line to where it will cross.
            if (toward > 8f)
            {
                float t = (p.Pos.X - b.X) / bv.X;
                if (t > 0f && t < 1.5f)
                {
                    float z = b.Z + bv.Z * t, half = s.Config.Rules.GoalWidth * 0.5f;
                    if (Math.Abs(z) < half + 1.5f) return GoTo(s, i, new Vec3(p.Pos.X, 0f, z), 0.5f);
                }
            }
            // Sweep: a loose ball in front of goal that the keeper reaches clearly first.
            if (s.Possessor < 0 && (b - goal).Length < 26f && bv.Flat.Length < 16f)
            {
                float mine = PitchValue.ReachTime(p.Pos, b, 7f, 0.1f, 0.5f);
                bool first = true;
                for (int j = 0; j < 22; j++)
                    if (s.Players[j].Side != side && !s.SentOff(j) && PitchValue.ReachTime(s.Players[j].Pos, b, 7f, 0.1f, 0.8f) < mine * 1.25f) { first = false; break; }
                if (first)
                {
                    if (s.CanStrike(i) && !s.InOwnPenaltyArea(s.Ball.Pos, side)) return Cmd(new Vec3(sgn, 0f, 0f) * 0.35f, true, ActionButtons.LobPass, 1f);   // outside the area: kick it clear
                    return GoTo(s, i, b, 2f);
                }
            }
            Vec3 spot = KeeperPositioner.Position(s, i, b, Teams[si].Instructions.LineHeight);
            return GoTo(s, i, spot + Sway(s, i, 0.6f), 4f);
        }

        // ---- Restarts ----

        PlayerCommand RestartPlan(MatchSimulation s, int i)
        {
            var r = s.LastRestart;
            ref var p = ref s.Players[i];
            int sgn = s.AttackSign(p.Side);
            var rng = s.AiRng;
            if (p.Side == r.Team && i == Taker(s))
            {
                Vec3 facing = r.Type == Restart.ThrowIn ? new Vec3(sgn * 0.5f, 0f, -Math.Sign(r.Spot.Z)).Normalized : new Vec3(sgn, 0f, 0f);
                if (r.Type == Restart.CornerKick) facing = (new Vec3(sgn * (s.HalfLength - 11f), 0f, 0f) - r.Spot.Flat).Normalized;
                Vec3 stand = r.Spot.Flat - facing * 0.45f;
                float off = (stand - p.Pos.Flat).Length;
                if (off > (_atSpotSince[i] < 0 ? 0.25f : 0.7f)) { _atSpotSince[i] = -1; return GoTo(s, i, stand, 3f); }
                if (_atSpotSince[i] < 0) _atSpotSince[i] = s.Tick;
                if (s.Tick - _atSpotSince[i] < RestartWait(s, r.Type) || !s.CanStrike(i))
                    return off > 0.15f ? GoTo(s, i, stand, 3f) : Cmd(Vec3.Zero, false);   // stand still at the ball
                if (r.Type == Restart.Penalty)
                    return Cmd(new Vec3(0f, 0f, rng.NextFloat() < 0.5f ? -0.8f : 0.8f), false, ActionButtons.Shoot, rng.Range(0.3f, 0.7f));
                if (r.Type == Restart.KickOff)
                {
                    int t = NearestMate(s, i);
                    LastChoice[(int)p.Side] = new ActionOption { Kind = ActionKind.Pass, Receiver = t, Target = s.Players[t].Pos };
                    return Cmd((s.Players[t].Pos - p.Pos).Flat.Normalized * 0.35f, false, ActionButtons.Pass, 0.3f);
                }
                // A thrower waiting for a teammate to get free looks again every 0.1 s, not every tick (M3 P10: rating
                // all options each tick while waiting was most of the AI's cost).
                if (s.Tick < _nextDecision[i]) return Cmd(Vec3.Zero, false);
                var best = BestAction(s, i, true);
                if (r.Type == Restart.ThrowIn && best.P < 0.6f && s.Tick - _atSpotSince[i] < 3 * RestartWait(s, r.Type))
                {
                    _nextDecision[i] = s.Tick + Math.Max(1, Hz(s) / 10);
                    return Cmd(Vec3.Zero, false);                                  // nobody free yet: wait for a teammate to show
                }
                _atSpotSince[i] = -1;
                if (r.Type == Restart.FreeKickIndirect && best.Kind == ActionKind.Shot) best.Kind = ActionKind.Clear;   // no goal directly (Law 13)
                if (r.Type == Restart.CornerKick && best.Kind != ActionKind.LobPass)
                {
                    int t = BoxTarget(s, p.Side);
                    if (t >= 0) best = new ActionOption { Kind = ActionKind.LobPass, Receiver = t, Target = s.Players[t].Pos };
                }
                LastChoice[(int)p.Side] = best;
                if (best.Kind == ActionKind.Clear || (best.Kind != ActionKind.Shot && best.Receiver < 0))
                    return Cmd(facing * 0.35f, false, ActionButtons.LobPass, 0.8f);
                return Execute(s, i, best);
            }
            if (s.IsKeeper(i) && !(r.Type == Restart.GoalKick && p.Side == r.Team)) return Keeper(s, i);
            Vec3 slot = SetPieceSpot(s, i, r);
            if (p.Side != r.Team)
            {
                float keep = (r.Type == Restart.ThrowIn ? 2f : s.Config.Rules.RestartDistance) + 0.5f;
                Vec3 off = (slot - r.Spot).Flat;
                if (off.Length < keep) slot = r.Spot.Flat + (off.Length > 1e-3f ? off.Normalized : new Vec3(-sgn, 0f, 0f)) * keep;
                if (r.Type == Restart.Penalty && (s.InOwnPenaltyArea(slot, p.Side) || (slot - r.Spot).Flat.Length < keep))
                    slot = new Vec3(-sgn * (s.HalfLength - 18f), 0f, slot.Z);
            }
            else if (r.Type == Restart.Penalty && s.InOwnPenaltyArea(slot, p.Side == TeamSide.Home ? TeamSide.Away : TeamSide.Home))
                slot = new Vec3(sgn * (s.HalfLength - 18f), 0f, slot.Z);
            if (r.Type == Restart.KickOff) slot = new Vec3(sgn > 0 ? Math.Min(slot.X, -0.5f) : Math.Max(slot.X, 0.5f), 0f, slot.Z);
            return GoTo(s, i, slot + Sway(s, i, 0.6f));
        }

        /// Seconds a restart takes in a 90-minute match, from the award until it is taken (estimates: dead-ball time in
        /// top leagues is about 35 of 90 minutes over about 110 restarts). Scaled by the match length, so a 2 × 5-minute
        /// graybox match keeps restarts short; never under RestartWaitTicks.
        public static float RestartSeconds(Restart type)
        {
            switch (type)
            {
                case Restart.ThrowIn: return 8f;
                case Restart.GoalKick: return 14f;
                case Restart.CornerKick: return 20f;
                case Restart.FreeKickDirect: return 14f;
                case Restart.FreeKickIndirect: return 12f;
                case Restart.Penalty: return 35f;
                case Restart.KickOff: return 30f;
                default: return 5f;
            }
        }

        int RestartWait(MatchSimulation s, Restart type)
        {
            float scale = s.HalfTicks / (2700f * Hz(s));
            return Math.Max(RestartWaitTicks, (int)(RestartSeconds(type) * scale * Hz(s)));
        }

        /// Set pieces: at corners and wide free kicks near goal, the attacking team sends its forwards, central
        /// defenders and central midfielders into the box; the defending team packs the box zonally.
        Vec3 SetPieceSpot(MatchSimulation s, int i, RestartInfo r)
        {
            var side = s.Players[i].Side;
            Vec3 slot = Slot(s, i);
            if (r.Type == Restart.ThrowIn && side == r.Team) { var show = ThrowInShow(s, i, r); if (show.HasValue) return show.Value; }
            bool attackCorner = r.Type == Restart.CornerKick || (r.Type == Restart.FreeKickDirect || r.Type == Restart.FreeKickIndirect) && Math.Abs(r.Spot.X) > s.HalfLength - 30f;
            if (!attackCorner) return slot;
            int goalSign = Math.Sign(r.Spot.X);
            bool attacking = side == r.Team;
            if (attacking && s.AttackSign(side) != goalSign) return slot;    // own half free kick: normal shape
            var f = Teams[S(side)].Formation;
            int k = i % 11;
            Role role = f.Roles[k];
            bool central = Math.Abs(f.Slots[k].Z) < 0.35f;
            float gx = goalSign * s.HalfLength;
            int idx = (k * 7) % 6;
            Vec3 zone = new Vec3(gx - goalSign * (6f + 4f * (idx % 3)), 0f, -6f + 6f * (idx / 3) + (idx % 2) * 2f);
            if (attacking)
            {
                if (role == Role.FW || (central && role != Role.GK)) return zone;
                if (role == Role.DF) return new Vec3(-goalSign * 5f, 0f, f.Slots[k].Z * s.HalfWidth * 0.6f);   // rest defence
                return new Vec3(gx - goalSign * 20f, 0f, f.Slots[k].Z * 15f);                                // edge of the box
            }
            if (role == Role.FW && k == 10) return new Vec3(gx - goalSign * 40f, 0f, 0f);                // one stays up
            return zone;
        }

        /// At a throw-in the three outfield teammates nearest the spot come to show for the ball: each takes the most
        /// open of a set of points 6–14 m from the thrower (nearest teammate picks first), so the thrower has options.
        // The three show points are worked out once for the team and kept for RoleTicks (M3 P10: every teammate
        // recomputing them every tick was most of the AI's cost at throw-ins).
        readonly int[] _showWho = new int[3];
        readonly Vec3[] _showAt = new Vec3[3];
        int _showN, _showTick = int.MinValue;
        Vec3 _showSpot; TeamSide _showTeam;

        Vec3? ThrowInShow(MatchSimulation s, int i, RestartInfo r)
        {
            if (s.Tick - _showTick >= RoleTicks || s.Tick < _showTick || !_showSpot.Equals(r.Spot) || _showTeam != r.Team)
            { ComputeThrowInShow(s, r); _showTick = s.Tick; _showSpot = r.Spot; _showTeam = r.Team; }
            for (int k = 0; k < _showN; k++) if (_showWho[k] == i) return _showAt[k];
            return null;
        }

        void ComputeThrowInShow(MatchSimulation s, RestartInfo r)
        {
            var side = r.Team;
            int taker = Taker(s);
            Span3 near = default; int n = 0;
            for (int pass = 0; pass < 3; pass++)
            {
                int best = -1; float bd = float.MaxValue;
                for (int j = 0; j < 22; j++)
                {
                    if (s.Players[j].Side != side || j == taker || s.IsKeeper(j) || s.SentOff(j) || near.Has(j, n)) continue;
                    float d = (s.Players[j].Pos - r.Spot).Flat.Length;
                    if (d < bd) { bd = d; best = j; }
                }
                if (best < 0) break;
                near.Set(n++, best);
            }
            _showN = n;
            int sgn = s.AttackSign(side);
            float inward = -Math.Sign(r.Spot.Z);
            for (int k = 0; k < n; k++)
            {
                float bestOpen = float.MinValue; Vec3 bestPt = r.Spot.Flat;
                for (int a = 0; a < 7; a++)
                    for (int d = 0; d < 3; d++)
                    {
                        double ang = (-75 + 25 * a) * 0.0174532925;                     // from up the line, through infield, to back down the line
                        float dist = 6f + 4f * d;
                        Vec3 pt = r.Spot.Flat + new Vec3((float)Math.Cos(ang) * sgn * dist, 0f, (float)Math.Sin(ang + Math.PI / 2) * inward * dist);
                        if (Math.Abs(pt.Z) > s.HalfWidth - 1.5f || Math.Abs(pt.X) > s.HalfLength - 2f) continue;
                        if (k > 0 && (pt - _showAt[0]).Length < 6f) continue;
                        if (k > 1 && (pt - _showAt[1]).Length < 6f) continue;
                        float open = float.MaxValue;
                        for (int j = 0; j < 22; j++)
                            if (s.Players[j].Side != side && !s.SentOff(j)) open = Math.Min(open, (s.Players[j].Pos - pt).Flat.Length);
                        float score = Math.Min(open, 8f) + 0.15f * (pt.X - r.Spot.X) * sgn;
                        if (score > bestOpen) { bestOpen = score; bestPt = pt; }
                    }
                _showWho[k] = near.Get(k); _showAt[k] = bestPt;
            }
        }

        struct Span3
        {
            int _a, _b, _c;
            public void Set(int k, int v) { if (k == 0) _a = v; else if (k == 1) _b = v; else _c = v; }
            public int Get(int k) => k == 0 ? _a : k == 1 ? _b : _c;
            public bool Has(int v, int n) { for (int k = 0; k < n; k++) if (Get(k) == v) return true; return false; }
        }

        int BoxTarget(MatchSimulation s, TeamSide side)
        {
            int sgn = s.AttackSign(side), best = -1; float bestScore = float.MinValue;
            for (int j = 0; j < 22; j++)
            {
                if (s.Players[j].Side != side || s.SentOff(j) || s.IsKeeper(j)) continue;
                var q = s.Players[j].Pos;
                if (q.X * sgn < s.HalfLength - 18f) continue;
                float open = 10f;
                for (int o = 0; o < 22; o++) if (s.Players[o].Side != side) open = Math.Min(open, (s.Players[o].Pos - q).Flat.Length);
                float score = open + s.AiRng.Range(0f, 3f);
                if (score > bestScore) { bestScore = score; best = j; }
            }
            return best;
        }

        static int NearestMate(MatchSimulation s, int i)
        {
            int best = -1; float bd = float.MaxValue;
            for (int j = 0; j < 22; j++)
            {
                if (j == i || s.Players[j].Side != s.Players[i].Side || s.IsKeeper(j) || s.SentOff(j)) continue;
                float d = (s.Players[j].Pos - s.Players[i].Pos).Flat.Length;
                if (d < bd) { bd = d; best = j; }
            }
            return best;
        }

        /// Restart taker: the goalkeeper for goal kicks, else the outfield player of the awarded team nearest the spot.
        static int Taker(MatchSimulation s)
        {
            var r = s.LastRestart;
            if (r.Type == Restart.GoalKick) return s.Keeper(r.Team);
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < 22; i++)
            {
                if (s.Players[i].Side != r.Team || s.IsKeeper(i) || s.SentOff(i) || s.IsHuman(i)) continue;
                float d = (s.Players[i].Pos - r.Spot).Flat.Length;
                if (d < bd) { bd = d; best = i; }
            }
            for (int i = 0; i < 22; i++)
                if (s.IsHuman(i) && s.Players[i].Side == r.Team && (s.Players[i].Pos - r.Spot).Flat.Length < bd) return -1;
            return best;
        }
    }
}
