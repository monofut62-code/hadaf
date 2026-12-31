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
        /// Those on the court: all ten, but for a growing match before the last has come on.
        public StreetPlayer[] Men { get; private set; }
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
        /// How full the shot is (0..1) for the man in a person's hands.
        public float Charge(int hand) => _charge[hand] <= 0 ? 0f : Math.Min(1f, _charge[hand] / (float)T.ShotChargeTicks);

        // Two pairs of hands at most. The first plays side 0; the second side 1 against it, or side 0 beside it (Together).
        /// Which player each pair of hands controls (-1: nobody is there). One person a side: the hand's number is the side's.
        public readonly int[] Controlled = { -1, -1 };
        /// Two people on side 0 against the computer.
        public readonly bool Together;
        readonly bool[] _on = new bool[2];
        public int SideOf(int hand) => Together ? 0 : hand;
        /// Whose hands a man is in, or -1.
        public int HandOf(StreetPlayer p) { for (int h = 0; h < 2; h++) if (_on[h] && Controlled[h] == p.Id) return h; return -1; }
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
        readonly int[] _bufferTick = { -1000, -1000 }; readonly bool[] _bufferShot = new bool[2], _bufferLob = new bool[2]; readonly float[] _bufferPower = new float[2];
        readonly StreetInput[] _in = new StreetInput[2];
        readonly Dictionary<int, int> _lastBold = new Dictionary<int, int>(); readonly Dictionary<int, int> _boldRun = new Dictionary<int, int>();
        int _kickOffSide, _gainTick, _lastKicker = -1, _kickTick = -1000, _fromMate = -1, _holdUntil, _possSide = -1, _wasteTicks;
        bool _kickWasShot, _kickOneTouch, _wallHit, _lastMinuteTold;
        // the kick being wound up
        int _pendTick = -1, _pendTo = -1; Vec3 _pendVel; bool _pendShot, _pendOne;
        // the keepers' reading of the ball in flight
        int _readTick = -1, _crossTick, _shotBy = -1, _shotTick; float _crossZ, _crossY; bool _onTarget, _held;

        public StreetMatch(ulong seed, StreetTuning tuning = null, bool human0 = false, bool human1 = false, bool together = false)
        {
            T = tuning ?? new StreetTuning();
            _rng = new DetRng(seed);
            Ball = new BallModel(T.BallWorld());
            for (int i = 0; i < Count; i++) Players[i] = new StreetPlayer { Id = i, Side = i / PerSide, Keeper = i % PerSide == 0, Off = T.Grow && i % PerSide != 0 && i % PerSide != 4 };
            Men = Array.FindAll(Players, p => !p.Off);
            ClockTicks = T.MatchSeconds * Hz;
            Together = human0 && human1 && together; _on[0] = human0; _on[1] = human1; _human[0] = human0; _human[1] = human1 && !Together;
            Haiba = Clamp(T.StartHaiba, -1f, 1f);
            for (int s = 0; s < 2; s++) if (_human[s]) Ai[s] = StreetSkill.Mate;
            _kickOffSide = _rng.Range(0, 2);
            SetKickOff();
        }

        readonly bool[] _human = new bool[2]; readonly int[] _takenOver = new int[2];
        /// True while a keeper has the ball in his hands.
        public bool Held => _held && Owner >= 0;
        public bool Human(int side) => _human[side];

        void Say(StreetEventType type, int side, int player, float value = 0f) =>
            Events.Add(new StreetEvent { Tick = Tick, Type = type, Side = side, Player = player, Value = value, Pos = Ball.Pos });

        // ------------------------------------------------------------------ kick-off and clock
        static readonly Vec3[] Shape = { new Vec3(-0.94f, 0, 0), new Vec3(-0.55f, 0, 0), new Vec3(-0.30f, 0, -0.55f), new Vec3(-0.30f, 0, 0.55f), new Vec3(-0.12f, 0, 0) };

        // ------------------------------------------------------------------ the match that grows
        static readonly int[] Order = { 1, 3, 2 }; int _played; readonly int[] _joined = new int[2];
        /// How many of a side have come on after the first, 0 to 3, and in how many ticks the next one does (-1: all are there).
        public int Joined(int side) => _joined[side];
        public int NextIn(int side) => !T.Grow || _joined[side] >= Order.Length ? -1 : Math.Max(0, (_joined[side] + 1) * T.GrowEvery * Hz - _played - (Haiba * Dir(side) > T.GrowLead ? T.GrowEarly * Hz : 0));

        /// One against one at first, with the keepers. Another man of each side jumps down from the stands every so often, sooner for the side whose haiba is the greater.
        void Grow()
        {
            if (!T.Grow) return; _played++;
            for (int s = 0; s < 2; s++)
            {
                if (NextIn(s) != 0) continue; var p = Players[s * PerSide + Order[_joined[s]++]]; p.Off = false; Men = Array.FindAll(Players, q => !q.Off);
                p.Pos = new Vec3(-Dir(s) * (2f + _joined[s] * 1.5f), 0f, HalfWidth - 0.7f); p.Vel = new Vec3(0f, 0f, -2.5f); p.Heading = -MathF.PI / 2f; p.Act = StreetAct.None; p.SpotTick = -100; p.In = Tick; Say(StreetEventType.Joins, s, p.Id);
            }
        }

        void SetKickOff()
        {
            Phase = StreetPhase.KickOff; PhaseTicks = 0;
            foreach (var p in Players)
            {
                if (p.Off) { p.Pos = new Vec3(0f, 0f, HalfWidth + 30f + p.Id * 2f); continue; }
                var s = Shape[p.Id % PerSide];
                p.Pos = new Vec3(Dir(p.Side) * s.X * HalfLength, 0f, s.Z * HalfWidth);
                if (p.Id % PerSide == 4) p.Pos = new Vec3(p.Side == _kickOffSide ? -Dir(p.Side) * 0.45f : -Dir(p.Side) * 3.2f, 0f, 0f);
                p.Vel = Vec3.Zero; p.Heading = p.Side == 0 ? 0f : MathF.PI; p.Act = StreetAct.None; p.SkillReady = 0; p.TrickTick = -1000; p.Still = p.SetUntil = 0; p.StealTicks = 0; p.SpotTick = -100; p.RunUntil = 0;
            }
            Ball.Place(new Vec3(0f, Ball.Radius, 0f));
            _pendTick = -1; PassTo = -1; _readTick = -1; _lastKicker = -1; _fromMate = -1; _wasteTicks = 0; _safeUntil = 0; _shotBy = -1;
            _charge[0] = _charge[1] = 0; _bufferTick[0] = _bufferTick[1] = _bufferSkill[0] = _bufferSkill[1] = -1000; _rushUntil[0] = _rushUntil[1] = -1;
            Take(_kickOffSide * PerSide + 4, false);
            for (int h = 0; h < 2; h++) Controlled[h] = !_on[h] ? -1 : Together && h == 1 ? 3 : h * PerSide + 4;
            Say(StreetEventType.KickOff, _kickOffSide, Owner);
        }

        /// What each pair of hands does this tick.
        public void Step(StreetInput hand0, StreetInput hand1)
        {
            Tick++; PhaseTicks++;
            _in[0] = hand0; _in[1] = hand1;
            foreach (var p in Men) { p.Move = Vec3.Zero; p.Sprint = false; if (p.Act != StreetAct.None && Tick >= p.ActUntil) EndAct(p); }
            switch (Phase)
            {
                case StreetPhase.KickOff:
                    if (PhaseTicks >= T.KickOffTicks) { Phase = StreetPhase.Play; PhaseTicks = 0; }
                    break;
                case StreetPhase.Play:
                    for (int h = 0; h < 2; h++) if (_on[h]) { int c = Controlled[h]; Hands(h); if (Controlled[h] != c) _takenOver[h] = Tick + 14; }
                    foreach (var p in Men) if (HandOf(p) < 0) { Think(p); if (p.Id != PassTo) Steer(p); else p.Sway = p.Move; } else { Assist(p); p.Sway = p.Move; }
                    Meter(); Grow(); Clock();
                    break;
                case StreetPhase.Goal:
                    foreach (var p in Men) { Celebrate(p); Steer(p); }
                    // Whoever has seen enough presses, and they kick off.
                    for (int h = 0; h < 2; h++) if (_on[h] && PhaseTicks > T.SkipTicks && (_in[h].Held & ~_prev[h] & (StreetButtons.Pass | StreetButtons.Shoot | StreetButtons.Skill)) != 0) PhaseTicks = T.GoalTicks;
                    if (PhaseTicks >= (Scorer < 0 ? T.OwnGoalTicks : T.GoalTicks)) { if (Golden) Finish(Score[0] > Score[1] ? 0 : 1); else SetKickOff(); }
                    break;
                case StreetPhase.Over:
                    if (Winner < 2) foreach (var p in Men) if (p.Side == Winner && !p.Keeper && p.Act == StreetAct.None && PhaseTicks < 150) { if (p.Id == Hero) Show(p); else Gather(p, Players[Hero]); }
                    break;
            }
            _prev[0] = hand0.Held; _prev[1] = hand1.Held;
            if (Phase == StreetPhase.KickOff) return;
            foreach (var p in Men) MovePlayer(p);
            Separate();
            if (Phase == StreetPhase.Play) Duels();
            FirePending();
            MoveBall();
        }

        void Clock()
        {
            ClockTicks--;
            if (!Golden && !_lastMinuteTold && ClockTicks == T.LastSeconds * Hz) { _lastMinuteTold = true; Say(StreetEventType.LastMinute, -1, -1); }
            if (ClockTicks > 0) return;
            // A shot already on its way is allowed to finish.
            if (Owner < 0 && _kickWasShot && Tick - _kickTick < Hz) { ClockTicks = 1; return; }
            if (Score[0] != Score[1]) { Finish(Score[0] > Score[1] ? 0 : 1); return; }
            if (!Golden) { Golden = true; ClockTicks = T.GoldenSeconds * Hz; Say(StreetEventType.GoldenGoal, -1, -1); return; }
            // Nobody scored the golden goal: the meter decides.
            Finish(Haiba > 0f ? 0 : Haiba < 0f ? 1 : 2);
        }

        void Finish(int winner) { Winner = winner; Phase = StreetPhase.Over; PhaseTicks = 0; Say(StreetEventType.FullTime, winner, -1); }

        /// How the scorer celebrates: 0 a slide on his knees, 1 arms folded and a cold stare, 2 a leap with a turn, 3 a somersault, 4 a dance, 5 a hand to the ear.
        public int Party { get; private set; }
        public const int Parties = 6;

        /// The scorer runs to the near side, where he is seen, and does his piece; his side comes to him; the others stand about.
        void Celebrate(StreetPlayer p)
        {
            if (Scorer < 0 || p.Act != StreetAct.None) return;
            var s = Players[Scorer];
            if (p.Id == Scorer)
            {
                float l = Show(p);
                if (PhaseTicks >= T.PartyTicks || l < 0.8f && PhaseTicks > 12) { Begin(p, StreetAct.Celebrate, T.GoalTicks, Party == 0 && p.Vel.Length > 2f ? p.Vel.Flat.Normalized : new Vec3(0f, 0f, -1f)); p.Kind = Party; }
            }
            else if (p.Side == s.Side && !p.Keeper)
            {
                float l = Gather(p, s); int n = p.Id % PerSide;
                if (s.Act == StreetAct.Celebrate && l < 0.7f) { Begin(p, StreetAct.Celebrate, T.GoalTicks, ((s.Pos - p.Pos).Flat.Normalized * 0.7f + new Vec3(0f, 0f, -1f)).Normalized); p.Kind = Parties + (n + Party) % 3; }
            }
        }

        /// The man the winners gather round at the end: whoever scored last, if he is one of theirs.
        public int Hero => Winner < 0 || Winner > 1 ? -1 : Scorer >= 0 && Players[Scorer].Side == Winner && Scorer % PerSide != 0 ? Scorer : Winner * PerSide + 4;

        /// He runs to the near side, where he is seen; returns how far he still has to go.
        float Show(StreetPlayer p)
        {
            var d = (new Vec3(Clamp(p.Pos.X, 7f - HalfLength, HalfLength - 7f) + p.Forward.X * 0.5f, 0f, 3.2f - HalfWidth) - p.Pos).Flat; float l = d.Length;
            p.Move = l > 0.6f ? d / l : Vec3.Zero; p.Sprint = l > 2f; return l;
        }

        /// The others come round him in a half circle, open to the camera.
        float Gather(StreetPlayer p, StreetPlayer hero)
        {
            int n = 0; for (int i = p.Side * PerSide + 1; i < p.Id; i++) if (i != hero.Id && !Players[i].Off) n++;
            float a = MathF.PI * (0.12f + 0.38f * n); var d = (Inside(hero.Pos + new Vec3(MathF.Cos(a), 0f, MathF.Sin(a)) * 2.3f, 0.6f) - p.Pos).Flat; float l = d.Length;
            p.Move = l > 1f ? d / l : l > 0.2f ? d : Vec3.Zero; p.Sprint = l > 3f; return l;
        }

        // ------------------------------------------------------------------ the human's hands
        void Hands(int h)
        {
            int s = SideOf(h);
            var held = _in[h].Held; var press = held & ~_prev[h]; var release = _prev[h] & ~held;
            var stick = _in[h].Move;
            // Held already when the meter fills, it counts too.
            if ((held & StreetButtons.Ignite) != 0) Ignite(s);
            AutoSwitch(h, (press & StreetButtons.Switch) != 0);
            var p = Players[Controlled[h]];
            p.Move = stick; p.Sprint = (held & StreetButtons.Sprint) != 0;
            bool mine = Owner == p.Id && _pendTick < 0, ours = Owner >= 0 ? Players[Owner].Side == s : PassTo >= 0 && Players[PassTo].Side == s;
            // Without the ball the lifted pass calls the keeper out: as long as it is held, and a moment for a tap.
            if (!ours && (held & StreetButtons.Lob) != 0) _rushUntil[s] = Math.Max(_rushUntil[s], Tick + ((press & StreetButtons.Lob) != 0 ? 36 : 6));
            if (ours) _rushUntil[s] = -1;
            // While they have it or nobody does, the pass button held with the stick at rest sends him at the ball; the shot button goes in for it, as the dodge does.
            bool theirs = Owner >= 0 && !ours && !_held;
            if (!ours && !_held && (held & StreetButtons.Pass) != 0 && stick.LengthSq < 0.04f && !p.Keeper)
            {
                var to = (theirs ? Ball.Pos + Players[Owner].Vel * 0.2f - p.Pos : LooseSpot(p) - p.Pos).Flat; p.Move = to.Length > 0.9f || !theirs && to.Length > 0.1f ? to.Normalized : to * 0.6f; p.Sprint |= to.Length > 3f;
            }
            // In his own keeper's hands: he walks a little, slowly, and gives it out where the stick points; left alone he does it himself.
            if (mine && _held)
            {
                p.Sprint = false; p.Move = stick * 0.4f; var off = p.Pos - GoalOf(s); if (off.Length > 5f && Vec3.Dot(off, p.Move) > 0f || Tick < _holdUntil) p.Move = Vec3.Zero;
                if (Tick > _holdUntil + T.HoldTicks) { KeeperThink(p); return; }
            }
            bool ready = mine && Free(p) && (!_held || Tick >= _holdUntil);

            if ((held & StreetButtons.Shoot) != 0 && ((press & StreetButtons.Shoot) != 0 && !theirs || _charge[h] > 0)) _charge[h]++;
            bool shoot = (release & StreetButtons.Shoot) != 0 && _charge[h] > 0;
            float power = Math.Min(1f, _charge[h] / (float)T.ShotChargeTicks);
            if (shoot || (held & StreetButtons.Shoot) == 0) _charge[h] = 0;
            bool lob = (press & StreetButtons.Lob) != 0, pass = lob || (press & StreetButtons.Pass) != 0;
            // A press a little before the ball arrives is kept and played first time.
            // One pressed while the rival has it is not kept: he would give away the ball he has just won.
            if ((pass || shoot) && !ready && (Owner < 0 || ours) && (!lob || ours)) { _bufferTick[h] = Tick; _bufferShot[h] = shoot; _bufferPower[h] = power; _bufferLob[h] = lob; }
            if ((press & StreetButtons.Skill) != 0 && ours) _bufferSkill[h] = Tick;
            if (ready)
            {
                if (!pass && !shoot && Tick - _bufferTick[h] <= T.BufferTicks) { shoot = _bufferShot[h]; pass = !shoot; power = _bufferPower[h]; lob = _bufferLob[h]; }
                if (_held) { if (pass || shoot) { _bufferTick[h] = -1000; KeeperGives(p, stick, lob || shoot); } }
                else if (shoot) { _bufferTick[h] = -1000; HumanShot(p, stick, power); }
                else if (pass) { _bufferTick[h] = -1000; HumanPass(p, stick, lob); }
                else if (Tick - _bufferSkill[h] <= T.SkillBuffer && Tick >= p.SkillReady) { _bufferSkill[h] = -1000; StartSkill(p, stick); }
            }
            else if (!ours && (press & StreetButtons.Skill) != 0 || theirs && (press & StreetButtons.Shoot) != 0) StartTackle(p);
        }

        readonly int[] _rushUntil = { -1, -1 }, _bufferSkill = { -1000, -1000 }, _left = { -1, -1 };
        /// The side's keeper is on his way out to the ball.
        public bool Rushing(int side) => Tick <= _rushUntil[side];

        /// Rolled to a man near by, thrown to one further off, wherever the stick points.
        void KeeperGives(StreetPlayer k, Vec3 stick, bool far)
        {
            var dir = stick.LengthSq > 0.04f ? stick.Normalized : new Vec3(Dir(k.Side), 0f, 0f); int to = -1; float bs = float.MaxValue;
            foreach (var m in Men)
            {
                if (m.Side != k.Side || m.Keeper) continue; var d = (m.Pos - k.Pos).Flat; float s = Angle(dir, d) + (far ? -0.05f : 0.02f) * d.Length; if (s < bs) { bs = s; to = m.Id; }
            }
            k.Act = StreetAct.None; Pass(k, to, false, Vec3.Zero); k.Kind = far || Vec3.Distance(Players[to].Pos, k.Pos) > 10f ? 1 : 0;
        }

        /// Which of the hands on a side a man falls to: whose he is already, else whoever played the ball to him, else whoever is nearer.
        int Taker(int side, int id)
        {
            if (!Together) return side; int h = HandOf(Players[id]); if (h >= 0) return h; if (_lastKicker >= 0 && (h = HandOf(Players[_lastKicker])) >= 0) return h;
            return Vec3.Distance(Players[Controlled[0]].Pos, Players[id].Pos) <= Vec3.Distance(Players[Controlled[1]].Pos, Players[id].Pos) ? 0 : 1;
        }

        void AutoSwitch(int h, bool asked)
        {
            int s = SideOf(h), other = Together ? Controlled[1 - h] : -1;
            if (_held && Owner == s * PerSide) { if (Taker(s, Owner) == h) { Controlled[h] = Owner; return; } if (!asked) return; }
            if (_switchLock[h] > 0) _switchLock[h]--;
            int now = Controlled[h];
            if (Owner >= 0 && Players[Owner].Side == s && !Players[Owner].Keeper) { if (Taker(s, Owner) == h) { Controlled[h] = Owner; return; } if (!asked) return; }
            if (PassTo >= 0 && Players[PassTo].Side == s) { if (Taker(s, PassTo) == h) { Controlled[h] = PassTo; return; } if (!asked) return; }
            int best = -1; float bd = float.MaxValue;
            for (int i = s * PerSide + 1; i < (s + 1) * PerSide; i++)
            {
                if (Players[i].Off || i == other) continue;
                // Asked again at once: neither this one nor the one before, but a third.
                if (asked && (i == now || i == _left[h] && _switchLock[h] > 20)) continue;
                var p = Players[i];
                // Prefer a player on the goal side of the ball: one who has been passed has to turn first.
                float d = Vec3.Distance(p.Pos, LooseSpot(p)) + ((p.Pos.X - Ball.Pos.X) * Dir(s) > 0.5f ? 1.5f : 0f);
                if (d < bd) { bd = d; best = i; }
            }
            if (best < 0) return;                                 // he is alone out there
            if (asked) { _left[h] = now; Controlled[h] = best; _switchLock[h] = 60; return; }
            if (Players[now].Keeper) { Controlled[h] = best; return; }
            if (_switchLock[h] > 0 || best == now) return;
            if (Players[now].Act == StreetAct.Tackle) return;
            float mine = Vec3.Distance(Players[now].Pos, LooseSpot(Players[now]));
            if ((Players[now].Pos.X - Ball.Pos.X) * Dir(s) > 0.5f) mine += 1.5f;
            // While the person is steering he keeps his man, unless that one is out of it altogether: a man changed under a pushed stick runs off the wrong way.
            if (_in[h].Move.LengthSq > 0.04f && !(mine > 9f && mine > bd + 5f)) return;
            if (mine > bd + T.SwitchLead) { Controlled[h] = best; _switchLock[h] = 40; }
        }

        Vec3 LooseSpot(StreetPlayer p) => Owner >= 0 ? Ball.Pos.Flat : Meet(p);

        /// The receiver runs onto the pass by himself; the stick bends his run but cannot make him miss it.
        void Assist(StreetPlayer p)
        {
            if (Owner >= 0 || p.Id != PassTo) return;
            var d = (Meet(p) - p.Pos).Flat;
            var run = d.Length > 0.35f ? d.Normalized : d * 1.5f;
            // The nearer he is to where they meet, the more he goes where he is told.
            float told = p.Move.LengthSq < 0.04f ? 0f : d.Length < 1.2f ? 0.55f : 0.35f; p.Move = run * (1f - told) + p.Move * told; if (p.Move.LengthSq > 1f) p.Move = p.Move.Normalized;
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

        void HumanPass(StreetPlayer p, Vec3 stick, bool lob)
        {
            var dir = stick.LengthSq > 0.04f ? stick.Normalized : p.Forward;
            int best = -1; float bestScore = 0.62f; bool wall = false; Vec3 bounce = Vec3.Zero;      // radians off the aim, plus a little per metre
            foreach (var m in Men)
            {
                if (m.Side != p.Side || m.Id == p.Id) continue;
                var to = Lead(p, m) - Ball.Pos.Flat; float d = to.Length;
                if (d < 1.2f) continue;
                float a = Angle(dir, to) + d * 0.006f + (m.Keeper ? 0.35f : 0f);
                if (a < bestScore) { bestScore = a; best = m.Id; wall = false; }
                if (m.Keeper || lob) continue;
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
                foreach (var m in Men)
                {
                    if (m.Side != p.Side || m.Id == p.Id) continue;
                    float a = Angle(dir, Lead(p, m) - Ball.Pos.Flat) + (m.Keeper ? 0.6f : 0f);
                    if (a < (best < 0 ? 1.35f : bestScore)) { bestScore = a; best = m.Id; }
                }
            if (lob && Vec3.Dot(dir, new Vec3(Dir(p.Side), 0f, 0f)) > 0.5f && CanChip(p)) Chip(p, 0.15f);
            else if (best >= 0 && lob) Lob(p, best);
            else if (best >= 0) Pass(p, best, wall, bounce);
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
            float t = Vec3.Distance(from.Pos, to.Pos) / 17.5f;
            return Inside(to.Pos + to.Vel * (t * 0.8f), 0.7f);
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
            float speed = Clamp(T.PassBase + T.PassPerMetre * d, T.PassLeast, T.PassMost);
            StartKick(p, ((wall ? bounce : target) - ball).Flat.Normalized * speed, to, false);
        }

        /// Over the legs in between and into the space in front of the man: he runs onto it as it comes down.
        void Lob(StreetPlayer p, int to)
        {
            var m = Players[to]; var ball = Ball.Pos.Flat; float t = Clamp(0.72f + 0.035f * Vec3.Distance(ball, m.Pos), 0.8f, 1.25f);
            var at = Inside(m.Pos + m.Vel * (t * 0.6f) + new Vec3(m.Keeper ? 0f : Dir(p.Side) * 1.8f, 0f, 0f), 1.2f); var d = at - ball; float far = d.Length;
            StartKick(p, d.Normalized * (far / t * 1.05f) + new Vec3(0f, 4.9f * t + 0.3f, 0f), to, false); _pendLob = true;
        }

        /// Their keeper has come out, he is not yet on top of the ball, and the goal behind him is near enough: over his head.
        bool CanChip(StreetPlayer p)
        {
            var k = Players[(1 - p.Side) * PerSide]; var goal = GoalOf(1 - p.Side); float d = Vec3.Distance(p.Pos, goal), out0 = Vec3.Distance(k.Pos, goal), near = Vec3.Distance(k.Pos, p.Pos);
            return d < 13f && d > 5f && out0 > 3.2f && out0 < d && near > 2.4f && Math.Abs(p.Pos.Z) < 1.5f + d * 0.7f;
        }

        void Chip(StreetPlayer p, float error)
        {
            var ball = Ball.Pos; float d = Vec3.Distance(p.Pos, GoalOf(1 - p.Side)), miss = error * (0.6f + d / 12f), t = 1.18f + d * 0.008f, y = 0.75f + _rng.Range(-miss, miss) * 1.6f, z = -Math.Sign(Players[(1 - p.Side) * PerSide].Pos.Z) * 0.6f + _rng.Range(-miss, miss) * 1.6f;
            var to = new Vec3(Dir(p.Side) * HalfLength, 0f, z) - ball.Flat; StartKick(p, new Vec3(to.X / t * 1.06f, (y - ball.Y) / t + 4.9f * t + 0.25f, to.Z / t * 1.06f), -1, true); _pendLob = true;
        }

        void Shoot(StreetPlayer p, float z, float power, float error)
        {
            // The bar let go at the right moment, or for the others now and then: struck sweetly.
            bool sweet = HandOf(p) >= 0 ? power >= T.SweetFrom - p.Gift.Touch && power <= T.SweetTo : _rng.NextFloat() < Ai[p.Side].Sweet + p.Gift.Sweet;
            // Met in the air as it comes down.
            bool volley = Tick - _gainTick <= T.OneTouchTicks && _gainHigh > 0.4f; if (sweet) error *= T.SweetAim;
            var ball = Ball.Pos; float gx = Dir(p.Side) * HalfLength, dist = Math.Abs(gx - ball.X);
            float pressure = Clamp(1.6f - NearestRival(p.Pos, p.Side, out _), 0f, 1f);
            float miss = error * (0.5f + dist / 14f + pressure * 0.6f + (power > 0.97f ? 0.5f : 0f));
            z += _rng.Range(-miss, miss);
            float y = Clamp(0.35f + power * 1.35f + _rng.Range(-miss, miss) * 0.6f, 0.15f, 3f);
            float speed = p.Gift.Shot + T.ShotBase + T.ShotMore * power + (sweet ? T.SweetSpeed : 0f) + (volley ? 2f : 0f);
            bool one = Tick - _gainTick <= T.OneTouchTicks && _fromMate >= 0;
            if (one) speed += 1.5f;
            StartKick(p, AimAt(ball, new Vec3(gx, y, z), speed), -1, true); _pendSweet = sweet; _pendVolley = volley;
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
            int delay = _held ? T.ThrowDelay : _pendOne ? 1 : shot ? T.ShotDelay : T.PassDelay;
            _pendSweet = _pendVolley = _pendLob = false; _pendTick = Tick + delay; _pendVel = vel; _pendTo = to; _pendShot = shot;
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
            if (_held)
            {
                // Out of his hands: rolled from beside the foot, or thrown over the top.
                var to = _pendTo >= 0 ? Lead(p, Players[_pendTo]) : p.Pos + _pendVel; Ball.Pos = Inside(p.Pos + p.Forward * 0.55f, 0.2f) + new Vec3(0f, p.Kind == 1 ? 1.75f : 0.22f, 0f);
                if (p.Kind == 1) { to.Y = 0.5f; _pendVel = AimAt(Ball.Pos, to, 15f); }
                _held = false;
            }
            Owner = -1; LastTouch = p.Id; _lastKicker = p.Id; _kickTick = Tick; _kickWasShot = _pendShot; if (_pendShot) { _shotBy = p.Id; _shotTick = Tick; } _kickOneTouch = _pendOne; _wallHit = false;
            PassTo = _pendTo; if (PassTo >= 0 && !p.Keeper && Ai[p.Side].Wise) { p.RunUntil = Tick + 80; p.SpotTick = -100; }
            Ball.Kick(_pendVel, Vec3.Zero, _rng);
            if (_pendShot || _pendTo < 0) ReadShot();
            Say(_pendShot ? StreetEventType.Shot : StreetEventType.Kick, p.Side, p.Id, _pendVel.Length);
            if (_pendLob) Say(StreetEventType.Lob, p.Side, p.Id, _pendVel.Length); if (_pendSweet) Say(StreetEventType.Sweet, p.Side, p.Id, _pendVel.Length); if (_pendVolley) Bold(p, StreetEventType.Volley, T.HVolley);
            _pendLob = _pendSweet = _pendVolley = false;
        }
        bool _pendSweet, _pendVolley, _pendLob; float _gainHigh;

        void ReadShot()
        {
            _readTick = -1;
            if (Math.Abs(Ball.Vel.X) < 4f) return;
            int side = Ball.Vel.X > 0f ? 1 : 0;               // the side defending the goal it flies at
            var k = Players[side * PerSide];
            if (!FlyTo(Ball.Pos, Ball.Vel, k.Pos.X, out _crossY, out _crossZ, out float when)) return;
            if (!FlyTo(Ball.Pos, Ball.Vel, GoalOf(side).X, out float y, out float z, out _)) return;
            _onTarget = Math.Abs(z) < T.GoalWidth * 0.5f + 0.5f && y < T.GoalHeight + 0.4f;
            _readTick = Tick; _crossTick = Tick + (int)(when * Hz + 0.5f); k.Guess = _rng.Range(-T.KeeperError, T.KeeperError);
        }

        // ------------------------------------------------------------------ the duel: dodge against tackle
        void Begin(StreetPlayer p, StreetAct act, int ticks, Vec3 dir) { p.Act = act; p.ActTick = Tick; p.ActUntil = Tick + ticks; p.ActDir = dir; p.Kind = 0; }

        readonly List<(int rival, bool narrow)> _faced = new List<(int, bool)>();
        void StartSkill(StreetPlayer p, Vec3 stick)
        {
            if (Tick < p.SkillReady || Owner != p.Id || _pendTick >= 0) return;
            var dir = stick.LengthSq > 0.04f ? stick.Normalized : p.Forward;
            float near = NearestRival(p.Pos, p.Side, out int by); bool him = by >= 0 && near < T.TrickFrom; var way = him ? (Players[by].Pos - p.Pos).Flat.Normalized : p.Forward; float off = Angle(way, dir);
            var trick = off < T.ThroughTo ? him && !Players[by].Keeper ? StreetTrick.Through : StreetTrick.Past : off < T.PastTo ? StreetTrick.Past : off < T.SideTo ? StreetTrick.Side : StreetTrick.Back;
            if (trick == StreetTrick.Through) dir = way;
            Begin(p, StreetAct.Skill, T.TrickTicks[(int)trick], dir);
            p.Trick = trick; p.TrickTick = Tick; p.SkillReady = Tick + (int)(T.TrickAgain[(int)trick] * (1f - p.Gift.Feet));
            if (him && trick <= StreetTrick.Through) Read(Players[by], p, trick, dir);
            for (int i = 0; i < 4; i++) _habit[p.Side, i] += ((i == (int)trick ? 1f : 0f) - _habit[p.Side, i]) * T.Learn;
            _faced.Clear();
            if (trick <= StreetTrick.Through)
                foreach (var q in Men)
                {
                    if (q.Side == p.Side || q.Keeper) continue;
                    var to = (q.Pos - p.Pos).Flat;
                    if (to.Length < 2.6f && Vec3.Dot(to.Normalized, dir) > 0.45f) _faced.Add((q.Id, trick == StreetTrick.Through && q.Id == by));
                }
            Say(StreetEventType.SkillStart, p.Side, p.Id, (float)trick);
        }

        /// How much of a side's dodging has lately been this one (0-1): what the other side has learnt to wait for.
        readonly float[,] _habit = new float[2, 4];

        /// Now and then the man in front sees it coming, the more often the more this side has done the same: he shuts his legs, or goes along with him.
        void Read(StreetPlayer d, StreetPlayer c, StreetTrick trick, Vec3 dir)
        {
            if (HandOf(d) >= 0 || d.Keeper || d.Act != StreetAct.None) return; bool wise = Ai[d.Side].Wise;
            if (_rng.NextFloat() >= (wise ? 0.10f : 0.05f) + (wise ? 0.85f : 0.55f) * _habit[c.Side, (int)trick]) return;
            d.SetUntil = Tick + (trick == StreetTrick.Through ? 14 : 24); d.SetWay = trick == StreetTrick.Through ? Vec3.Zero : dir;
            if (trick == StreetTrick.Through) { d.Still = T.StillTicks; d.Vel *= 0.15f; }
        }

        /// In a dodge, while a tackle still misses it; and just out of one, the ball a little too far from him.
        bool Safe(StreetPlayer c) => c.Act == StreetAct.Skill && Tick - c.TrickTick < T.TrickSafe[(int)c.Trick];
        bool Open(StreetPlayer c) { int k = (int)c.Trick, since = Tick - c.TrickTick; return !Safe(c) && since < T.TrickTicks[k] + (int)(T.TrickOpen[k] * (1f - c.Gift.Feet)); }
        /// Whether this tackle goes by the ball in this dodge.
        static bool Misses(StreetTrick t, bool slide) => t <= StreetTrick.Through || t == StreetTrick.Side != slide;
        void Fool(StreetPlayer d, StreetPlayer c) { if (d.TackleFooled) return; d.TackleFooled = true; Give(c.Side, T.HFooled); Say(StreetEventType.Fooled, c.Side, c.Id, (float)c.Trick); }

        /// He stood where he was and shut his legs: it comes back off his shins, and the man who tried it runs on to him.
        void ShutLegs(StreetPlayer d, StreetPlayer c)
        {
            var a = -c.ActDir; var side = new Vec3(-a.Z, 0f, a.X) * _rng.Range(-0.6f, 0.6f); Begin(c, StreetAct.Stumble, T.KnockTicks, c.ActDir); c.Kind = 2; _pendTick = -1;
            Owner = -1; PassTo = -1; LastTouch = d.Id; _lastKicker = d.Id; _kickTick = Tick - 8; _kickWasShot = _kickOneTouch = _wallHit = false; _readTick = -1;
            Ball.Kick((a + side) * _rng.Range(1.5f, 3f), Vec3.Zero, _rng); Bold(d, StreetEventType.Shut, T.HTackle);
        }

        void StartTackle(StreetPlayer p, bool down = false)
        {
            if (p.Act != StreetAct.None) return;
            var to = (Ball.Pos - p.Pos).Flat;
            // Near enough: a foot in. Further off: he goes to ground for it, and stays there if he misses.
            bool slide = down || to.Length > T.SlideFrom;
            Begin(p, StreetAct.Tackle, slide ? T.SlideTicks : T.TackleTicks, to.Length < 2.8f ? to.Normalized : p.Move.LengthSq > 0.04f ? p.Move.Normalized : p.Forward);
            p.TackleFooled = p.Misled = false; p.Kind = slide ? 1 : 0;
        }

        void EndAct(StreetPlayer p)
        {
            var was = p.Act; p.Act = StreetAct.None;
            if (was == StreetAct.Tackle)
            {
                int kind = p.Kind; Begin(p, StreetAct.Stumble, (kind == 1 ? T.FloorTicks : T.MissTicks) + (p.TackleFooled ? 7 : 0), p.ActDir); p.Kind = kind;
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
            bool safe = Safe(c), open = Open(c);
            foreach (var d in Men)
            {
                if (d.Side == c.Side || c.Keeper || Tick < _safeUntil) continue;
                float r = Vec3.Distance(d.Pos, Ball.Pos.Flat);
                if (safe && c.Trick == StreetTrick.Through && d.Still >= T.StillTicks && r < 0.5f) { ShutLegs(d, c); return; }
                if (d.Keeper && d.Act == StreetAct.Dive && d.Kind == 1)
                {
                    // Down at his feet: he has it, unless it has just been taken round him.
                    if (r > T.SmotherReach || Tick - d.ActTick < 4 || Tick > d.ActHit + 8) continue;
                    if (safe && c.Trick != StreetTrick.Back) { Fool(d, c); continue; }
                    int since = d.ActTick; var way = d.ActDir; WinBall(d, c); d.Act = StreetAct.Dive; d.ActTick = since; d.ActHit = Tick; d.ActDir = way; d.ActAt = Ball.Pos; Catch(d); Bold(d, StreetEventType.Save, T.HSave); return;
                }
                if (d.Act == StreetAct.Tackle)
                {
                    // Gone in for a ball that a dodge takes away from this very tackle: the end of it does not win it after all.
                    if (d.TackleFooled || d.Misled && r > T.TackleReach + d.Gift.Leg) continue; bool misses = d.Misled || safe && Misses(c.Trick, d.Kind == 1); d.Misled = misses;
                    // A slide after a ball rolled across follows it round.
                    if (!misses && d.Kind == 1 && c.Trick == StreetTrick.Side && Tick - c.TrickTick < 26) d.ActDir = (d.ActDir + (Ball.Pos - d.Pos).Flat.Normalized * T.SlideHook).Normalized;
                    if (r > (open ? T.ExposedReach : T.TackleReach) + d.Gift.Leg - (d.Kind == 0 && !open && Covered(c, d) ? T.Cover : 0f)) continue;
                    if (misses) { Fool(d, c); continue; }
                    WinBall(d, c); Bold(d, StreetEventType.TackleWon, T.HTackle);
                    return;
                }
                // Running the ball into a man who is set simply gives it to him.
                bool blocks = d.Act == StreetAct.None && !safe && r < (d.Keeper ? 0.95f : 0.36f);
                d.StealTicks = blocks ? d.StealTicks + 1 : 0;
                if (d.StealTicks >= (d.Keeper ? 3 : 30)) { WinBall(d, c); if (d.Keeper) Catch(d); return; }
            }
        }

        int _safeUntil;
        void WinBall(StreetPlayer d, StreetPlayer from)
        {
            _pendTick = -1; d.StealTicks = 0; d.Act = StreetAct.None;
            bool slid = d.Kind == 1, tackled = Tick - d.ActTick < 30, down = tackled && slid && from.Vel.Length > 3f;
            Begin(from, StreetAct.Stumble, down ? T.FallTicks : T.KnockTicks, from.Vel.LengthSq > 0.5f ? from.Vel.Normalized : from.Forward); from.Kind = down ? 3 : 2;
            if (tackled && !d.Keeper && _rng.NextFloat() < (slid ? T.LooseSlide : T.LooseTackle))
            {
                // He gets a foot to it, no more: it runs loose, away from the man who had it.
                var a = d.ActDir; var side = new Vec3(-a.Z, 0f, a.X) * (_rng.NextFloat() < 0.5f ? -1f : 1f);
                Owner = -1; PassTo = -1; LastTouch = d.Id; _lastKicker = d.Id; _kickTick = Tick - 8; _kickWasShot = _kickOneTouch = _wallHit = false; _readTick = -1;
                Ball.Kick((a * 0.8f + side * 0.6f) * _rng.Range(3.5f, 6f) + new Vec3(0f, _rng.Range(0f, 1.6f), 0f), Vec3.Zero, _rng);
                Say(StreetEventType.Kick, d.Side, d.Id, 5f); return;
            }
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
            foreach (var q in Men) if (q.Side != side) { float d = Vec3.Distance(q.Pos, at); if (d < best) { best = d; who = q.Id; } }
            return best;
        }

        void MovePlayer(StreetPlayer p)
        {
            Vec3 want; float grip = 1f;
            switch (p.Act)
            {
                case StreetAct.Skill: want = p.ActDir * T.TrickSpeed[(int)p.Trick]; grip = 3f; break;
                case StreetAct.Tackle: want = p.ActDir * (p.Kind == 1 ? T.SlideSpeed : T.TackleSpeed); grip = 3f; break;
                case StreetAct.Stumble: want = p.Kind == 2 ? p.ActDir * 1.5f : Vec3.Zero; grip = p.Kind == 1 ? 0.25f : p.Kind == 3 ? 0.2f : 0.5f; break;
                case StreetAct.Dive when p.Kind == 1:
                {
                    // Down and forward to where the ball will be, then he slides to a stop.
                    var on = (p.ActAt - p.Pos).Flat; int rest = Math.Max(1, p.ActHit - Tick); want = Tick <= p.ActHit && on.Length > 0.3f ? on.Normalized * Math.Min(7f, on.Length * Hz / rest) : p.Vel * 0.86f; grip = 2f; break;
                }
                case StreetAct.Dive:
                case StreetAct.Save:
                {
                    // He throws himself so that his hands, not his feet, are where he thinks the ball will pass, when it passes.
                    float off = p.ActAt.Z - p.Pos.Z, need = Math.Max(0f, Math.Abs(off) - (p.Act == StreetAct.Dive ? 0.72f : 0f)); int left = Math.Max(1, p.ActHit - Tick);
                    want = Tick <= p.ActHit ? new Vec3(0f, 0f, Math.Sign(off) * Math.Min(need * Hz / left, p.Act == StreetAct.Dive ? T.KeeperDive : 3.5f)) : p.Vel * (p.ActAt.Y > 0.7f && Tick - p.ActHit < 14 ? 0.985f : 0.88f); grip = 2f; break;
                }
                // On his knees he slides on; for the rest he stands where he is.
                case StreetAct.Celebrate: want = Vec3.Zero; grip = p.Kind == 0 ? 0.17f : 0.6f; break;
                case StreetAct.Catch: want = Vec3.Zero; grip = p.Kind == 1 ? 0.3f : 1f; break;
                case StreetAct.Shoot: want = p.Move * (T.Run * 0.45f); break;
                case StreetAct.Pass: want = _held ? Vec3.Zero : p.Move * (T.Run * 0.85f); break;
                default:
                    if (Tick < p.JoltUntil) grip = T.JoltGrip; else if (Tick < p.SetUntil) grip = 1.6f;
                    want = p.Move * ((p.Sprint ? T.SprintSpeed : T.Run) * (Tick - p.LeanTick < 3 ? Owner == p.Id ? T.LeanCarrier : T.LeanOther : 1f) * (Owner == p.Id ? T.WithBall : 1f) * (p.Keeper ? 0.92f : Ai[p.Side].Pace + p.Gift.Pace));
                    // Off the ball he gathers and sheds speed like a man, not like a button.
                    if (HandOf(p) < 0 && !p.Keeper && Owner != p.Id && p.Id != PassTo && Vec3.Distance(p.Pos, Ball.Pos.Flat) > 2.5f) grip = T.OffBallGrip;
                    break;
            }
            var dv = want - p.Vel; float max = (Vec3.Dot(want, p.Vel) < 0f || want.LengthSq < 0.01f ? T.Brake : T.Accel) * grip * Dt; int hand = HandOf(p); if (hand >= 0 && Tick < _takenOver[hand] && p.Act == StreetAct.None) max *= 2f;
            p.Vel = dv.Length <= max ? want : p.Vel + dv.Normalized * max;
            p.Pos += p.Vel * Dt;
            p.Still = p.Act == StreetAct.None && p.Vel.Length < 1.2f ? p.Still + 1 : 0; if (Tick < p.SetUntil && p.SetWay.LengthSq < 0.1f && p.Act == StreetAct.None) p.Still = Math.Max(p.Still, T.StillTicks);
            float m = 0.4f;
            p.Pos = new Vec3(Clamp(p.Pos.X, m - HalfLength, HalfLength - m), 0f, Clamp(p.Pos.Z, m - HalfWidth, HalfWidth - m));

            // Facing: where he runs; off the ball at low speed, the ball. A keeper always watches it.
            if (p.Act == StreetAct.Pass || p.Act == StreetAct.Shoot || p.Act == StreetAct.Stumble && p.Kind != 0 && p.ActUntil - Tick > 14) return;
            // Rolled across or dragged back, he keeps his face to the man.
            if (p.Act == StreetAct.Skill && p.Trick >= StreetTrick.Side) return;
            // Beaten, he is already turning after it while he finds his feet.
            if (p.Act == StreetAct.Catch) return;
            // In the air and on the floor a diving man cannot turn after the ball that has passed him.
            if (p.Act == StreetAct.Dive && (p.Kind == 1 || Tick - p.ActTick > 3) && p.ActUntil - Tick > 10) return;
            // A defender near the ball does not turn his back on it: he backs off and shuffles with his eyes on it.
            bool steered = hand >= 0 && _in[hand].Move.LengthSq > 0.04f, watch = !steered && !p.Keeper && p.Act == StreetAct.None && !p.Sprint && Owner >= 0 && Players[Owner].Side != p.Side && Vec3.Distance(p.Pos, Ball.Pos.Flat) < 6f;
            Vec3 look = watch || p.Act == StreetAct.Stumble || p.Act == StreetAct.Dive || p.Act == StreetAct.Save || p.Keeper && Owner != p.Id ? Ball.Pos - p.Pos : p.Act != StreetAct.None ? p.ActDir
                      : p.Move.LengthSq > 0.03f && (steered || Owner == p.Id || p.Vel.Length > 2.2f) ? steered && p.Id != PassTo ? _in[hand].Move : p.Move : Owner == p.Id ? p.Forward : Ball.Pos - p.Pos;
            if (Phase == StreetPhase.Over && p.Side == Winner && p.Vel.Length < 1f) look = new Vec3(0f, 0f, -1f);
            if (look.Flat.LengthSq < 1e-4f) return;
            float to = MathF.Atan2(look.Z, look.X), d = Wrap(to - p.Heading), step = T.TurnRate * Dt;
            p.Heading = Wrap(p.Heading + Clamp(d, -step, step));
        }

        static float Wrap(float a) { while (a > MathF.PI) a -= 2f * MathF.PI; while (a < -MathF.PI) a += 2f * MathF.PI; return a; }

        // ------------------------------------------------------------------ the ball
        void Take(int who, bool caught)
        {
            var p = Players[who];
            Owner = who; _held = false; _gainTick = Tick; _gainHigh = Ball.Pos.Y; LastTouch = who; _readTick = -1; PassTo = -1;
            if (_possSide != p.Side) { _possSide = p.Side; _wasteTicks = 0; }
            if (caught) Catch(p);
        }

        void Catch(StreetPlayer p)
        {
            int kind = p.Act == StreetAct.Dive ? 1 : p.Act == StreetAct.Save ? 2 : 0, hit = kind == 0 ? Tick : p.ActHit; var at = kind == 0 ? Ball.Pos : p.ActAt;
            int ticks = kind == 1 ? 50 : kind == 2 ? 24 : 26;
            Begin(p, StreetAct.Catch, ticks, kind == 1 ? p.ActDir : p.Forward); p.Kind = kind; p.ActHit = hit; p.ActAt = at; _held = true;
            _holdUntil = Tick + ticks + 3; Say(StreetEventType.Catch, p.Side, p.Id);
        }

        void MoveBall()
        {
            if (Owner >= 0) { Carry(Players[Owner]); return; }
            for (int s = 0; s < 2; s++)
            {
                Vec3 from = Ball.Pos;
                var c = Ball.Step(Dt * 0.5f);
                if (c == BallContact.Woodwork) { Say(StreetEventType.Post, -1, -1, Ball.LastContactSpeed); ReadShot(); }
                Walls(from);
                if (Phase == StreetPhase.Play)
                {
                    if (Math.Abs(Ball.Pos.X) > HalfLength + Ball.Radius) { Goal(Ball.Pos.X > 0f ? 0 : 1); return; }
                    if (Touches()) return;
                    Bodies(from);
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
            Scorer = _lastKicker >= 0 && Players[_lastKicker].Side == side ? _lastKicker : _shotBy >= 0 && Players[_shotBy].Side == side && Tick - _shotTick < 3 * Hz ? _shotBy : -1;
            Give(side, _kickOneTouch && Scorer >= 0 ? T.HOneTouchGoal : T.HGoal);
            Phase = StreetPhase.Goal; PhaseTicks = 0; _kickOffSide = 1 - side; PassTo = -1; _pendTick = -1;
            // Not the same one twice running.
            Party = (Party + 1 + (Tick / 7 + Math.Max(0, Scorer)) % (Parties - 1)) % Parties;
            Say(StreetEventType.Goal, side, Scorer, worth);
            foreach (var p in Men) if (p.Side == side && !p.Keeper) p.Act = StreetAct.None;
        }

        /// Whoever the loose ball reaches first: a keeper's save, a block, or a clean first touch.
        bool Touches()
        {
            int best = -1; float bd = float.MaxValue; float speed = Ball.Vel.Length;
            foreach (var p in Men)
            {
                if (p.Act == StreetAct.Stumble || p.Id == _lastKicker && Tick - _kickTick < 14) continue;
                var d = (Ball.Pos - p.Pos).Flat; float l = d.Length;
                if (p.Keeper)
                {
                    if (Save(p, d)) return true;
                    if (l < (p.Act == StreetAct.Dive && p.Kind == 1 ? 1.1f : 0.75f) && Ball.Pos.Y < 2f && speed < 16f && l < bd) { best = p.Id; bd = l; }
                    continue;
                }
                // A shot is too hard to be killed by anyone, and a pass going by is only cut out by a man who sees it: else it meets his body or nothing.
                if (_kickWasShot && speed > 14f || p.Id != PassTo && speed > 9f && Vec3.Dot(p.Forward, d) < -0.05f) continue;
                float reach = p.Id == PassTo ? 0.95f : p.Act == StreetAct.Tackle ? 0.95f : speed > 9f ? 0.52f : 0.68f;
                if (l < reach && Ball.Pos.Y < 1.25f && l < bd) { best = p.Id; bd = l; }
            }
            if (best < 0) return false;
            var who = Players[best];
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
            bool dive = k.Act == StreetAct.Dive; float along = dive ? d.Z * Math.Sign(k.ActDir.Z) : Math.Abs(d.Z);
            // Taken by surprise he only has his body, and that is solid (Bodies); a moment later a hand comes up by itself.
            if (!dive && k.Act != StreetAct.Save && speed > 15f && Tick - _readTick < 6) return false;
            if (!(dive ? along > -0.4f && along < T.KeeperReach + k.Gift.Reach : along < 0.6f)) return false;
            if (!dive && k.Act != StreetAct.Save) { Begin(k, StreetAct.Save, 18, new Vec3(0f, 0f, d.Z < 0f ? -1f : 1f)); k.ActHit = Tick; k.ActAt = Ball.Pos; }
            Say(StreetEventType.Save, k.Side, k.Id, speed); Bold(k, StreetEventType.Save, T.HSave);
            // Held when it is not too hard and well inside his reach; else it depends on where on the hands it comes.
            if (speed < (dive ? 20f : 25f) && along < (dive ? T.KeeperReach + k.Gift.Reach - 0.15f : 0.45f)) { k.ActAt = Ball.Pos; Take(k.Id, true); return true; }
            float s = dive ? Math.Sign(k.ActDir.Z) : Math.Abs(d.Z) > 0.05f ? Math.Sign(d.Z) : 1f, tip = Clamp((along - 0.55f) / 0.4f, 0f, 1f); var v = Ball.Vel;
            // Palms send it back out; fingertips only turn it, wide of the post.
            Ball.Vel = new Vec3(v.X * (0.6f * tip - 0.28f * (1f - tip)), 1.5f + 1.5f * tip + Math.Max(0f, v.Y) * 0.4f, s * (3f + speed * (0.16f + 0.22f * tip)) + k.Vel.Z * 0.3f);
            LastTouch = k.Id; _lastKicker = k.Id; _kickTick = Tick; _kickWasShot = false; _kickOneTouch = false; PassTo = -1; _readTick = -1;
            return true;
        }

        /// At the feet: the ball is nudged ahead stride by stride, further ahead the faster he runs.
        void Carry(StreetPlayer p)
        {
            var from = Ball.Pos; Vec3 at;
            if (_held) { at = p.Pos + p.Forward * 0.35f; at.Y = p.Act == StreetAct.Catch && p.Kind == 1 ? 0.45f : 1.05f; Ball.Pos += (at - Ball.Pos) * 0.35f; Ball.Vel = Vec3.Zero; return; }
            float v = p.Vel.Length, stride = (Tick - _gainTick) % 26 / 26f;
            bool dodge = p.Act == StreetAct.Skill;
            float ahead = dodge ? p.Trick == StreetTrick.Side ? 0.5f : p.Trick == StreetTrick.Back ? 0.32f : 0.75f : 0.42f + v * (0.035f + 0.05f * MathF.Sin(stride * MathF.PI));
            var dir = dodge && p.Trick != StreetTrick.Back ? p.ActDir : p.Forward;
            if (v < 2.2f && p.Act == StreetAct.None && NearestRival(p.Pos, p.Side, out int by) < 1.9f)
            {
                // Standing with a man on him he keeps the ball on the foot further from him.
                var to = (Players[by].Pos - p.Pos).Flat; float side = dir.X * to.Z - dir.Z * to.X > 0f ? -1f : 1f, turn = 1.25f * Clamp(0.4f + Vec3.Dot(dir, to.Normalized), 0f, 1f) * Clamp((2.2f - v) / 0.7f, 0f, 1f);
                float cs = MathF.Cos(turn), sn = MathF.Sin(turn) * side; dir = new Vec3(dir.X * cs - dir.Z * sn, 0f, dir.X * sn + dir.Z * cs);
            }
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
            foreach (var p in Players) { h.Add(p.Pos); h.Add(p.Vel); h.Add(p.Heading); h.Add((int)p.Act); h.Add(p.Kind); }
            Ball.Hash(ref h);
            return h.Value;
        }
    }
}
