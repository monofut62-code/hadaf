using System;
using System.Collections.Generic;
using Hadaf.Sim.Ball;

namespace Hadaf.Sim.Street
{
    /// "Haiba": a five-a-side rooftop match. The ball never leaves play (walls and a roof net), there is no offside and
    /// no foul, and one shared meter is pulled to and fro by bold and timid play. Engine-free and deterministic like the
    /// 11-a-side simulation, with which it shares only the ball physics, the random generator and the vector type.
    /// Players 0-4 are side 0 (attacks +X), 5-9 side 1; 0 and 5 are the keepers, always played by the AI.
    public sealed partial class StreetMatch
    {
        public const int PerSide = 5, Count = 10, Hz = 60;
        const float Dt = 1f / Hz;

        public readonly StreetTuning T;
        public readonly StreetPlayer[] Players = new StreetPlayer[Count];
        public readonly BallModel Ball;
        public readonly List<StreetEvent> Events = new List<StreetEvent>();

        public int Tick { get; private set; }
        public StreetPhase Phase { get; private set; }
        public int PhaseTicks { get; private set; }
        /// Ticks of play left; in golden goal, ticks left of it.
        public int ClockTicks { get; private set; }
        public bool Golden { get; private set; }
        public readonly int[] Score = new int[2];
        /// -1 while undecided, 0 or 1 the winner, 2 a draw.
        public int Winner { get; private set; } = -1;
        /// Player with the ball at his feet or in his hands, -1 when it is loose.
        public int Owner { get; private set; } = -1;
        public int LastTouch { get; private set; } = -1;
        public int Scorer { get; private set; } = -1;

        /// -1 (side 1 has it all) to 1 (side 0 has it all).
        public float Haiba { get; private set; }
        /// The side that filled the meter and may light it, or -1.
        public int ReadySide { get; private set; } = -1;
        /// The side that lit it, or -1; while lit, every goal counts double for either side.
        public int LitSide { get; private set; } = -1;
        public int LitTicks { get; private set; }
        /// How full the shot is (0..1) for a side's controlled player.
        public float Charge(int side) => _charge[side] <= 0 ? 0f : Math.Min(1f, _charge[side] / (float)T.ShotChargeTicks);

        /// Which player each side's human controls (-1: the AI plays the whole side).
        public readonly int[] Controlled = { -1, -1 };
        public readonly StreetSkill[] Ai = { StreetSkill.Normal, StreetSkill.Normal };
        /// The player a pass is on its way to, or -1.
        public int PassTo { get; private set; } = -1;

        public float HalfLength => T.Length * 0.5f;
        public float HalfWidth => T.Width * 0.5f;
        public static int Dir(int side) => side == 0 ? 1 : -1;
        public Vec3 GoalOf(int side) => new Vec3(-Dir(side) * HalfLength, 0f, 0f);

        readonly DetRng _rng;
        readonly StreetButtons[] _prev = new StreetButtons[2];
        readonly int[] _charge = new int[2], _switchLock = new int[2];
        readonly int[] _bufferTick = { -1000, -1000 }; readonly bool[] _bufferShot = new bool[2]; readonly float[] _bufferPower = new float[2];
        readonly StreetInput[] _in = new StreetInput[2];
        readonly Dictionary<int, int> _lastBold = new Dictionary<int, int>(); readonly Dictionary<int, int> _boldRun = new Dictionary<int, int>();
        int _kickOffSide, _gainTick, _lastKicker = -1, _kickTick = -1000, _fromMate = -1, _holdUntil, _possSide = -1, _wasteTicks;
        bool _kickWasShot, _kickOneTouch, _wallHit, _lastMinuteTold;
        // the kick being wound up
        int _pendTick = -1, _pendTo = -1; Vec3 _pendVel; bool _pendShot, _pendOne;
        // the keepers' reading of the ball in flight
        int _readTick = -1; float _crossZ, _crossY; bool _onTarget;

        public StreetMatch(ulong seed, StreetTuning tuning = null, bool human0 = false, bool human1 = false)
        {
            T = tuning ?? new StreetTuning();
            _rng = new DetRng(seed);
            Ball = new BallModel(T.BallWorld());
            for (int i = 0; i < Count; i++) Players[i] = new StreetPlayer { Id = i, Side = i / PerSide, Keeper = i % PerSide == 0 };
            ClockTicks = T.MatchSeconds * Hz;
            _human[0] = human0; _human[1] = human1;
            Haiba = Clamp(T.StartHaiba, -1f, 1f);
            for (int s = 0; s < 2; s++) if (_human[s]) Ai[s] = StreetSkill.Mate;
            _kickOffSide = _rng.Range(0, 2);
            SetKickOff();
        }

        readonly bool[] _human = new bool[2];
        public bool Human(int side) => _human[side];

        void Say(StreetEventType type, int side, int player, float value = 0f) =>
            Events.Add(new StreetEvent { Tick = Tick, Type = type, Side = side, Player = player, Value = value, Pos = Ball.Pos });

        // ------------------------------------------------------------------ kick-off and clock
        static readonly Vec3[] Shape = { new Vec3(-0.94f, 0, 0), new Vec3(-0.55f, 0, 0), new Vec3(-0.30f, 0, -0.55f), new Vec3(-0.30f, 0, 0.55f), new Vec3(-0.12f, 0, 0) };

        void SetKickOff()
        {
            Phase = StreetPhase.KickOff; PhaseTicks = 0;
            foreach (var p in Players)
            {
                var s = Shape[p.Id % PerSide];
                p.Pos = new Vec3(Dir(p.Side) * s.X * HalfLength, 0f, s.Z * HalfWidth);
                if (p.Id % PerSide == 4) p.Pos = new Vec3(p.Side == _kickOffSide ? -Dir(p.Side) * 0.45f : -Dir(p.Side) * 3.2f, 0f, 0f);
                p.Vel = Vec3.Zero; p.Heading = p.Side == 0 ? 0f : MathF.PI; p.Act = StreetAct.None; p.SkillReady = 0; p.StealTicks = 0; p.SpotTick = -100;
            }
            Ball.Place(new Vec3(0f, Ball.Radius, 0f));
            _pendTick = -1; PassTo = -1; _readTick = -1; _lastKicker = -1; _fromMate = -1; _wasteTicks = 0; _safeUntil = 0;
            _charge[0] = _charge[1] = 0; _bufferTick[0] = _bufferTick[1] = -1000;
            Take(_kickOffSide * PerSide + 4, false);
            for (int s = 0; s < 2; s++) Controlled[s] = _human[s] ? s * PerSide + 4 : -1;
            Say(StreetEventType.KickOff, _kickOffSide, Owner);
        }

        public void Step(StreetInput side0, StreetInput side1)
        {
            Tick++; PhaseTicks++;
            _in[0] = side0; _in[1] = side1;
            foreach (var p in Players) { p.Move = Vec3.Zero; p.Sprint = false; if (p.Act != StreetAct.None && Tick >= p.ActUntil) EndAct(p); }
            switch (Phase)
            {
                case StreetPhase.KickOff:
                    if (PhaseTicks >= Hz) { Phase = StreetPhase.Play; PhaseTicks = 0; }
                    break;
                case StreetPhase.Play:
                    for (int s = 0; s < 2; s++) if (_human[s]) HumanSide(s);
                    foreach (var p in Players) if (p.Id != Controlled[p.Side]) Think(p); else Assist(p);
                    Meter(); Clock();
                    break;
                case StreetPhase.Goal:
                    foreach (var p in Players) Celebrate(p);
                    if (PhaseTicks >= 150) { if (Golden) Finish(Score[0] > Score[1] ? 0 : 1); else SetKickOff(); }
                    break;
            }
            _prev[0] = side0.Held; _prev[1] = side1.Held;
            if (Phase == StreetPhase.KickOff) return;
            foreach (var p in Players) MovePlayer(p);
            Separate();
            if (Phase == StreetPhase.Play) Duels();
            FirePending();
            MoveBall();
        }

        void Clock()
        {
            ClockTicks--;
            if (!Golden && !_lastMinuteTold && ClockTicks == 60 * Hz) { _lastMinuteTold = true; Say(StreetEventType.LastMinute, -1, -1); }
            if (ClockTicks > 0) return;
            // A shot already on its way is allowed to finish.
            if (Owner < 0 && _kickWasShot && Tick - _kickTick < Hz) { ClockTicks = 1; return; }
            if (Score[0] != Score[1]) { Finish(Score[0] > Score[1] ? 0 : 1); return; }
            if (!Golden) { Golden = true; ClockTicks = T.GoldenSeconds * Hz; Say(StreetEventType.GoldenGoal, -1, -1); return; }
            // Nobody scored the golden goal: the meter decides.
            Finish(Haiba > 0f ? 0 : Haiba < 0f ? 1 : 2);
        }

        void Finish(int winner) { Winner = winner; Phase = StreetPhase.Over; PhaseTicks = 0; Say(StreetEventType.FullTime, winner, -1); }

        void Celebrate(StreetPlayer p)
        {
            int side = Scorer < 0 ? 0 : Players[Scorer].Side;
            if (p.Id == Scorer) { p.Move = (new Vec3(Dir(side) * (HalfLength - 4f), 0f, p.Pos.Z >= 0 ? HalfWidth - 1.5f : 1.5f - HalfWidth) - p.Pos).Flat; if (p.Move.LengthSq > 1f) p.Move = p.Move.Normalized; else p.Move = Vec3.Zero; }
            else if (p.Side == side && !p.Keeper && Scorer >= 0) { var d = (Players[Scorer].Pos - p.Pos).Flat; if (d.Length > 1.8f) p.Move = d.Normalized; }
        }

        // ------------------------------------------------------------------ the human's hands
        void HumanSide(int s)
        {
            var held = _in[s].Held; var press = held & ~_prev[s]; var release = _prev[s] & ~held;
            var stick = _in[s].Move;
            if ((press & StreetButtons.Ignite) != 0) Ignite(s);
            AutoSwitch(s, (press & StreetButtons.Switch) != 0);
            var p = Players[Controlled[s]];
            p.Move = stick; p.Sprint = (held & StreetButtons.Sprint) != 0;
            bool mine = Owner == p.Id && _pendTick < 0;

            if ((held & StreetButtons.Shoot) != 0 && ((press & StreetButtons.Shoot) != 0 || _charge[s] > 0)) _charge[s]++;
            bool shoot = (release & StreetButtons.Shoot) != 0 && _charge[s] > 0;
            float power = Math.Min(1f, _charge[s] / (float)T.ShotChargeTicks);
            if (shoot || (held & StreetButtons.Shoot) == 0) _charge[s] = 0;
            bool pass = (press & StreetButtons.Pass) != 0;
            // A press a little before the ball arrives is kept and played first time.
            if ((pass || shoot) && !mine) { _bufferTick[s] = Tick; _bufferShot[s] = shoot; _bufferPower[s] = power; }
            if (mine && Free(p))
            {
                if (!pass && !shoot && Tick - _bufferTick[s] <= T.BufferTicks) { shoot = _bufferShot[s]; pass = !shoot; power = _bufferPower[s]; }
                if (shoot) { _bufferTick[s] = -1000; HumanShot(p, stick, power); }
                else if (pass) { _bufferTick[s] = -1000; HumanPass(p, stick); }
                else if ((press & StreetButtons.Skill) != 0) StartSkill(p, stick);
            }
            else if (Owner != p.Id && (press & StreetButtons.Skill) != 0) StartTackle(p);
        }

        void AutoSwitch(int s, bool asked)
        {
            if (_switchLock[s] > 0) _switchLock[s]--;
            int now = Controlled[s];
            if (Owner >= 0 && Players[Owner].Side == s && !Players[Owner].Keeper) { Controlled[s] = Owner; return; }
            if (PassTo >= 0 && Players[PassTo].Side == s) { Controlled[s] = PassTo; return; }
            int best = -1; float bd = float.MaxValue;
            for (int i = s * PerSide + 1; i < (s + 1) * PerSide; i++)
            {
                if (asked && i == now) continue;
                var p = Players[i];
                // Prefer a player on the goal side of the ball: one who has been passed has to turn first.
                float d = Vec3.Distance(p.Pos, LooseSpot(p)) + ((p.Pos.X - Ball.Pos.X) * Dir(s) > 0.5f ? 1.5f : 0f);
                if (d < bd) { bd = d; best = i; }
            }
            if (asked) { Controlled[s] = best; _switchLock[s] = 60; return; }
            if (_switchLock[s] > 0 || best == now) return;
            if (Players[now].Act == StreetAct.Tackle) return;
            float mine = Vec3.Distance(Players[now].Pos, LooseSpot(Players[now]));
            if ((Players[now].Pos.X - Ball.Pos.X) * Dir(s) > 0.5f) mine += 1.5f;
            if (mine > bd + T.SwitchLead) { Controlled[s] = best; _switchLock[s] = 40; }
        }

        Vec3 LooseSpot(StreetPlayer p) => Owner >= 0 ? Ball.Pos.Flat : Meet(p);

        /// The receiver runs onto the pass by himself; the stick bends his run but cannot make him miss it.
        void Assist(StreetPlayer p)
        {
            if (Owner >= 0 || p.Id != PassTo) return;
            var d = (Meet(p) - p.Pos).Flat;
            var run = d.Length > 0.35f ? d.Normalized : d * 1.5f;
            p.Move = (run * 0.8f + p.Move * 0.2f); if (p.Move.LengthSq > 1f) p.Move = p.Move.Normalized;
            p.Sprint |= d.Length > 2f;
        }

        void HumanShot(StreetPlayer p, Vec3 stick, float power)
        {
            // Up and down on the stick choose the corner; with the stick alone toward goal the shot goes where he faces.
            float hw = T.GoalWidth * 0.5f - 0.35f, z;
            if (Math.Abs(stick.Z) > 0.25f) z = Math.Sign(stick.Z) * hw * Math.Min(1f, Math.Abs(stick.Z) * 1.3f);
            else z = KeeperGap(p.Side) * hw * 0.8f;
            Shoot(p, z, power, 0.12f);
        }

        /// Which half of the goal the keeper leaves more open: -1 or 1.
        float KeeperGap(int side) => Players[(1 - side) * PerSide].Pos.Z > 0f ? -1f : 1f;

        void HumanPass(StreetPlayer p, Vec3 stick)
        {
            var dir = stick.LengthSq > 0.04f ? stick.Normalized : p.Forward;
            int best = -1; float bestScore = 0.62f; bool wall = false; Vec3 bounce = Vec3.Zero;      // radians off the aim, plus a little per metre
            foreach (var m in Players)
            {
                if (m.Side != p.Side || m.Id == p.Id) continue;
                var to = Lead(p, m) - Ball.Pos.Flat; float d = to.Length;
                if (d < 1.2f) continue;
                float a = Angle(dir, to) + d * 0.006f + (m.Keeper ? 0.35f : 0f);
                if (a < bestScore) { bestScore = a; best = m.Id; wall = false; }
                if (m.Keeper) continue;
                for (int w = 0; w < 3; w++)
                {
                    if (!Bank(Ball.Pos.Flat, Lead(p, m), w, p.Side, out var b)) continue;
                    // The wall must be meant: the stick has to point at the bounce better than at the man.
                    float aw = Angle(dir, b - Ball.Pos.Flat) + 0.16f + d * 0.006f;
                    if (aw < bestScore) { bestScore = aw; best = m.Id; wall = true; bounce = b; }
                }
            }
            // Nobody that way: the man least far off the aim, so a pass always looks for a yellow shirt; else a short push into space.
            if (best < 0)
                foreach (var m in Players)
                {
                    if (m.Side != p.Side || m.Id == p.Id) continue;
                    float a = Angle(dir, Lead(p, m) - Ball.Pos.Flat) + (m.Keeper ? 0.6f : 0f);
                    if (a < (best < 0 ? 1.7f : bestScore)) { bestScore = a; best = m.Id; }
                }
            if (best >= 0) Pass(p, best, wall, bounce);
            else StartKick(p, dir * 8f, -1, false);
        }

        static float Angle(Vec3 a, Vec3 b)
        {
            float d = Vec3.Dot(a.Normalized, b.Normalized);
            return MathF.Acos(Math.Max(-1f, Math.Min(1f, d)));
        }

        // ------------------------------------------------------------------ kicks
        Vec3 Lead(StreetPlayer from, StreetPlayer to)
        {
            float t = Vec3.Distance(from.Pos, to.Pos) / 14f;
            return Inside(to.Pos + to.Vel * (t * 0.7f), 0.7f);
        }

        Vec3 Inside(Vec3 p, float margin) => new Vec3(Clamp(p.X, margin - HalfLength, HalfLength - margin), 0f, Clamp(p.Z, margin - HalfWidth, HalfWidth - margin));
        static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;

        /// The point on a wall (0, 1: the sides; 2: the end being attacked) that sends the ball on to `to`.
        bool Bank(Vec3 from, Vec3 to, int wall, int side, out Vec3 bounce)
        {
            float r = Ball.Radius, e = T.WallRestitution;
            bounce = Vec3.Zero;
            if (wall < 2)
            {
                float w = (wall == 0 ? 1f : -1f) * (HalfWidth - r), a = Math.Abs(w - from.Z), b = Math.Abs(w - to.Z) / e;
                if (a < 0.6f) return false;
                bounce = new Vec3(from.X + (to.X - from.X) * a / (a + b), 0f, w);
                return Math.Abs(bounce.X) < HalfLength - 0.6f;
            }
            {
                float w = Dir(side) * (HalfLength - r), a = Math.Abs(w - from.X), b = Math.Abs(w - to.X) / e;
                if (a < 0.6f) return false;
                bounce = new Vec3(w, 0f, from.Z + (to.Z - from.Z) * a / (a + b));
                return Math.Abs(bounce.Z) > T.GoalWidth * 0.5f + 0.4f && Math.Abs(bounce.Z) < HalfWidth - 0.6f;
            }
        }

        void Pass(StreetPlayer p, int to, bool wall, Vec3 bounce)
        {
            var ball = Ball.Pos.Flat; var target = Lead(p, Players[to]);
            float d = wall ? Vec3.Distance(ball, bounce) + Vec3.Distance(bounce, target) / T.WallRestitution : Vec3.Distance(ball, target);
            float speed = Clamp(11f + 0.5f * d, 12f, 20f);
            StartKick(p, ((wall ? bounce : target) - ball).Flat.Normalized * speed, to, false);
        }

        void Shoot(StreetPlayer p, float z, float power, float error)
        {
            var ball = Ball.Pos; float gx = Dir(p.Side) * HalfLength, dist = Math.Abs(gx - ball.X);
            float pressure = Clamp(1.6f - NearestRival(p.Pos, p.Side, out _), 0f, 1f);
            float miss = error * (0.5f + dist / 14f + pressure * 0.6f + (power > 0.97f ? 0.5f : 0f));
            z += _rng.Range(-miss, miss);
            float y = Clamp(0.35f + power * 1.35f + _rng.Range(-miss, miss) * 0.6f, 0.15f, 3f);
            float speed = 17f + 9f * power;
            bool one = Tick - _gainTick <= T.OneTouchTicks && _fromMate >= 0;
            if (one) speed += 1.5f;
            StartKick(p, AimAt(ball, new Vec3(gx, y, z), speed), -1, true);
        }

        /// The launch velocity of the given speed that passes through `at`, solved against the real ball.
        Vec3 AimAt(Vec3 from, Vec3 at, float speed)
        {
            var aim = at; Vec3 v = Vec3.Zero;
            for (int k = 0; k < 4; k++)
            {
                v = (aim - from).Normalized * speed;
                if (!FlyTo(from, v, at.X, out float y, out float z, out _)) break;
                aim.Y += at.Y - y; aim.Z += at.Z - z;
            }
            return v;
        }

        /// Where a ball crosses the plane x, ignoring walls and players.
        bool FlyTo(Vec3 p, Vec3 v, float x, out float y, out float z, out float time)
        {
            const float dt = 1f / 120f; float s = Math.Sign(x - p.X); y = p.Y; z = p.Z; time = 0f;
            for (int i = 0; i < 240; i++)
            {
                if ((x - p.X) * s <= 0f) { y = p.Y; z = p.Z; time = i * dt; return true; }
                bool up = p.Y > Ball.Radius + 1e-3f || v.Y > 0.01f;
                var a = Ball.Acceleration(v, Vec3.Zero, up); if (!up) a.Y = 0f;
                v += a * dt; p += v * dt;
                if (p.Y < Ball.Radius) { p.Y = Ball.Radius; v.Y = v.Y < -0.4f ? -v.Y * 0.6f : 0f; }
            }
            return false;
        }

        bool Free(StreetPlayer p) => p.Act == StreetAct.None || p.Act == StreetAct.Pass || p.Act == StreetAct.Shoot || p.Act == StreetAct.Celebrate || p.Act == StreetAct.Catch;

        void StartKick(StreetPlayer p, Vec3 vel, int to, bool shot)
        {
            if (_pendTick >= 0) return;
            _pendOne = Tick - _gainTick <= T.OneTouchTicks && _fromMate >= 0;
            int delay = _pendOne ? 1 : shot ? T.ShotDelay : T.PassDelay;
            _pendTick = Tick + delay; _pendVel = vel; _pendTo = to; _pendShot = shot;
            Begin(p, shot ? StreetAct.Shoot : StreetAct.Pass, delay + (shot ? 22 : 13), vel.Flat.Normalized); p.ActHit = _pendTick;
            p.Heading = MathF.Atan2(vel.Z, vel.X);
        }

        void FirePending()
        {
            if (_pendTick < 0 || Tick < _pendTick) return;
            _pendTick = -1;
            if (Owner < 0) return;
            var p = Players[Owner];
            if (p.Act != StreetAct.Pass && p.Act != StreetAct.Shoot) return;
            Owner = -1; LastTouch = p.Id; _lastKicker = p.Id; _kickTick = Tick; _kickWasShot = _pendShot; _kickOneTouch = _pendOne; _wallHit = false;
            PassTo = _pendTo;
            Ball.Kick(_pendVel, Vec3.Zero, _rng);
            if (_pendShot || _pendTo < 0) ReadShot();
            Say(_pendShot ? StreetEventType.Shot : StreetEventType.Kick, p.Side, p.Id, _pendVel.Length);
        }

        void ReadShot()
        {
            _readTick = -1;
            if (Math.Abs(Ball.Vel.X) < 4f) return;
            int side = Ball.Vel.X > 0f ? 1 : 0;               // the side defending the goal it flies at
            var k = Players[side * PerSide];
            if (!FlyTo(Ball.Pos, Ball.Vel, k.Pos.X, out _crossY, out _crossZ, out _)) return;
            if (!FlyTo(Ball.Pos, Ball.Vel, GoalOf(side).X, out float y, out float z, out _)) return;
            _onTarget = Math.Abs(z) < T.GoalWidth * 0.5f + 0.5f && y < T.GoalHeight + 0.4f;
            _readTick = Tick; k.Guess = _rng.Range(-T.KeeperError, T.KeeperError);
        }

        // ------------------------------------------------------------------ the duel: dodge against tackle
        void Begin(StreetPlayer p, StreetAct act, int ticks, Vec3 dir) { p.Act = act; p.ActTick = Tick; p.ActUntil = Tick + ticks; p.ActDir = dir; }

        readonly List<(int rival, bool narrow)> _faced = new List<(int, bool)>();
        void StartSkill(StreetPlayer p, Vec3 stick)
        {
            if (Tick < p.SkillReady || Owner != p.Id || _pendTick >= 0) return;
            var dir = stick.LengthSq > 0.04f ? stick.Normalized : p.Forward;
            Begin(p, StreetAct.Skill, T.SkillTicks, dir);
            p.SkillReady = Tick + T.SkillCooldown;
            _faced.Clear();
            foreach (var q in Players)
            {
                if (q.Side == p.Side || q.Keeper) continue;
                var to = (q.Pos - p.Pos).Flat;
                if (to.Length < 2.6f && Vec3.Dot(to.Normalized, dir) > 0.45f) _faced.Add((q.Id, Angle(to, dir) < 0.24f));
            }
            Say(StreetEventType.SkillStart, p.Side, p.Id);
        }

        void StartTackle(StreetPlayer p)
        {
            if (p.Act != StreetAct.None) return;
            var to = (Ball.Pos - p.Pos).Flat;
            Begin(p, StreetAct.Tackle, T.TackleTicks, to.Length < 2.8f ? to.Normalized : p.Move.LengthSq > 0.04f ? p.Move.Normalized : p.Forward);
            p.TackleFooled = false;
        }

        void EndAct(StreetPlayer p)
        {
            var was = p.Act; p.Act = StreetAct.None;
            if (was == StreetAct.Tackle)
            {
                Begin(p, StreetAct.Stumble, p.TackleFooled ? T.StumbleTicks + 10 : T.StumbleTicks, p.ActDir);
                Say(StreetEventType.TackleMissed, p.Side, p.Id);
            }
            else if (was == StreetAct.Skill && Owner == p.Id && Phase == StreetPhase.Play)
                foreach (var (rival, narrow) in _faced)
                    if (Vec3.Dot((Players[rival].Pos - p.Pos).Flat, p.ActDir) < 0f)
                        Bold(p, narrow ? StreetEventType.Nutmeg : StreetEventType.Beaten, narrow ? T.HNutmeg : T.HBeaten);
        }

        void Duels()
        {
            if (Owner < 0) return;
            var c = Players[Owner];
            bool immune = c.Act == StreetAct.Skill && Tick - c.ActTick < T.SkillImmune;
            bool exposed = Tick < c.SkillReady && !immune && Tick - (c.SkillReady - T.SkillCooldown) < T.SkillTicks + T.SkillExposed;
            foreach (var d in Players)
            {
                if (d.Side == c.Side || c.Keeper || Tick < _safeUntil) continue;
                float r = Vec3.Distance(d.Pos, Ball.Pos.Flat);
                if (d.Act == StreetAct.Tackle)
                {
                    if (r > (exposed ? T.ExposedReach : T.TackleReach)) continue;
                    if (immune)
                    {
                        if (!d.TackleFooled) { d.TackleFooled = true; Give(c.Side, T.HFooled); }
                        continue;
                    }
                    WinBall(d, c); Bold(d, StreetEventType.TackleWon, T.HTackle);
                    return;
                }
                // Running the ball into a man who is set simply gives it to him.
                bool blocks = d.Act == StreetAct.None && !immune && r < (d.Keeper ? 0.95f : 0.36f);
                d.StealTicks = blocks ? d.StealTicks + 1 : 0;
                if (d.StealTicks >= (d.Keeper ? 3 : 30)) { WinBall(d, c); if (d.Keeper) Catch(d); return; }
            }
        }

        int _safeUntil;
        void WinBall(StreetPlayer d, StreetPlayer from)
        {
            _pendTick = -1; d.StealTicks = 0; d.Act = StreetAct.None;
            Begin(from, StreetAct.Stumble, 22, from.Forward);
            Take(d.Id, false); _safeUntil = Tick + T.SafeTicks;       // a breath for the man who won it: no ping-pong
        }

        // ------------------------------------------------------------------ haiba
        /// A bold move that came off: the meter moves, less each time the same move is repeated quickly.
        void Bold(StreetPlayer p, StreetEventType what, float gain)
        {
            int key = p.Side * 100 + (int)what;
            int run = _lastBold.TryGetValue(key, out int last) && Tick - last < T.RepeatTicks ? _boldRun[key] + 1 : 0;
            _lastBold[key] = Tick; _boldRun[key] = run;
            gain *= 1f / (1 << Math.Min(run, 3));
            Give(p.Side, gain);
            Say(what, p.Side, p.Id, gain);
        }

        void Give(int side, float amount)
        {
            if (LitSide >= 0 || Phase == StreetPhase.Over) return;
            Haiba = Clamp(Haiba + Dir(side) * amount, -1f, 1f);
            if (ReadySide >= 0 && Haiba * Dir(ReadySide) < 0.8f) ReadySide = -1;       // the other side pulled it back in time
            int full = Haiba >= 1f ? 0 : Haiba <= -1f ? 1 : -1;
            if (full >= 0 && ReadySide != full) { ReadySide = full; _readyTick = Tick; Say(StreetEventType.HaibaReady, full, -1); }
        }
        int _readyTick;

        void Ignite(int side)
        {
            if (ReadySide != side || LitSide >= 0 || Phase != StreetPhase.Play) return;
            LitSide = side; LitTicks = T.IgniteTicks; ReadySide = -1;
            Say(StreetEventType.Ignite, side, Controlled[side]);
        }

        void Meter()
        {
            if (LitSide >= 0)
            {
                if (--LitTicks > 0) return;
                int was = LitSide; LitSide = -1; Haiba = 0f; Say(StreetEventType.IgniteEnd, was, -1);
                return;
            }
            for (int s = 0; s < 2; s++) if (!_human[s] && ReadySide == s && Tick - _readyTick > 60 && Owner >= 0 && Players[Owner].Side == s && Ball.Pos.X * Dir(s) > 0f) Ignite(s);
            if (Owner < 0) return;
            var p = Players[Owner]; int side = p.Side;
            // Sitting on the ball in one's own half, and running from a duel nobody forced, both cost haiba.
            _wasteTicks = Ball.Pos.X * Dir(side) < 0f && !p.Keeper ? _wasteTicks + 1 : 0;
            if (_wasteTicks > T.WasteAfterTicks) Give(1 - side, T.HWastePerSecond * Dt);
            if (!p.Keeper && p.Vel.X * Dir(side) < -3f && NearestRival(p.Pos, side, out _) > 3f) Give(1 - side, T.HRetreatPerSecond * Dt);
        }

        // ------------------------------------------------------------------ bodies
        float NearestRival(Vec3 at, int side, out int who)
        {
            float best = float.MaxValue; who = -1;
            foreach (var q in Players) if (q.Side != side) { float d = Vec3.Distance(q.Pos, at); if (d < best) { best = d; who = q.Id; } }
            return best;
        }

        void MovePlayer(StreetPlayer p)
        {
            Vec3 want; float grip = 1f;
            switch (p.Act)
            {
                case StreetAct.Skill: want = p.ActDir * T.SkillSpeed; grip = 3f; break;
                case StreetAct.Tackle: want = p.ActDir * T.TackleSpeed; grip = 3f; break;
                case StreetAct.Stumble: want = Vec3.Zero; grip = 0.5f; break;
                case StreetAct.Dive: want = p.ActDir * (Tick - p.ActTick < 26 ? T.KeeperDive : 0f); grip = 1.5f; break;
                case StreetAct.Catch: want = Vec3.Zero; break;
                case StreetAct.Shoot: want = p.Move * (T.Run * 0.45f); break;
                case StreetAct.Pass: want = p.Move * (T.Run * 0.85f); break;
                default:
                    want = p.Move * ((p.Sprint ? T.SprintSpeed : T.Run) * (Owner == p.Id ? T.WithBall : 1f) * (p.Keeper ? 1f : Ai[p.Side].Pace)); break;
            }
            var dv = want - p.Vel; float max = (Vec3.Dot(want, p.Vel) < 0f || want.LengthSq < 0.01f ? T.Brake : T.Accel) * grip * Dt;
            p.Vel = dv.Length <= max ? want : p.Vel + dv.Normalized * max;
            p.Pos += p.Vel * Dt;
            float m = 0.4f;
            p.Pos = new Vec3(Clamp(p.Pos.X, m - HalfLength, HalfLength - m), 0f, Clamp(p.Pos.Z, m - HalfWidth, HalfWidth - m));

            // Facing: where he runs; off the ball at low speed, the ball. A keeper always watches it.
            if (p.Act == StreetAct.Pass || p.Act == StreetAct.Shoot || p.Act == StreetAct.Stumble) return;
            Vec3 look = p.Act == StreetAct.Dive || p.Keeper && Owner != p.Id ? Ball.Pos - p.Pos : p.Act != StreetAct.None ? p.ActDir
                      : p.Move.LengthSq > 0.03f && (Owner == p.Id || p.Vel.Length > 2.2f) ? p.Move : Owner == p.Id ? p.Forward : Ball.Pos - p.Pos;
            if (look.Flat.LengthSq < 1e-4f) return;
            float to = MathF.Atan2(look.Z, look.X), d = Wrap(to - p.Heading), step = T.TurnRate * Dt;
            p.Heading = Wrap(p.Heading + Clamp(d, -step, step));
        }

        static float Wrap(float a) { while (a > MathF.PI) a -= 2f * MathF.PI; while (a < -MathF.PI) a += 2f * MathF.PI; return a; }

        void Separate()
        {
            for (int i = 0; i < Count; i++)
                for (int j = i + 1; j < Count; j++)
                {
                    var a = Players[i]; var b = Players[j];
                    if (a.Act == StreetAct.Skill || b.Act == StreetAct.Skill) continue;      // a dodge slips past
                    var d = (b.Pos - a.Pos).Flat; float l = d.Length;
                    if (l >= 0.7f) continue;
                    var n = l > 1e-3f ? d / l : new Vec3(0f, 0f, 1f);
                    float push = (0.7f - l) * 0.5f;
                    a.Pos = Inside(a.Pos - n * push, 0.4f); b.Pos = Inside(b.Pos + n * push, 0.4f);
                }
        }

        // ------------------------------------------------------------------ the ball
        void Take(int who, bool caught)
        {
            var p = Players[who];
            Owner = who; _gainTick = Tick; LastTouch = who; _readTick = -1; PassTo = -1;
            if (_possSide != p.Side) { _possSide = p.Side; _wasteTicks = 0; }
            if (caught) Catch(p);
        }

        void Catch(StreetPlayer p) { Begin(p, StreetAct.Catch, 40, p.Forward); _holdUntil = Tick + 48; Say(StreetEventType.Catch, p.Side, p.Id); }

        void MoveBall()
        {
            if (Owner >= 0) { Carry(Players[Owner]); return; }
            for (int s = 0; s < 2; s++)
            {
                var v = Ball.Vel; Vec3 from = Ball.Pos;
                var c = Ball.Step(Dt * 0.5f);
                if (c == BallContact.Woodwork) { Say(StreetEventType.Post, -1, -1, Ball.LastContactSpeed); ReadShot(); }
                Walls(from);
                if (Phase == StreetPhase.Play)
                {
                    if (Math.Abs(Ball.Pos.X) > HalfLength + Ball.Radius) { Goal(Ball.Pos.X > 0f ? 0 : 1); return; }
                    if (Touches()) return;
                }
            }
        }

        void Walls(Vec3 from)
        {
            float r = Ball.Radius, lx = HalfLength - r, lz = HalfWidth - r; var p = Ball.Pos; var v = Ball.Vel; float hit = 0f;
            if (Math.Abs(p.Z) > lz && Math.Abs(p.X) <= HalfLength) { float s = Math.Sign(p.Z); p.Z = s * lz; if (v.Z * s > 0f) { hit = v.Z * s; v.Z *= -T.WallRestitution; v.X *= T.WallGrip; } }
            bool mouth = Math.Abs(p.Z) < T.GoalWidth * 0.5f && p.Y < T.GoalHeight;
            if (Math.Abs(p.X) > lx && !mouth)
            {
                float s = Math.Sign(p.X); p.X = s * lx;
                if (v.X * s > 0f) { hit = Math.Max(hit, v.X * s); v.X *= -T.WallRestitution; v.Z *= T.WallGrip; }
            }
            if (p.Y > T.RoofNet) { p.Y = T.RoofNet; if (v.Y > 0f) v.Y *= -0.2f; }
            Ball.Pos = p; Ball.Vel = v;
            if (hit <= 0f) return;
            _wallHit = true; ReadShot();
            if (hit > 1.5f) Say(StreetEventType.WallBounce, -1, -1, hit);
        }

        void Goal(int side)
        {
            int worth = LitSide >= 0 ? 2 : 1;
            Score[side] += worth;
            Scorer = _lastKicker >= 0 && Players[_lastKicker].Side == side ? _lastKicker : -1;
            Give(side, _kickOneTouch && Scorer >= 0 ? T.HOneTouchGoal : T.HGoal);
            Phase = StreetPhase.Goal; PhaseTicks = 0; _kickOffSide = 1 - side; PassTo = -1; _pendTick = -1;
            Say(StreetEventType.Goal, side, Scorer, worth);
            foreach (var p in Players) if (p.Side == side && !p.Keeper) p.Act = StreetAct.None;
        }

        /// Whoever the loose ball reaches first: a keeper's save, a block, or a clean first touch.
        bool Touches()
        {
            int best = -1; float bd = float.MaxValue; float speed = Ball.Vel.Length;
            foreach (var p in Players)
            {
                if (p.Act == StreetAct.Stumble || p.Id == _lastKicker && Tick - _kickTick < 14) continue;
                var d = (Ball.Pos - p.Pos).Flat; float l = d.Length;
                if (p.Keeper)
                {
                    if (Save(p, d)) return true;
                    if (l < 0.75f && Ball.Pos.Y < 2f && speed < 16f && l < bd) { best = p.Id; bd = l; }
                    continue;
                }
                float reach = p.Id == PassTo ? 0.95f : _kickWasShot && speed > 14f ? 0.38f : p.Act == StreetAct.Tackle ? 0.95f : speed > 9f ? 0.52f : 0.68f;
                if (l < reach && Ball.Pos.Y < 1.25f && l < bd) { best = p.Id; bd = l; }
            }
            if (best < 0) return false;
            var who = Players[best];
            if (_kickWasShot && speed > 14f && !who.Keeper)
            {
                // A shot is too hard to be killed: it comes off the body.
                var n = (Ball.Pos - who.Pos).Flat.Normalized;
                Ball.Vel = n * (speed * 0.32f) + new Vec3(0f, 2.2f, _rng.Range(-2f, 2f)); Ball.Pos += n * 0.1f;
                LastTouch = best; _lastKicker = best; _kickTick = Tick - 8; _kickWasShot = false; PassTo = -1; ReadShot();
                Say(StreetEventType.Kick, who.Side, best, speed * 0.3f);
                return false;
            }
            bool mate = _lastKicker >= 0 && Players[_lastKicker].Side == who.Side && !_kickWasShot;
            bool one = _kickOneTouch, wall = _wallHit;
            _fromMate = mate && _lastKicker != best ? _lastKicker : -1;
            Take(best, who.Keeper);
            Say(StreetEventType.Receive, who.Side, best, speed);
            if (mate && wall && !who.Keeper) Bold(who, StreetEventType.WallPass, T.HWallPass);
            else if (_fromMate >= 0 && one && !who.Keeper) Bold(who, StreetEventType.OneTouch, T.HOneTouch);
            _wallHit = _kickOneTouch = false;
            return true;
        }

        bool Save(StreetPlayer k, Vec3 d)
        {
            float speed = Ball.Vel.Length;
            if (!_onTarget || _readTick < 0 || speed < 7f || Ball.Vel.X * Dir(k.Side) > 0f || Math.Abs(d.X) > 0.42f || Ball.Pos.Y > 2.25f) return false;
            float along = k.Act == StreetAct.Dive ? d.Z * Math.Sign(k.ActDir.Z) : Math.Abs(d.Z);
            bool reached = k.Act == StreetAct.Dive ? along > -0.4f && along < T.KeeperReach : along < 0.6f;
            if (!reached) return false;
            Say(StreetEventType.Save, k.Side, k.Id, speed); Bold(k, StreetEventType.Save, T.HSave);
            if (speed < 20f && along < 0.6f) { Take(k.Id, true); return true; }
            // Pushed away, out and to the side.
            float s = Math.Abs(d.Z) > 0.05f ? Math.Sign(d.Z) : 1f;
            Ball.Vel = new Vec3(Dir(k.Side) * speed * 0.18f, 2.5f, s * (3.5f + speed * 0.16f));
            LastTouch = k.Id; _lastKicker = k.Id; _kickTick = Tick; _kickWasShot = false; _kickOneTouch = false; PassTo = -1; _readTick = -1;
            return true;
        }

        /// At the feet: the ball is nudged ahead stride by stride, further ahead the faster he runs.
        void Carry(StreetPlayer p)
        {
            var from = Ball.Pos; Vec3 at;
            if (p.Keeper && Tick < _holdUntil) { at = p.Pos + p.Forward * 0.35f; at.Y = 1.05f; Ball.Pos += (at - Ball.Pos) * 0.35f; Ball.Vel = Vec3.Zero; return; }
            float v = p.Vel.Length, stride = (Tick - _gainTick) % 26 / 26f;
            float ahead = p.Act == StreetAct.Skill ? 0.75f : 0.42f + v * (0.035f + 0.05f * MathF.Sin(stride * MathF.PI));
            var dir = p.Act == StreetAct.Skill ? p.ActDir : p.Forward;
            at = Inside(p.Pos + dir * ahead, Ball.Radius + 0.02f); at.Y = Ball.Radius;
            var step = (at - from) * 0.42f; float max = (v + 9f) * Dt;
            if (step.Length > max) step = step.Normalized * max;
            Ball.Pos = from + step; Ball.Vel = step / Dt; Ball.Spin = Vec3.Zero;
        }

        /// Where this player can first meet the loose ball, by rolling it forward on the real walls.
        Vec3 Meet(StreetPlayer p)
        {
            RollAhead();
            for (int i = 0; i < _roll.Length; i++)
                if (_rollY[i] < 1.3f && Vec3.Distance(p.Pos, _roll[i]) <= 0.55f + T.SprintSpeed * 0.85f * i * RollDt) return Inside(_roll[i], 0.45f);
            return Inside(_roll[_roll.Length - 1], 0.45f);
        }

        const float RollDt = 0.1f;
        readonly Vec3[] _roll = new Vec3[21]; readonly float[] _rollY = new float[21]; int _rollTick = -1;
        void RollAhead()
        {
            if (_rollTick == Tick) return;
            _rollTick = Tick;
            var p = Ball.Pos; var v = Ball.Vel; float lx = HalfLength - Ball.Radius, lz = HalfWidth - Ball.Radius;
            for (int i = 0; i < _roll.Length; i++)
            {
                _roll[i] = p.Flat; _rollY[i] = p.Y;
                for (int k = 0; k < 6; k++)
                {
                    bool up = p.Y > Ball.Radius + 1e-3f || v.Y > 0.01f; const float dt = RollDt / 6f;
                    var a = Ball.Acceleration(v, Vec3.Zero, up);
                    if (!up) { a.Y = 0f; a -= v.Flat.Normalized * Math.Min(0.6f, v.Flat.Length / dt); }
                    v += a * dt; p += v * dt;
                    if (p.Y < Ball.Radius) { p.Y = Ball.Radius; v.Y = v.Y < -0.4f ? -v.Y * 0.6f : 0f; }
                    if (Math.Abs(p.X) > lx) { p.X = Math.Sign(p.X) * lx; v.X *= -T.WallRestitution; }
                    if (Math.Abs(p.Z) > lz) { p.Z = Math.Sign(p.Z) * lz; v.Z *= -T.WallRestitution; }
                }
            }
        }

        public ulong StateHash()
        {
            var h = StateHasher.Create();
            h.Add(Tick); h.Add((int)Phase); h.Add(ClockTicks); h.Add(Score[0]); h.Add(Score[1]); h.Add(Owner); h.Add(Haiba); h.Add(LitTicks); h.Add(_rng.State);
            foreach (var p in Players) { h.Add(p.Pos); h.Add(p.Vel); h.Add(p.Heading); h.Add((int)p.Act); }
            Ball.Hash(ref h);
            return h.Value;
        }
    }
}
