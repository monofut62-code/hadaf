using System;
using Hadaf.Sim.Ball;
using Hadaf.Sim.Data;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Players;

namespace Hadaf.Sim.Match
{
    public struct PlayerState
    {
        public int Id; public TeamSide Side;
        public Vec3 Pos, Vel; public float Heading;     // heading: radians, 0 = +X
        public Vec3 Target;                             // placeholder AI target (replaced by the AI layers in M3)
    }

    /// The restart the match is waiting for, or that was last awarded (Laws 8, 13–17).
    public struct RestartInfo
    {
        public Restart Type; public TeamSide Team; public Vec3 Spot;
    }

    /// Match periods (Law 7). Graybox halves last ClockConfig.MatchHalfSeconds of game time.
    public enum Period : byte { FirstHalf = 1, SecondHalf = 2, FullTime = 3, ExtraFirst = 4, ExtraSecond = 5, Shootout = 6 }

    /// Deterministic match simulation (M2: control, possession, passing, shooting, goalkeeper,
    /// tackling and fouls, restarts, clock and halves, placeholder team behaviour). Owns all mutable match state.
    /// Contract: Step(frame) is the only way state changes in play. Same config + seed + input stream
    /// => identical state hash on every tick, with or without anyone listening to events.
    /// Team behaviour for the players no human controls. Writes one PlayerCommand per AI player each tick.
    public interface IMatchBrain
    {
        void Decide(MatchSimulation s, PlayerCommand[] cmd, bool[] human);
        void Hash(ref StateHasher h);
        /// Multiplier on the error cones of this team's AI strikes (difficulty; 1 = none).
        float ErrorScale(TeamSide side);
    }

    public sealed partial class MatchSimulation
    {
        public readonly SimConfig Config;
        public readonly EventBus Events = new EventBus();
        public readonly BallModel Ball;
        public readonly PlayerState[] Players = new PlayerState[22];
        public int Tick { get; private set; }
        public int HomeGoals { get; private set; }
        public int AwayGoals { get; private set; }
        public int LastTouchPlayer { get; private set; } = -1;
        /// Last restart awarded (kick-off at the start). Team = the team that takes it.
        public RestartInfo LastRestart { get; private set; }
        /// True from the award until the ball is in play (Laws 8–17: kicked and clearly moves).
        public bool RestartPending { get; private set; }

        public Period Period { get; private set; } = Period.FirstHalf;
        /// Ticks played in the current period.
        public int PeriodTick { get; private set; }
        public int HalfTicks => Config.Clock.MatchHalfSeconds * Config.Clock.GameplayHz;
        /// Knockout matches (set before the first Step): a draw after 90 minutes goes on for two periods of 15 (Laws 7
        /// and 10). Off, the match is exactly as before.
        public bool ExtraTime;
        /// True from the start of extra time, and after full time if there was any.
        public bool PlayedExtraTime { get; private set; }
        /// Time on the 90-minute clock in football seconds, whatever the real length of a half.
        public int ClockSeconds
        {
            get
            {
                if (Period == Period.FullTime || Period == Period.Shootout) return PlayedExtraTime ? 7200 : 5400;
                int start = Period == Period.FirstHalf ? 0 : Period == Period.SecondHalf ? 2700 : Period == Period.ExtraFirst ? 5400 : 6300;
                return start + (int)(2700L * PeriodTick / HalfTicks);
            }
        }

        /// A player may not kick again within this many ticks of their own kick (0.25 s at 60 Hz).
        public const int KickCooldownTicks = 15;
        public const float StrikeReach = 0.9f;             // m, flat distance from the player to a ball it can strike
        public const float StrikeMaxHeight = 1.2f;         // m, highest ball centre it can strike with the foot
        readonly int[] _lastKickTick = new int[22];
        readonly int[] _lastTouchTick = new int[22];
        bool _lastTouchDeliberate;                         // last touch was a pass or shot (Law 12 back-pass)

        /// The player in possession (M2 P2), or -1 when the ball is loose.
        public int Possessor { get; private set; } = -1;
        /// The goalkeeper holding the ball in their hands, or -1.
        public int KeeperHolding { get; private set; } = -1;
        int _holdTick;
        int _handReleaser = -1, _handReleaseTick = -999;      // last release from a keeper's hands (Law 12.2)

        /// Last pass: intended receiver (or -1), target point and tick.
        public int PassReceiver { get; private set; } = -1;
        public Vec3 PassTarget { get; private set; }
        public int PassTick { get; private set; }

        // Tackling (M2 P5).
        public const int TackleCooldownTicks = 30;
        public const int SlideTicks = 36, SlideRecoverTicks = 30, WhiffStunTicks = 18, TackledStunTicks = 24;
        public const float FromBehindDeg = 120f;           // approach angle from the opponent's facing beyond which a challenge is from behind
        public const float BodyContact = 1.0f;             // m between players for a standing challenge to make contact
        readonly int[] _lastTackleTick = new int[22];
        readonly int[] _stunUntil = new int[22];
        readonly int[] _slideUntil = new int[22];
        readonly bool[] _slideTouched = new bool[22];

        public readonly MatchTeams Teams;
        /// Pass assistance (match setting). Scales every pass error cone (Strike.AssistFactor).
        public PassAssist Assist = PassAssist.Medium;
        /// Placeholder team behaviour for players no human controls (P7). Off: those players stand still (mechanics tests).
        public bool AiEnabled = true;

        // Human controllers (slots 0..7). Each is bound to a team and controls one player of it.
        public const int MaxControllers = 8;
        /// Automatic switching: move control to a clearly closer teammate (see AutoSwitchMargin). A match setting.
        public bool AutoSwitch = true;
        public const float AutoSwitchMargin = 5f;          // m closer to the ball than the controlled player
        public const int SwitchHoldTicks = 30;             // no new switch within 0.5 s of the last one
        public const float SwitchConeDeg = 45f;            // direction-based manual switch
        readonly int[] _controlled = new int[MaxControllers];
        readonly int[] _controllerTeam = new int[MaxControllers];   // -1 unbound, else (int)TeamSide
        readonly int[] _lastSwitchTick = new int[MaxControllers];
        readonly ActionButtons[] _prevHeld = new ActionButtons[MaxControllers];
        readonly PlayerCommand[] _cmd = new PlayerCommand[22];
        readonly bool[] _human = new bool[22];

        readonly DetRng _rng, _aiRng, _ballRng, _refRng;
        readonly Strike _strike;
        /// The team behaviour for players no human controls (M3: FootballBrain; M2 PlaceholderAI stays available).
        public IMatchBrain Brain;
        internal DetRng AiRng => _aiRng;

        public MatchSimulation(SimConfig config, ulong seed, string surface = "dry", MatchTeams teams = null)
        {
            Config = config;
            Teams = teams ?? MatchTeams.Uniform(70);
            _rng = new DetRng(seed);
            _aiRng = _rng.Fork(1);
            _ballRng = _rng.Fork(2);
            _refRng = _rng.Fork(3);
            Ball = new BallModel(config, surface);
            _strike = new Strike(config, surface);
            Brain = new AI.FootballBrain();
            for (int i = 0; i < 22; i++)
                Players[i] = new PlayerState { Id = i, Side = i < 11 ? TeamSide.Home : TeamSide.Away };
            for (int i = 0; i < 22; i++)
            {
                _lastKickTick[i] = -KickCooldownTicks; _lastTouchTick[i] = -BallControl.MinTouchInterval; _lastTackleTick[i] = -TackleCooldownTicks;
            }
            for (int c = 0; c < MaxControllers; c++) { _controlled[c] = -1; _controllerTeam[c] = -1; _lastSwitchTick[c] = -SwitchHoldTicks; }
            KickOff(TeamSide.Home);                     // Law 8: Home kicks off the first half, Away the second
            SetControl(0, NearestToBall(TeamSide.Home, -1));   // default: controller 0 plays Home
        }

        // ---- Geometry helpers ----

        /// +1 if the team attacks the +X goal in the current period, else -1 (teams change ends at half-time, Law 8).
        public int AttackSign(TeamSide side) => Period == Period.Shootout ? (side == Kicking ? 1 : -1) : (side == TeamSide.Home ? 1 : -1) * (Period == Period.SecondHalf || Period == Period.ExtraSecond ? -1 : 1);
        public float HalfLength => Config.Rules.PitchLength * 0.5f;
        public float HalfWidth => Config.Rules.PitchWidth * 0.5f;
        public ref readonly PlayerAttributes Attr(int i) => ref Teams.Players[i].Attr;
        public static Vec3 Dir(float heading) => new Vec3((float)Math.Cos(heading), 0f, (float)Math.Sin(heading));
        static TeamSide Other(TeamSide s) => s == TeamSide.Home ? TeamSide.Away : TeamSide.Home;
        public int Keeper(TeamSide side) => _keeper[(int)side];
        public bool IsHuman(int i) => _human[i];

        /// Law 1: inside the penalty area that <paramref name="side"/> defends.
        public bool InOwnPenaltyArea(Vec3 p, TeamSide side)
        {
            float goalX = -AttackSign(side) * HalfLength;
            return Math.Abs(p.X - goalX) <= Config.Rules.PenaltyAreaDepth && Math.Abs(p.Z) <= Config.Rules.PenaltyAreaWidth * 0.5f
                && Math.Abs(p.X) <= HalfLength;
        }

        // ---- Controllers (setup API, used before kick-off or by tests; switching in play happens in Step) ----

        /// Binds a controller to the team of the given player and gives it control of that player.
        public void SetControl(int controller, int playerId)
        {
            for (int c = 0; c < MaxControllers; c++) if (c != controller && _controlled[c] == playerId) _controlled[c] = -1;
            _controlled[controller] = playerId;
            _controllerTeam[controller] = playerId < 0 ? -1 : (int)Players[playerId].Side;
        }

        public void Unbind(int controller) { _controlled[controller] = -1; _controllerTeam[controller] = -1; }

        /// The player a controller controls, or -1.
        public int ControlledBy(int controller) => _controlled[controller];

        /// The controller of a player, or -1 if the AI runs it.
        public int ControllerOf(int playerId)
        {
            for (int c = 0; c < MaxControllers; c++) if (_controlled[c] == playerId) return c;
            return -1;
        }

        /// Outfield teammate (goalkeeper excluded) nearest to the ball, not counting <paramref name="except"/>.
        public int NearestToBall(TeamSide side, int except)
        {
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < 22; i++)
            {
                if (Players[i].Side != side || i == except || IsKeeper(i) || _sentOff[i]) continue;
                float d = (Ball.Pos.Flat - Players[i].Pos.Flat).Length;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        void Switch(int c, int to)
        {
            if (to < 0 || to == _controlled[c] || ControllerOf(to) >= 0) return;
            _controlled[c] = to; _lastSwitchTick[c] = Tick;
        }

        /// Manual switch: with the stick pushed, the nearest teammate inside the stick cone; else the one nearest the ball.
        int ManualSwitchTarget(int c, Vec3 stick)
        {
            int cur = _controlled[c]; var side = (TeamSide)_controllerTeam[c];
            if (stick.Length > 0.5f)
            {
                float cosCone = (float)Math.Cos(SwitchConeDeg * 0.0174532925f);
                int best = -1; float bd = float.MaxValue;
                for (int i = 0; i < 22; i++)
                {
                    if (Players[i].Side != side || i == cur || IsKeeper(i) || _sentOff[i] || ControllerOf(i) >= 0) continue;
                    Vec3 d = (Players[i].Pos - Players[cur].Pos).Flat;
                    float len = d.Length;
                    if (len < 1e-3f || (d.X * stick.X + d.Z * stick.Z) / (len * stick.Length) < cosCone) continue;
                    if (len < bd) { bd = len; best = i; }
                }
                if (best >= 0) return best;
            }
            return NearestToBall(side, cur);
        }

        void UpdateControl(InputFrame frame)
        {
            for (int i = 0; i < 22; i++) { _human[i] = false; _cmd[i] = default; }
            for (int c = 0; c < MaxControllers; c++)
            {
                if (_controllerTeam[c] < 0) continue;
                PlayerCommand cmd = default; cmd.Controller = (byte)c;
                if (frame != null) foreach (var k in frame.Commands) if (k.Controller == c) { cmd = k; break; }
                var pressed = cmd.Held & ~_prevHeld[c];
                _prevHeld[c] = cmd.Held;
                cmd.Held = cmd.Held & ~(ActionButtons.Pass | ActionButtons.LobPass | ActionButtons.ThroughPass | ActionButtons.Shoot |
                                         ActionButtons.Tackle | ActionButtons.SlideTackle | ActionButtons.Switch) | pressed;   // actions as presses
                if ((pressed & ActionButtons.Switch) != 0) Switch(c, ManualSwitchTarget(c, cmd.Move));
                else if (AutoSwitch && Tick - _lastSwitchTick[c] >= SwitchHoldTicks)
                {
                    int cur = _controlled[c];
                    int near = NearestToBall((TeamSide)_controllerTeam[c], cur);
                    if (cur < 0) Switch(c, near);
                    else if (near >= 0 && (Ball.Pos.Flat - Players[near].Pos.Flat).Length + AutoSwitchMargin < (Ball.Pos.Flat - Players[cur].Pos.Flat).Length)
                        Switch(c, near);
                }
                int p = _controlled[c];
                if (p >= 0) { _human[p] = true; _cmd[p] = cmd; }
            }
        }

        // ---- Step ----

        public void Step(InputFrame frame)
        {
            Tick++;
            if (Period == Period.FullTime) return;
            if (Period == Period.Shootout) { ShootoutStep(frame); return; }
            float dt = Config.Clock.GameplayDt;

            UpdateControl(frame);
            if (AiEnabled) Brain.Decide(this, _cmd, _human);
            for (int i = 0; i < Players.Length; i++)
            {
                ref var p = ref Players[i];
                if (_sentOff[i]) continue;
                if (Tick < _slideUntil[i]) { SlideStep(i, dt); continue; }
                bool active = _human[i] || AiEnabled;
                var cmd = _cmd[i];
                bool stunned = Tick < _stunUntil[i];
                Vec3 desired = active && !stunned ? cmd.Move : Vec3.Zero;
                bool sprint = (cmd.Held & ActionButtons.Sprint) != 0;
                LocomotionModel.Step(ref p.Pos, ref p.Vel, ref p.Heading, desired, sprint, Attr(i), dt);
                if (active && !stunned) Act(i, cmd);
            }

            // Laws 9 and 10 and the goalkeeper are applied at every ball step (120 Hz), so a ball near a post
            // cannot cross the line between two checks (GDD §5.1: 0 misses in 10,000 randomised shots).
            bool awarded = false;
            if (KeeperHolding >= 0) { PinBallToKeeper(); CheckInPlay(); awarded = Rules(); }
            else
                for (int s = 0; s < Config.Clock.BallSubsteps; s++)
                {
                    Vec3 prevBall = Ball.Pos;
                    var contact = Ball.Step(Config.Clock.BallDt);
                    if (BallDead) { BallBehindLine(_inNet); continue; }
                    if (contact == BallContact.Woodwork)
                        Events.Publish(new WoodworkHit(Tick, Ball.LastContactPoint, Ball.LastContactSpeed));
                    CheckInPlay();
                    if (Keepers(prevBall) && KeeperHolding >= 0) break;
                    Blocks();
                    if (awarded = Rules()) break;
                }
            if (KeeperHolding < 0 && !awarded && !BallDead) Possession();
            UpdateAdvantage();
            MoveReferee(dt);
            Clock();
        }

        // ---- Actions ----

        public bool CanStrike(int i)
        {
            if (Tick - _lastKickTick[i] < KickCooldownTicks || BallDead) return false;
            if (RestartPending && Players[i].Side != LastRestart.Team) return false;
            if (KeeperHolding >= 0) return KeeperHolding == i;
            if (Possessor == i) return true;
            return Ball.Pos.Y < StrikeMaxHeight && (Ball.Pos.Flat - Players[i].Pos.Flat).Length <= StrikeReach;
        }

        void Act(int i, in PlayerCommand cmd)
        {
            var pr = cmd.Held;
            const ActionButtons strikes = ActionButtons.Shoot | ActionButtons.Pass | ActionButtons.LobPass | ActionButtons.ThroughPass;
            if ((pr & strikes) != 0)
            {
                if (!CanStrike(i)) return;
                if ((pr & ActionButtons.Shoot) != 0) DoShot(i, cmd);
                else if ((pr & ActionButtons.ThroughPass) != 0) DoPass(i, cmd, PassKind.Through);
                else if ((pr & ActionButtons.LobPass) != 0) DoPass(i, cmd, PassKind.Lob);
                else DoPass(i, cmd, PassKind.Ground);
            }
            else if ((pr & ActionButtons.SlideTackle) != 0) StartSlide(i);
            else if ((pr & ActionButtons.Tackle) != 0) StandingTackle(i);
        }

        void ReleaseFromHands(int i, bool toFeet)
        {
            if (KeeperHolding != i) return;
            KeeperHolding = -1;
            _handReleaser = i; _handReleaseTick = Tick;
            if (toFeet) Ball.Place(Players[i].Pos.Flat + Dir(Players[i].Heading) * 0.5f + new Vec3(0f, Ball.Radius, 0f));
        }

        void AfterStrike(int i)
        {
            NoteRestartKick(i);
            OnTouch(i, TouchKind.Play);
            LastTouchPlayer = i; _lastTouchDeliberate = true;
            _lastKickTick[i] = Tick; _lastTouchTick[i] = Tick;
            SetPossessor(-1);
        }

        /// Difficulty error-cone scale for AI strikes (AI Architecture §5); humans are never scaled.
        float ErrorScale(int i) => _human[i] ? 1f : Brain.ErrorScale(Players[i].Side);

        /// Charge at or above which Shoot is a power shot (the input bridge sends the charge on release).
        public const float PowerShotThreshold = 0.75f;

        void DoShot(int i, in PlayerCommand cmd)
        {
            var a = Attr(i);
            int sgn = AttackSign(Players[i].Side);
            float power = cmd.Power / 255f;
            bool powerShot = power >= PowerShotThreshold;
            float half = Config.Rules.GoalWidth * 0.5f - 0.5f;
            float aimZ;
            if (Math.Abs(cmd.Move.Z) > 0.2f) aimZ = Math.Max(-1f, Math.Min(1f, cmd.Move.Z)) * half;
            else aimZ = Players[Keeper(Other(Players[i].Side))].Pos.Z >= 0f ? -half : half;   // far side from the keeper
            float aimY = powerShot ? 1.0f : 0.5f + 0.6f * power;
            float speed = powerShot ? Strike.PowerShotSpeed(a, power) : Strike.PlacedShotSpeed(a);
            ReleaseFromHands(i, false);
            _strike.Shoot(Ball, sgn * HalfLength, aimZ, aimY, speed, Strike.ShotCone(a, powerShot) * ErrorScale(i), _ballRng);
            AfterStrike(i);
            PassReceiver = -1;
            Events.Publish(new ShotTaken(Tick, i, Ball.Pos, Ball.Vel, Ball.Spin));
            Events.Publish(new BallTouched(Tick, i, BodyPart.RightFoot, Ball.Pos, Ball.Vel));
        }

        enum PassKind { Ground, Lob, Through }

        void DoPass(int i, in PlayerCommand cmd, PassKind kind)
        {
            ref var p = ref Players[i];
            var a = Attr(i);
            Vec3 dir = cmd.Move.Length > 0.3f ? cmd.Move.Flat.Normalized : Dir(p.Heading);
            int r = ChooseReceiver(i, dir, kind == PassKind.Through);
            float power = cmd.Power / 255f;
            int sgn = AttackSign(p.Side);
            Vec3 target;
            if (r >= 0)
            {
                ref var q = ref Players[r];
                float dist = (q.Pos - Ball.Pos).Flat.Length;
                if (kind == PassKind.Through)
                {
                    Vec3 lead = q.Vel.Length > 2f ? q.Vel.Flat.Normalized : new Vec3(sgn, 0f, 0f);
                    target = q.Pos.Flat + lead * (5f + 6f * power);
                }
                else target = q.Pos.Flat + q.Vel.Flat * (dist / 14f);
            }
            else target = Ball.Pos.Flat + dir * (kind == PassKind.Lob ? 30f : 15f);
            target = new Vec3(Math.Max(-HalfLength + 1f, Math.Min(HalfLength - 1f, target.X)), 0f, Math.Max(-HalfWidth + 1f, Math.Min(HalfWidth - 1f, target.Z)));

            ReleaseFromHands(i, kind != PassKind.Lob);
            float es = ErrorScale(i);
            if (kind == PassKind.Lob) _strike.LobPass(Ball, target, Strike.LobCone(a, Assist) * es, Strike.LobDistErr(a, Assist) * es, _ballRng);
            else _strike.GroundPass(Ball, target, (kind == PassKind.Through ? Strike.ThroughCone(a, Assist) : Strike.GroundCone(a, Assist)) * es, _ballRng);
            AfterStrike(i);
            PassReceiver = r; PassTarget = target; PassTick = Tick;
            Events.Publish(new PassAttempted(Tick, i, r, target));
            Events.Publish(new BallTouched(Tick, i, BodyPart.RightFoot, Ball.Pos, Ball.Vel));
            int c = ControllerOf(i);
            if (c >= 0 && r >= 0 && ControllerOf(r) < 0 && !IsKeeper(r)) { _controlled[c] = r; _lastSwitchTick[c] = Tick; }   // control follows the pass
        }

        public const float ExactAimDeg = 4f;               // stick within this of a teammate: that teammate receives

        /// Assisted receiver choice: a teammate inside 60° of the stick, 4–50 m away, scored by angle, a preferred
        /// distance of about 18 m, forward progress for through balls, and opponents near the passing lane.
        public int ChooseReceiver(int i, Vec3 dir, bool through)
        {
            ref var p = ref Players[i];
            int sgn = AttackSign(p.Side);
            // Exact aim (M3): a teammate within ExactAimDeg of the stick, 4–50 m away, is the receiver (nearest in angle).
            {
                int exact = -1; float bestCos = (float)Math.Cos(ExactAimDeg * 0.0174532925f);
                for (int j = 0; j < 22; j++)
                {
                    if (j == i || Players[j].Side != p.Side || _sentOff[j]) continue;
                    Vec3 d = (Players[j].Pos - p.Pos).Flat;
                    float dist = d.Length;
                    if (dist < 4f || dist > 50f) continue;
                    float cos = (d.X * dir.X + d.Z * dir.Z) / dist;
                    if (cos > bestCos) { bestCos = cos; exact = j; }
                }
                if (exact >= 0) return exact;
            }
            int best = -1; float bestScore = float.MaxValue;
            for (int j = 0; j < 22; j++)
            {
                if (j == i || Players[j].Side != p.Side || _sentOff[j]) continue;
                Vec3 d = (Players[j].Pos - p.Pos).Flat;
                float dist = d.Length;
                if (dist < 4f || dist > 50f) continue;
                float cos = (d.X * dir.X + d.Z * dir.Z) / dist;
                if (cos < 0.5f) continue;
                float ang = (float)Math.Acos(Math.Min(1f, cos)) * 57.29578f;
                float score = ang * 0.6f + Math.Abs(dist - 18f) * 0.25f;
                if (through) score -= d.X * sgn * 0.15f;
                if (IsKeeper(j)) score += 15f;
                for (int k = 0; k < 22; k++)
                {
                    if (Players[k].Side == p.Side || _sentOff[k]) continue;
                    Vec3 o = (Players[k].Pos - p.Pos).Flat;
                    float t = (o.X * d.X + o.Z * d.Z) / (dist * dist);
                    if (t <= 0f || t >= 1f) continue;
                    if ((o - d * t).Length < 2.5f) score += 6f;
                }
                if (score < bestScore) { bestScore = score; best = j; }
            }
            return best;
        }

        // ---- Goalkeeper (placeholder, Foundation level) ----

        /// Dive reach of the goalkeeper across its line (Agility stands in until goalkeeper attributes, M3).
        public float KeeperReach(int k) => 1.2f + 1.0f * PlayerAttributes.N(Attr(k).Agility);
        public const float CatchMaxSpeed = 20f;            // m/s: slower shots inside the reach are caught, faster ones parried
        public const float KeeperHandsHeight = 2.6f;

        /// Returns true when a keeper caught or parried the ball.
        bool Keepers(Vec3 prev)
        {
            if (RestartPending) return false;
            for (int side = 0; side < 2; side++)
            {
                var s = (TeamSide)side;
                int k = Keeper(s);
                if (_sentOff[k] || Tick < _stunUntil[k] || Tick < _slideUntil[k]) continue;
                ref var gk = ref Players[k];
                if (!InOwnPenaltyArea(gk.Pos, s) || !InOwnPenaltyArea(Ball.Pos, s)) continue;
                bool backPass = LastTouchPlayer >= 0 && LastTouchPlayer != k && Players[LastTouchPlayer].Side == s && _lastTouchDeliberate;   // Law 12
                if (backPass || (LastTouchPlayer == k && Tick - _lastTouchTick[k] < 30)) continue;
                Vec3 cur = Ball.Pos;
                float goalSign = -AttackSign(s);
                bool towards = (cur.X - prev.X) * goalSign > 0f;
                if (towards && (prev.X - gk.Pos.X) * (cur.X - gk.Pos.X) <= 0f && Math.Abs(cur.X - prev.X) > 1e-5f)
                {
                    float t = (gk.Pos.X - prev.X) / (cur.X - prev.X);
                    Vec3 hit = prev + (cur - prev) * t;
                    float lateral = Math.Abs(hit.Z - gk.Pos.Z);
                    if (lateral <= KeeperReach(k) && hit.Y <= KeeperHandsHeight)
                    {
                        if (Ball.Vel.Length < CatchMaxSpeed || lateral < 0.6f) Catch(k);
                        else Parry(k, hit);
                        return true;
                    }
                }
                bool contested = Possessor >= 0 && Players[Possessor].Side != s && (Ball.Pos.Flat - Players[Possessor].Pos.Flat).Length < 0.9f;
                if (!contested && (Ball.Pos.Flat - gk.Pos.Flat).Length <= 1.0f && Ball.Pos.Y < 2.4f && Ball.Vel.Length < 25f) { Catch(k); return true; }
            }
            return false;
        }

        // ---- Blocks (M3): a ball a player cannot control that hits the body is deflected ----

        public const float BodyRadius = 0.35f, BodyHeight = 1.9f, BlockRestitution = 0.3f, BlockKeep = 0.6f;

        /// A ball moving toward a player's body (within BodyRadius of its axis, below BodyHeight) that the player could
        /// not control (too fast or too high for a touch) is deflected off the body. Keepers in their area use Keepers().
        void Blocks()
        {
            if (RestartPending) return;
            Vec3 b = Ball.Pos;
            if (b.Y > BodyHeight) return;
            for (int j = 0; j < 22; j++)
            {
                if (_sentOff[j] || (LastTouchPlayer == j && Tick - _lastTouchTick[j] < 15) || Tick - _lastKickTick[j] < 15) continue;
                if (IsKeeper(j) && InOwnPenaltyArea(Players[j].Pos, Players[j].Side)) continue;
                Vec3 n = (b - Players[j].Pos).Flat;
                float d = n.Length;
                if (d > BodyRadius) continue;
                Vec3 vh = Ball.Vel.Flat;
                n = d > 1e-4f ? n * (1f / d) : (vh.Length > 1e-4f ? vh.Normalized * -1f : new Vec3(1f, 0f, 0f));
                float vn = vh.X * n.X + vh.Z * n.Z;
                if (vn >= 0f) continue;                                          // moving away from the body
                bool controllable = b.Y <= BallControl.ControlHeight && (Ball.Vel - Players[j].Vel).Flat.Length <= BallControl.TrapMax(Attr(j));
                if (controllable) continue;                                      // the possession code handles it
                if (_handReleaser >= 0 && Tick - _handReleaseTick < HandReleaseTicks && Players[j].Side != Players[_handReleaser].Side)
                {
                    PreventedRelease(j);
                    return;
                }
                if (OnTouch(j, TouchKind.Deflection)) return;
                Vec3 rebound = (vh - n * ((1f + BlockRestitution) * vn)) * BlockKeep;
                float side = _ballRng.Range(-0.15f, 0.15f) * rebound.Length;
                rebound += new Vec3(-rebound.Z, 0f, rebound.X).Normalized * side;
                Ball.Vel = new Vec3(rebound.X, Ball.Vel.Y * 0.5f, rebound.Z);
                Ball.Spin = Vec3.Zero;
                LastTouchPlayer = j; _lastTouchDeliberate = false; _lastTouchTick[j] = Tick;
                PassReceiver = -1;
                SetPossessor(-1);
                Events.Publish(new BallTouched(Tick, j, BodyPart.Other, Ball.Pos, Ball.Vel));
                return;
            }
        }

        public const int HandReleaseTicks = 15;            // 0.25 s: blocking a release from the hands this soon is an offence

        /// Law 12.2: preventing a goalkeeper from releasing the ball from the hands is an indirect free kick offence.
        void PreventedRelease(int offender)
        {
            var at = Players[offender].Pos.Flat;
            var spot = new Vec3(Math.Max(-HalfLength, Math.Min(HalfLength, at.X)), Ball.Radius, Math.Max(-HalfWidth, Math.Min(HalfWidth, at.Z)));
            var keeperSide = Players[_handReleaser].Side;
            Events.Publish(new FoulCommitted(Tick, offender, _handReleaser, spot, CardColour.None));
            _handReleaser = -1;
            Award(Restart.FreeKickIndirect, keeperSide, spot);
        }

        void Catch(int k)
        {
            if (OnTouch(k, TouchKind.Deflection)) return;
            KeeperHolding = k; _holdTick = Tick;
            LastTouchPlayer = k; _lastTouchDeliberate = false; _lastTouchTick[k] = Tick;
            SetPossessor(k);
            PinBallToKeeper();
            PassReceiver = -1;
            Events.Publish(new SaveMade(Tick, k, true));
            Events.Publish(new BallTouched(Tick, k, BodyPart.Hand, Ball.Pos, Vec3.Zero));
        }

        void Parry(int k, Vec3 hit)
        {
            if (OnTouch(k, TouchKind.Deflection)) return;
            float away = -Math.Sign(Ball.Vel.X);
            Ball.Pos = new Vec3(hit.X + away * 0.15f, Math.Max(hit.Y, Ball.Radius), hit.Z);
            float side = hit.Z >= Players[k].Pos.Z ? 1f : -1f;
            Ball.Vel = new Vec3(away * Math.Abs(Ball.Vel.X) * 0.3f, 2.5f, side * 3f + _ballRng.Range(-3f, 3f));
            Ball.Spin = Vec3.Zero;
            LastTouchPlayer = k; _lastTouchDeliberate = false; _lastTouchTick[k] = Tick;
            SetPossessor(-1);
            PassReceiver = -1;
            Events.Publish(new SaveMade(Tick, k, false));
            Events.Publish(new BallTouched(Tick, k, BodyPart.Hand, Ball.Pos, Ball.Vel));
        }

        void PinBallToKeeper()
        {
            ref var gk = ref Players[KeeperHolding];
            Ball.Pos = gk.Pos.Flat + Dir(gk.Heading) * 0.35f + new Vec3(0f, 1.0f, 0f);
            Ball.Vel = gk.Vel.Flat; Ball.Spin = Vec3.Zero;
        }

        /// Ticks the keeper has held the ball (Law 12 allows 8 s; the placeholder AI releases sooner).
        public int HoldTicks => KeeperHolding >= 0 ? Tick - _holdTick : 0;

        // ---- Tackling (M2 P5) ----

        public static float StandingReach(in PlayerAttributes a) => 0.9f + 0.5f * PlayerAttributes.N(a.StandingTackle);
        public static float SlideReach(in PlayerAttributes a) => 0.5f + 0.3f * PlayerAttributes.N(a.SlidingTackle);

        /// Angle (deg) between the opponent's facing and the direction from the opponent to the challenger.
        public float ApproachAngle(int challenger, int opponent)
        {
            Vec3 to = (Players[challenger].Pos - Players[opponent].Pos).Flat;
            if (to.Length < 1e-4f) return 0f;
            Vec3 f = Dir(Players[opponent].Heading);
            float cos = (to.X * f.X + to.Z * f.Z) / to.Length;
            return (float)Math.Acos(Math.Max(-1f, Math.Min(1f, cos))) * 57.29578f;
        }

        int NearestOpponent(int i, float within)
        {
            int best = -1; float bd = within;
            for (int j = 0; j < 22; j++)
            {
                if (Players[j].Side == Players[i].Side || _sentOff[j]) continue;
                float d = (Players[j].Pos - Players[i].Pos).Flat.Length;
                if (d <= bd) { bd = d; best = j; }
            }
            return best;
        }

        public bool Stunned(int i) => Tick < _stunUntil[i] || Tick < _slideUntil[i];
        public bool Sliding(int i) => Tick < _slideUntil[i];

        void StandingTackle(int i)
        {
            if (Tick - _lastTackleTick[i] < TackleCooldownTicks || RestartPending || BallDead || KeeperHolding >= 0) return;
            _lastTackleTick[i] = Tick;
            int target = Possessor >= 0 && Players[Possessor].Side != Players[i].Side ? Possessor : NearestOpponent(i, 1.6f);
            if (target < 0) { _stunUntil[i] = Tick + WhiffStunTicks; Events.Publish(new TackleAttempted(Tick, i, -1, false, false)); return; }
            bool fromBehind = ApproachAngle(i, target) > FromBehindDeg;
            float ballDist = (Ball.Pos - Players[i].Pos).Flat.Length;
            float body = (Players[target].Pos - Players[i].Pos).Flat.Length;
            if (fromBehind && body <= BodyContact) { Foul(i, target, false); return; }
            if (!fromBehind && ballDist <= StandingReach(Attr(i)) && Ball.Pos.Y < 0.8f)
            {
                // A side-on challenge with body contact may be judged careless (strictness setting, Law 12.1).
                float ang = ApproachAngle(i, target);
                if (ang >= SideOnDeg && body <= 0.7f && _refRng.NextFloat() < CarelessSideOnChance * RefereeStrictness) { Foul(i, target, false, true); return; }
                if (OnTouch(i, TouchKind.Play)) return;
                Vec3 to = (Players[i].Pos - Ball.Pos).Flat;
                Ball.Vel = (to.Length > 1e-3f ? to.Normalized : Dir(Players[i].Heading)) * 1.5f;
                Ball.Spin = Vec3.Cross(Vec3.Up, Ball.Vel) * (1f / Ball.Radius);
                LastTouchPlayer = i; _lastTouchDeliberate = false; _lastTouchTick[target] = Tick;
                _stunUntil[target] = Tick + TackledStunTicks;
                SetPossessor(-1);
                Events.Publish(new TackleAttempted(Tick, i, target, false, true));
                Events.Publish(new BallTouched(Tick, i, BodyPart.RightFoot, Ball.Pos, Ball.Vel));
                return;
            }
            _stunUntil[i] = Tick + WhiffStunTicks;
            Events.Publish(new TackleAttempted(Tick, i, target, false, false));
        }

        void StartSlide(int i)
        {
            if (Tick - _lastTackleTick[i] < TackleCooldownTicks || RestartPending || BallDead || KeeperHolding >= 0) return;
            _lastTackleTick[i] = Tick;
            ref var p = ref Players[i];
            float speed = Math.Max(p.Vel.Length, 5f) + 1f;
            p.Vel = Dir(p.Heading) * speed;
            _slideUntil[i] = Tick + SlideTicks;
            _stunUntil[i] = Tick + SlideTicks + SlideRecoverTicks;
            _slideTouched[i] = false;
        }

        void SlideStep(int i, float dt)
        {
            ref var p = ref Players[i];
            p.Pos += p.Vel * dt;
            p.Vel *= 1f - 1.6f * dt;
            Vec3 foot = p.Pos.Flat + Dir(p.Heading) * 0.7f;
            if (!_slideTouched[i] && Ball.Pos.Y < 0.5f && KeeperHolding < 0 && !RestartPending && (Ball.Pos.Flat - foot).Length <= SlideReach(Attr(i)))
            {
                int victim = Possessor >= 0 && Players[Possessor].Side != p.Side ? Possessor : -1;
                if (OnTouch(i, TouchKind.Play)) { _slideUntil[i] = Tick; return; }
                float h = p.Heading + _ballRng.Range(-10f, 10f) * 0.0174532925f;
                Ball.Vel = Dir(h) * (p.Vel.Length * 0.9f + 1f);
                Ball.Spin = Vec3.Cross(Vec3.Up, Ball.Vel) * (1f / Ball.Radius);
                _slideTouched[i] = true;
                LastTouchPlayer = i; _lastTouchDeliberate = false; _lastTouchTick[i] = Tick;
                if (victim >= 0) _lastTouchTick[victim] = Tick;
                SetPossessor(-1);
                Events.Publish(new TackleAttempted(Tick, i, victim, true, true));
                Events.Publish(new BallTouched(Tick, i, BodyPart.RightFoot, Ball.Pos, Ball.Vel));
            }
            for (int j = 0; j < 22; j++)
            {
                if (Players[j].Side == p.Side || Tick < _stunUntil[j] || _sentOff[j]) continue;
                if ((Players[j].Pos.Flat - foot).Length > 0.7f) continue;
                if (!_slideTouched[i] || ApproachAngle(i, j) > FromBehindDeg) { _slideUntil[i] = Tick; Foul(i, j, true, _slideTouched[i]); return; }
                _stunUntil[j] = Tick + TackledStunTicks;       // fair challenge: the opponent goes down after the ball is won
            }
        }

        public const float SideOnDeg = 70f;                // approach angle from which a won tackle with body contact may be careless
        public const float CarelessSideOnChance = 0.4f;    // × strictness

        // ---- Possession ----

        void SetPossessor(int id)
        {
            if (id == Possessor) return;
            int prev = Possessor; Possessor = id;
            Events.Publish(new PossessionChanged(Tick, id, prev));
        }

        public const float ControlledMargin = 0.5f;        // m beyond the dribble lead within which the ball is still under control

        /// Possession, dribble touches, first touches and loose-ball contests (BallControl; GDD §6).
        void Possession()
        {
            if (Possessor >= 0 && (Ball.Pos.Flat - Players[Possessor].Pos.Flat).Length > BallControl.LoseDistance) SetPossessor(-1);
            // M3: a ball within its possessor's normal lead (+0.5 m) is under control, not loose: opponents win it only
            // with a tackle. A heavy touch beyond that can be intercepted (GDD §6, Possession).
            bool controlled = Possessor >= 0 && (Ball.Pos.Flat - Players[Possessor].Pos.Flat).Length
                              <= BallControl.Lead(Players[Possessor].Vel.Length, Attr(Possessor)) + ControlledMargin;
            int best = -1; float bestScore = float.MaxValue;
            for (int i = 0; i < 22; i++)
            {
                if (Tick - _lastTouchTick[i] < BallControl.MinTouchInterval || Tick - _lastKickTick[i] < KickCooldownTicks) continue;
                if (Stunned(i) || _sentOff[i]) continue;
                if (controlled && Players[i].Side != Players[Possessor].Side) continue;
                if (RestartPending && Players[i].Side != LastRestart.Team) continue;
                if (!BallControl.InReach(Players[i].Pos, Ball)) continue;
                float rel = (Ball.Vel - Players[i].Vel).Flat.Length;
                if (i != Possessor && rel > BallControl.TrapMax(Attr(i))) continue;   // too fast to control
                float score = BallControl.ContestScore(Players[i].Pos, Ball, Attr(i));
                if (score < bestScore) { bestScore = score; best = i; }
            }
            if (best < 0) return;
            ref var p = ref Players[best];
            if (best == Possessor && p.Vel.Length < 0.5f && Ball.Vel.Flat.Length < 0.5f) return;   // standing on the ball
            // The possessor touches again only once it has caught up with the ball (ball no longer running away).
            Vec3 toBall = (Ball.Pos - p.Pos).Flat;
            if (best == Possessor && (Ball.Vel - p.Vel).X * toBall.X + (Ball.Vel - p.Vel).Z * toBall.Z > 0f) return;
            // A restart is taken with a strike, or by a human dribbling off the spot (a kick that clearly moves the ball).
            if (RestartPending && !(_human[best] && _cmd[best].Move.Length > 0.1f)) return;
            NoteRestartKick(best);
            if (OnTouch(best, TouchKind.Play)) return;                       // offside: involvement by playing the ball (every touch counts, Law 11)
            float incoming = best == Possessor ? 0f : (Ball.Vel - p.Vel).Flat.Length;
            Vec3 u = BallControl.Touch(Ball, p.Pos, p.Vel, p.Heading, Attr(best), incoming, _ballRng);
            _lastTouchTick[best] = Tick;
            LastTouchPlayer = best; _lastTouchDeliberate = false;
            SetPossessor(best);
            Events.Publish(new BallTouched(Tick, best, BodyPart.RightFoot, Ball.Pos, u));
        }

        // ---- Restarts and laws ----

        /// Law 8: kick-off from the centre mark; both teams in their own half, the kicker at the ball.
        void KickOff(TeamSide team)
        {
            if (Drill) { BallDead = _inNet = true; return; }                    // the only kick-off in a drill follows a goal
            Award(Restart.KickOff, team, new Vec3(0f, Ball.Radius, 0f));
            for (int i = 0; i < 22; i++)
            {
                ref var p = ref Players[i];
                if (_sentOff[i]) continue;
                var slot = Teams.KickOffSlot(i);
                int sgn = AttackSign(p.Side);
                p.Pos = new Vec3(slot.X * HalfLength * sgn, 0f, slot.Z * HalfWidth);
                if (p.Side == team && i % 11 == 10) p.Pos = new Vec3(-0.5f * sgn, 0f, 0f);   // the kicker
                p.Vel = Vec3.Zero; p.Heading = sgn > 0 ? 0f : 3.14159265f; p.Target = p.Pos;
                _stunUntil[i] = 0; _slideUntil[i] = 0;
            }
            PassReceiver = -1;
        }

        void Award(Restart type, TeamSide team, Vec3 spot)
        {
            if (Drill) { BallDead = true; return; }                             // the next attempt starts play, not a restart
            ClearSnapshot();
            _ifkClean = false;
            LastRestart = new RestartInfo { Type = type, Team = team, Spot = spot };
            RestartPending = true;
            KeeperHolding = -1;
            PassReceiver = -1;
            SetPossessor(-1);
            Ball.Place(spot);
        }

        /// Laws 8, 13–17: the ball is in play once it is kicked and clearly moves.
        void CheckInPlay()
        {
            if (RestartPending && ((Ball.Pos - LastRestart.Spot).Flat.Length > 0.3f || Ball.Vel.Length > 0.5f)) RestartPending = false;
        }

        /// Returns true when a goal or an out-of-play restart was awarded.
        bool Rules()
        {
            var r = Config.Rules;
            float hl = HalfLength, hw = HalfWidth, br = Ball.Radius;
            Vec3 b = Ball.Pos;
            if (RestartPending) return false;
            // Law 10: whole ball over the goal line, between the posts and under the crossbar.
            if (Math.Abs(b.X) > hl + br && Math.Abs(b.Z) < r.GoalWidth * 0.5f && b.Y < r.GoalHeight && !_ifkClean)
            {
                ResolveAdvantageBeforeRestart(TeamSide.Home, goal: true);
                int end = b.X > 0 ? 1 : -1;
                var side = AttackSign(TeamSide.Home) == end ? TeamSide.Home : TeamSide.Away;   // the team attacking that goal
                if (side == TeamSide.Home) HomeGoals++; else AwayGoals++;
                bool own = LastTouchPlayer >= 0 && Players[LastTouchPlayer].Side != side;
                Events.Publish(new GoalScored(Tick, side, LastTouchPlayer, own));
                KickOff(Other(side));                                  // Law 8: the team that conceded kicks off
                return true;
            }
            // Law 9: whole ball over the touchline or the goal line.
            bool overTouch = Math.Abs(b.Z) > hw + br;
            bool overGoal = Math.Abs(b.X) > hl + br;
            if (!overTouch && !overGoal) return false;

            float sx = b.X >= 0f ? 1f : -1f, sz = b.Z >= 0f ? 1f : -1f;
            TeamSide? toucher = LastTouchPlayer >= 0 ? Players[LastTouchPlayer].Side : (TeamSide?)null;
            // The goal line at the end sx is defended by the team attacking the other way.
            var defending = AttackSign(TeamSide.Home) == (int)sx ? TeamSide.Away : TeamSide.Home;
            Restart type; TeamSide team; Vec3 spot;
            if (overTouch)
            {
                // Law 15: throw-in to the opponents of the player who last touched the ball, where it crossed.
                // Nobody has touched it yet: the team defending that half.
                type = Restart.ThrowIn;
                team = toucher.HasValue ? Other(toucher.Value) : defending;
                spot = new Vec3(Math.Max(-hl, Math.Min(hl, b.X)), br, sz * hw);
            }
            else
            {
                var attacking = Other(defending);
                if (toucher == defending)
                {
                    // Law 17: corner kick to the attackers, from the corner area nearest the crossing point.
                    type = Restart.CornerKick; team = attacking;
                    spot = new Vec3(sx * hl, br, sz * hw);
                }
                else
                {
                    // Law 16: goal kick to the defenders, from within their goal area.
                    type = Restart.GoalKick; team = defending;
                    spot = new Vec3(sx * (hl - r.GoalAreaDepth * 0.5f), br, 0f);
                }
            }
            if (ResolveAdvantageBeforeRestart(team)) return true;                // the earlier foul is penalised instead
            Events.Publish(new BallOutOfPlay(Tick, type, team, b));
            Award(type, team, spot);
            return true;
        }

        /// Law 7: two halves of equal length (then extra time in a level knockout match); Law 8: the other team kicks off the second half and the teams change ends.
        void Clock()
        {
            PeriodTick++;
            if (Drill) return;
            if (PeriodTick < (PlayedExtraTime ? HalfTicks / 3 : HalfTicks)) return;
            PeriodTick = 0;
            if (Period == Period.FirstHalf)
            {
                Period = Period.SecondHalf;
                Events.Publish(new PeriodChanged(Tick, (byte)Period.SecondHalf));
                KickOff(TeamSide.Away);
            }
            else if (Period == Period.SecondHalf && ExtraTime && HomeGoals == AwayGoals)
            {
                Period = Period.ExtraFirst; PlayedExtraTime = true;
                Events.Publish(new PeriodChanged(Tick, (byte)Period.ExtraFirst));
                KickOff(TeamSide.Home);
            }
            else if (Period == Period.ExtraFirst)
            {
                Period = Period.ExtraSecond;
                Events.Publish(new PeriodChanged(Tick, (byte)Period.ExtraSecond));
                KickOff(TeamSide.Away);
            }
            else if (ShootoutIfLevel && HomeGoals == AwayGoals) StartShootout();
            else
            {
                Period = Period.FullTime;
                Events.Publish(new PeriodChanged(Tick, (byte)Period.FullTime));
                SetPossessor(-1);
            }
        }

        public ulong StateHash()
        {
            var h = StateHasher.Create();
            h.Add(Tick); h.Add(HomeGoals); h.Add(AwayGoals); h.Add(LastTouchPlayer); h.Add(_lastTouchDeliberate ? 1 : 0);
            h.Add((int)LastRestart.Type); h.Add((int)LastRestart.Team); h.Add(LastRestart.Spot); h.Add(RestartPending ? 1 : 0);
            h.Add((int)Period); h.Add(PeriodTick);
            h.Add(Possessor); h.Add(KeeperHolding); h.Add(_holdTick); h.Add(_handReleaser); h.Add(_handReleaseTick);
            h.Add(PassReceiver); h.Add(PassTarget); h.Add(PassTick);
            for (int i = 0; i < 22; i++)
            {
                h.Add(_lastKickTick[i]); h.Add(_lastTouchTick[i]); h.Add(_lastTackleTick[i]);
                h.Add(_stunUntil[i]); h.Add(_slideUntil[i]); h.Add(_slideTouched[i] ? 1 : 0);
            }
            for (int c = 0; c < MaxControllers; c++) { h.Add(_controlled[c]); h.Add(_controllerTeam[c]); h.Add(_lastSwitchTick[c]); h.Add((int)_prevHeld[c]); }
            h.Add(AutoSwitch ? 1 : 0); h.Add(AiEnabled ? 1 : 0); h.Add((int)Assist);
            h.Add(_rng.State); h.Add(_aiRng.State); h.Add(_ballRng.State);
            HashLaws(ref h);
            HashShootout(ref h);
            if (Drill) h.Add(BallDead ? _inNet ? 2 : 1 : 0);
            Brain.Hash(ref h);
            Ball.Hash(ref h);
            for (int i = 0; i < Players.Length; i++) { h.Add(Players[i].Pos); h.Add(Players[i].Vel); h.Add(Players[i].Heading); h.Add(Players[i].Target); }
            return h.Value;
        }
    }
}
