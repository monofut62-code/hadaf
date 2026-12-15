using System;
using Hadaf.Sim.Ball;
using Hadaf.Sim.Competition;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Players;

namespace Hadaf.Sim.Match
{
    /// Stages of one kick: waiting for the taker, the run-up, the ball on its way, and the pause after it is decided.
    public enum KickStage : byte { None, Ready, RunUp, Flight, Decided }

    /// Penalty shootout (Law 10, kicks under Law 14), played kick by kick at the +X goal. A period of its own with its
    /// own step, so matches without one run exactly as before.
    ///   Taker:  the stick aims (Z across the goal, +X higher) and Shoot with its charge starts the run-up. The aim is
    ///           read again when the foot meets the ball, so it can still be changed during the run-up.
    ///   Keeper: the stick steps along the line while waiting. During the run-up a button dives at once, to the stick's
    ///           side (no stick: stays in the middle); once the ball is struck, pushing the stick is enough.
    public sealed partial class MatchSimulation
    {
        /// Knockout matches (set before the first Step): still level at the end, the shootout is played.
        public bool ShootoutIfLevel;
        /// The kicks so far; null until a shootout starts.
        public PenaltyShootout Penalties { get; private set; }
        public KickStage KickStage { get; private set; }
        /// Ticks since the stage began.
        public int KickTicks { get; private set; }
        public TeamSide Kicking { get; private set; }
        /// The player who takes this kick (-1 without a shootout), and the keeper who faces it.
        public int Taker { get; private set; } = -1;
        public int KickKeeper { get; private set; } = -1;
        /// The keeper's dive: -1 or +1 (the sign of Z), 0 when he stays up; meaningful from DiveTick on (-1: not yet).
        public int DiveSide { get; private set; }
        public int DiveTick { get; private set; } = -1;
        /// Result of the kick just decided.
        public bool KickScored { get; private set; }
        /// Where the taker aimed, on the goal line (z, y), before his error; set at the strike.
        public Vec3 KickAim { get; private set; }

        /// The tick the ball is struck, known from the start of the run-up (-1 before it).
        public int StrikeTick { get; private set; } = -1;
        /// True when the match is the shootout alone (StartShootout before the first Step).
        public bool ShootoutOnly { get; private set; }

        public const int KickReadyTicks = 60;              // the AI taker waits for the whistle
        public const int HumanReadyTicks = 20;             // a human may go sooner
        public const int RunUpTicks = 54;
        /// How deep the net is at the bar and on the grass.
        public const float NetTop = 0.9f, NetBottom = 2.0f;
        public const int KickTimeLimitTicks = 900;         // 15 s: a human who does nothing gets an AI kick
        public const int KickDecidedTicks = 150;
        const int FlightLimitTicks = 240;
        public const float DiveSpeed = 2.8f, DiveSeconds = 0.5f, DiveStretchSeconds = 0.7f;
        const float StandReach = 0.75f;

        DetRng _penRng;
        int[][] _takers;
        Vec3 _runFrom, _runTo;
        Vec3 _aimStick; float _kickPower; int _aiWait; int _aiDiveAt, _aiDiveSide;

        /// The shootout as a match of its own (the Penalty Shootout mode): call before the first Step.
        public void StartShootout()
        {
            _penRng = _rng.Fork(10);
            _takers = new[] { PenaltyShootout.Takers(Teams, TeamSide.Home, i => !_sentOff[i]), PenaltyShootout.Takers(Teams, TeamSide.Away, i => !_sentOff[i]) };
            Penalties = new PenaltyShootout(_penRng.Range(0, 2) == 0 ? TeamSide.Home : TeamSide.Away);       // the toss
            ShootoutOnly = Tick == 0;
            _adv.Active = false;
            Period = Period.Shootout; PeriodTick = 0;
            Events.Publish(new PeriodChanged(Tick, (byte)Period.Shootout));
            SetUpKick();
        }

        void Enter(KickStage stage) { KickStage = stage; KickTicks = 0; }

        void SetUpKick()
        {
            Kicking = Penalties.Next;
            int each = Math.Min(_takers[0].Length, _takers[1].Length);           // Law 10: the larger team leaves players out
            Taker = _takers[(int)Kicking][Penalties.Taken(Kicking) % each];
            KickKeeper = Keeper(Other(Kicking));
            DiveTick = -1; DiveSide = 0; StrikeTick = -1; KickScored = false; _aimStick = Vec3.Zero; _kickPower = 0.5f;
            _aiDiveAt = int.MaxValue;
            _aiWait = KickReadyTicks + _penRng.Range(20, 80);
            float hl = HalfLength;
            Award(Restart.Penalty, Kicking, new Vec3(hl - Config.Rules.PenaltyMarkDistance, Ball.Radius, 0f));
            var row = new int[2];
            for (int i = 0; i < 22; i++)
            {
                ref var p = ref Players[i];
                _stunUntil[i] = 0; _slideUntil[i] = 0;
                if (_sentOff[i]) continue;
                int side = (int)p.Side;
                p.Vel = Vec3.Zero; p.Heading = 0f;                               // the rest watch from the centre circle
                if (i == Taker) p.Pos = new Vec3(LastRestart.Spot.X - 3.0f, 0f, 0.9f);
                else if (i == KickKeeper) { p.Pos = new Vec3(hl - 0.15f, 0f, 0f); p.Heading = 3.14159265f; }
                else if (IsKeeper(i)) { p.Pos = new Vec3(hl - 0.3f, 0f, Config.Rules.PenaltyAreaWidth * 0.5f + 0.5f); p.Heading = 3.14159265f; }
                else { float z = 1.2f + 0.8f * row[side]++; p.Pos = new Vec3(1.5f, 0f, side == 0 ? z : -z); }
                p.Target = p.Pos;
            }
            Face(Taker, Ball.Pos);
            RefereePos = new Vec3(hl - Config.Rules.PenaltyMarkDistance + 1f, 0f, -7f);
            for (int c = 0; c < MaxControllers; c++)
            {
                if (_controllerTeam[c] < 0) continue;
                _controlled[c] = -1;
                int who = _controllerTeam[c] == (int)Kicking ? Taker : KickKeeper;
                if (ControllerOf(who) < 0) _controlled[c] = who;
            }
            Enter(KickStage.Ready);
        }

        void Face(int i, Vec3 at)
        {
            Vec3 d = (at - Players[i].Pos).Flat;
            if (d.Length > 0.05f) Players[i].Heading = (float)Math.Atan2(d.Z, d.X);
        }

        static bool Pressed(in PlayerCommand c) => (c.Held & (ActionButtons.Shoot | ActionButtons.Pass | ActionButtons.LobPass | ActionButtons.ThroughPass | ActionButtons.Tackle | ActionButtons.SlideTackle)) != 0;

        void ShootoutStep(InputFrame frame)
        {
            float dt = Config.Clock.GameplayDt;
            PeriodTick++; KickTicks++;
            ReadCommands(frame);
            var taker = _cmd[Taker]; var keeper = _cmd[KickKeeper];

            if (KickStage == KickStage.Ready)
            {
                if (_human[KickKeeper]) StepAlongLine(keeper.Move.Z, dt);
                bool ai = !_human[Taker] && KickTicks >= _aiWait || KickTicks >= KickTimeLimitTicks;
                if (ai)
                {
                    // Towards a side, seldom down the middle, and not always into the corner.
                    float z = _penRng.NextFloat() < 0.08f ? 0f : (_penRng.Range(0, 2) == 0 ? -1f : 1f) * _penRng.Range(0.6f, 0.95f);
                    _aimStick = new Vec3(_penRng.Range(0f, 0.8f), 0f, z);
                    _kickPower = _penRng.Range(0.35f, 0.9f);
                }
                else if (_human[Taker] && KickTicks >= HumanReadyTicks && (taker.Held & ActionButtons.Shoot) != 0) { _aimStick = taker.Move; _kickPower = taker.Power / 255f; ai = true; }
                if (ai)
                {
                    Enter(KickStage.RunUp);
                    StrikeTick = Tick + RunUpTicks;
                    _runFrom = Players[Taker].Pos; _runTo = Ball.Pos.Flat + new Vec3(-0.3f, 0f, 0.35f);       // a right-footer's standing foot
                    PlanDive();
                }
            }
            else if (KickStage == KickStage.RunUp)
            {
                // A human may still change the side; letting go keeps it.
                if (_human[Taker] && taker.Move.Length > 0.3f) _aimStick = taker.Move;
                RunToBall(dt);
            }
            else Players[Taker].Vel *= 0.9f;                                     // he runs out after the strike
            if (KickStage >= KickStage.Flight) Players[Taker].Pos += Players[Taker].Vel * dt;
            KeeperDive(keeper, dt);

            if (KickStage >= KickStage.Flight) BallInShootout();
            if (KickStage == KickStage.Decided && KickTicks >= KickDecidedTicks)
            {
                if (!Penalties.Over) { SetUpKick(); return; }
                Enter(KickStage.None);
                KeeperHolding = -1; RestartPending = false;
                Period = Period.FullTime;
                Events.Publish(new PeriodChanged(Tick, (byte)Period.FullTime));
            }
        }

        /// The humans' commands with actions as presses, as in UpdateControl; nobody is switched here.
        void ReadCommands(InputFrame frame)
        {
            for (int i = 0; i < 22; i++) { _human[i] = false; _cmd[i] = default; }
            for (int c = 0; c < MaxControllers; c++)
            {
                if (_controllerTeam[c] < 0) continue;
                PlayerCommand cmd = default;
                if (frame != null) foreach (var k in frame.Commands) if (k.Controller == c) { cmd = k; break; }
                var held = cmd.Held;
                cmd.Held = held & ~_prevHeld[c];
                _prevHeld[c] = held;
                int p = _controlled[c];
                if (p >= 0) { _human[p] = true; _cmd[p] = cmd; }
            }
        }

        /// Law 14: the keeper stays on the line, between the posts, until the ball is kicked.
        void StepAlongLine(float z, float dt)
        {
            ref var k = ref Players[KickKeeper];
            float v = Math.Abs(z) > 0.2f ? z * 1.5f : 0f;
            float to = Math.Max(-1f, Math.Min(1f, k.Pos.Z + v * dt));
            k.Vel = new Vec3(0f, 0f, (to - k.Pos.Z) / dt);
            k.Pos = new Vec3(k.Pos.X, 0f, to);
        }

        void RunToBall(float dt)
        {
            ref var p = ref Players[Taker];
            // Speeding up over the first 60 % of the time, then at that speed, so he is at the ball on StrikeTick exactly.
            Vec3 way = _runTo - _runFrom;
            float u = Math.Min(1f, KickTicks / (float)RunUpTicks), s = u < 0.6f ? u * u / 0.84f : (u - 0.3f) / 0.7f;
            Vec3 at = _runFrom + way * s;
            p.Vel = (at - p.Pos) / dt;
            p.Pos = at;
            p.Heading = (float)Math.Atan2(way.Z, way.X);
            if (Tick >= StrikeTick) Kick();
        }

        float AimHalfWidth => Config.Rules.GoalWidth * 0.5f - 0.45f;

        /// The point of the goal a stick position aims at: Z across, +X higher.
        public Vec3 AimAt(Vec3 stick) => new Vec3(HalfLength, 0.45f + 1.5f * Math.Max(0f, Math.Min(1f, stick.X)), Math.Max(-1f, Math.Min(1f, stick.Z)) * AimHalfWidth);

        void Kick()
        {
            var a = Attr(Taker);
            bool powerShot = _kickPower >= PowerShotThreshold;
            KickAim = AimAt(_aimStick);
            float half = AimHalfWidth, aimZ = KickAim.Z, aimY = KickAim.Y;
            float speed = powerShot ? Strike.PowerShotSpeed(a, _kickPower) : Strike.PlacedShotSpeed(a) * (0.75f + 0.45f * _kickPower);
            // The harder the ball is struck and the nearer to the post it is aimed, the less sure it is.
            float wide = Math.Abs(aimZ) / half, risk = (0.10f + 0.25f * wide * wide + 0.18f * _kickPower * _kickPower) * ErrorScale(Taker) * (1.35f - 0.6f * PlayerAttributes.N(a.Finishing));
            aimZ += risk * Spread(); aimY = Math.Max(0.15f, aimY + 0.6f * risk * Spread());
            _strike.Shoot(Ball, HalfLength, aimZ, aimY, speed, Strike.ShotCone(a, powerShot) * ErrorScale(Taker), _ballRng);
            LastTouchPlayer = Taker; _lastTouchDeliberate = true;
            _lastKickTick[Taker] = Tick; _lastTouchTick[Taker] = Tick;
            RestartPending = false;
            Enter(KickStage.Flight);
            Events.Publish(new ShotTaken(Tick, Taker, Ball.Pos, Ball.Vel, Ball.Spin));
            Events.Publish(new BallTouched(Tick, Taker, BodyPart.RightFoot, Ball.Pos, Ball.Vel));
            if (_human[KickKeeper] || _aiDiveAt != int.MaxValue) return;
            // An AI keeper who waited reads the kick and goes the right way a little late.
            _aiDiveSide = Math.Abs(aimZ) < 0.6f ? 0 : Math.Sign(aimZ);
            _aiDiveAt = Tick + _penRng.Range(3, 10);
        }

        /// Bell-shaped, standard deviation 1, never beyond 2.5.
        float Spread() { float v = 0f; for (int i = 0; i < 6; i++) v += _penRng.Range(-1f, 1f); return Math.Max(-2.5f, Math.Min(2.5f, v * 0.7071f)); }

        /// An AI keeper either waits to read the kick or picks a side and goes at about the moment of the strike. Better
        /// and higher-level keepers read more of them.
        void PlanDive()
        {
            if (_human[KickKeeper]) return;
            float read = 0.05f + 0.15f * PlayerAttributes.N(Attr(KickKeeper).Agility) - 0.3f * (Brain.ErrorScale(Players[KickKeeper].Side) - 1f);
            if (_penRng.NextFloat() < read) return;
            float r = _penRng.NextFloat();
            _aiDiveSide = r < 0.43f ? -1 : r < 0.86f ? 1 : 0;
            _aiDiveAt = StrikeTick + _penRng.Range(-15, 3);
        }

        void KeeperDive(in PlayerCommand cmd, float dt)
        {
            if (KickStage != KickStage.RunUp && KickStage != KickStage.Flight && DiveTick < 0) { if (KickStage == KickStage.Decided) Players[KickKeeper].Vel = Vec3.Zero; return; }
            ref var k = ref Players[KickKeeper];
            if (DiveTick < 0)
            {
                k.Vel = Vec3.Zero;
                int side = Math.Abs(cmd.Move.Z) > 0.3f ? Math.Sign(cmd.Move.Z) : 0;
                bool go = _human[KickKeeper] ? Pressed(cmd) || KickStage == KickStage.Flight && side != 0 : Tick >= _aiDiveAt;
                if (!go) return;
                DiveTick = Tick; DiveSide = _human[KickKeeper] ? side : _aiDiveSide;
            }
            float t = (Tick - DiveTick) * dt;
            float v = KeeperHolding >= 0 && t > DiveSeconds || t > 2f * DiveSeconds ? 0f : t <= DiveSeconds ? DiveSpeed : DiveSpeed * (2f - t / DiveSeconds) * 0.5f;
            k.Vel = new Vec3(0f, 0f, DiveSide * v);
            k.Pos += k.Vel * dt;
        }

        /// How far from his feet the keeper's hands reach on the side he dives to; it grows as he stretches.
        public float DiveReach()
        {
            if (DiveTick < 0 || DiveSide == 0) return StandReach;
            float full = 0.95f + 0.35f * PlayerAttributes.N(Attr(KickKeeper).Agility);
            float t = Math.Min(1f, (Tick - DiveTick) * Config.Clock.GameplayDt / DiveStretchSeconds);
            return StandReach + (full - StandReach) * t;
        }

        void BallInShootout()
        {
            var r = Config.Rules;
            for (int s = 0; s < Config.Clock.BallSubsteps; s++)
            {
                if (KeeperHolding >= 0) { PinBallToKeeper(); break; }
                Vec3 prev = Ball.Pos;
                if (Ball.Step(Config.Clock.BallDt) == BallContact.Woodwork)
                    Events.Publish(new WoodworkHit(Tick, Ball.LastContactPoint, Ball.LastContactSpeed));
                if (KickStage != KickStage.Flight)
                {
                    // The net takes the ball's speed.
                    if (KickScored)
                    {
                        float deep = NetBottom + (NetTop - NetBottom) * Math.Min(1f, Ball.Pos.Y / r.GoalHeight) - Ball.Radius;
                        if (Ball.Pos.X > HalfLength + deep && Ball.Vel.X > 0f) Ball.Vel = new Vec3(-0.1f * Ball.Vel.X, Math.Min(0f, Ball.Vel.Y), Ball.Vel.Z * 0.2f);
                        if (Math.Abs(Ball.Pos.Z) > r.GoalWidth * 0.5f - Ball.Radius && Ball.Pos.Z * Ball.Vel.Z > 0f) Ball.Vel = new Vec3(Ball.Vel.X, Ball.Vel.Y, -0.1f * Ball.Vel.Z);
                        if (Ball.Pos.Y > r.GoalHeight - Ball.Radius && Ball.Vel.Y > 0f) Ball.Vel = new Vec3(Ball.Vel.X, 0f, Ball.Vel.Z);
                    }
                    continue;
                }
                if (Save(prev)) { if (KeeperHolding >= 0) Decide(false); continue; }
                Vec3 b = Ball.Pos;
                if (b.X > HalfLength + Ball.Radius) Decide(Math.Abs(b.Z) < r.GoalWidth * 0.5f && b.Y < r.GoalHeight);
            }
            // Law 10: the kick is complete when the ball stops moving or goes out of play, or the referee stops it.
            if (KickStage == KickStage.Flight && KeeperHolding < 0 && (KickTicks > FlightLimitTicks || Ball.Vel.X <= 0f && KickTicks > 45 || Ball.Vel.Length < 0.3f)) Decide(false);
        }

        bool Save(Vec3 prev)
        {
            int k = KickKeeper;
            if (LastTouchPlayer == k) return false;                              // one touch: a parried ball is not caught again
            ref var gk = ref Players[k];
            Vec3 cur = Ball.Pos;
            if (prev.X >= gk.Pos.X || cur.X < gk.Pos.X) return false;
            Vec3 hit = prev + (cur - prev) * ((gk.Pos.X - prev.X) / (cur.X - prev.X));
            float off = hit.Z - gk.Pos.Z, reach = DiveReach();
            float lateral = Math.Abs(off);
            bool away = DiveTick >= 0 && DiveSide != 0 && off * DiveSide < 0f;   // behind a diving keeper only his legs are left
            if (lateral > (away ? 0.45f : reach)) return false;
            if (hit.Y > (away ? 0.8f : KeeperHandsHeight - 0.25f - 0.6f * lateral / reach)) return false;
            if (!away && Ball.Vel.Length < CatchMaxSpeed && lateral < 0.6f * reach) Catch(k);
            else Parry(k, hit);
            return true;
        }

        void Decide(bool scored)
        {
            KickScored = scored;
            Penalties.Kick(scored);
            Enter(KickStage.Decided);
            Events.Publish(new PenaltyTaken(Tick, Kicking, Taker, scored));
        }

        void HashShootout(ref StateHasher h)
        {
            if (Penalties == null) return;
            h.Add((int)KickStage); h.Add(KickTicks); h.Add((int)Kicking); h.Add(Taker); h.Add(KickKeeper);
            h.Add(DiveSide); h.Add(DiveTick); h.Add(KickScored ? 1 : 0); h.Add(_aimStick); h.Add(_kickPower);
            h.Add(Penalties.Kicks.Count); h.Add(Penalties.Goals(TeamSide.Home)); h.Add(Penalties.Goals(TeamSide.Away));
            h.Add(_aiDiveAt); h.Add(_aiDiveSide); h.Add(_penRng.State);
        }
    }
}
