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

    /// The restart the match is waiting for, or that was last awarded (Laws 8, 15, 16, 17).
    public struct RestartInfo
    {
        public Restart Type; public TeamSide Team; public Vec3 Spot;
    }

    /// Deterministic match simulation (M1 skeleton, M2 P0: press-edge kicks, Law-correct restarts). Owns all mutable match state.
    /// Contract: Step(frame) is the only way state changes. Same config + seed + input stream
    /// => identical state hash on every tick, with or without anyone listening to events.
    /// Players here are a locomotion placeholder; real control, rules and AI arrive in M2–M3.
    public sealed class MatchSimulation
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

        /// A player may not kick again within this many ticks of their own kick (0.25 s at 60 Hz).
        public const int KickCooldownTicks = 15;
        readonly int[] _lastKickTick = new int[22];
        readonly int[] _lastTouchTick = new int[22];

        /// The player in possession (M2 P2), or -1 when the ball is loose.
        public int Possessor { get; private set; } = -1;

        public readonly MatchTeams Teams;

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

        readonly DetRng _rng, _aiRng, _ballRng;
        const float KickReach = 0.9f;

        public MatchSimulation(SimConfig config, ulong seed, string surface = "dry", MatchTeams teams = null)
        {
            Config = config;
            Teams = teams ?? MatchTeams.Uniform(70);
            _rng = new DetRng(seed);
            _aiRng = _rng.Fork(1);
            _ballRng = _rng.Fork(2);
            Ball = new BallModel(config, surface);
            for (int i = 0; i < 22; i++)
            {
                var side = i < 11 ? TeamSide.Home : TeamSide.Away;
                int k = i % 11;
                float sx = side == TeamSide.Home ? -1f : 1f;
                var p = new Vec3(sx * (6f + (k % 4) * 10f), 0f, -24f + k * 4.8f);
                Players[i] = new PlayerState { Id = i, Side = side, Pos = p, Target = p, Heading = side == TeamSide.Home ? 0f : 3.14159265f };
            }
            for (int i = 0; i < 22; i++) { _lastKickTick[i] = -KickCooldownTicks; _lastTouchTick[i] = -BallControl.MinTouchInterval; }
            for (int c = 0; c < MaxControllers; c++) { _controlled[c] = -1; _controllerTeam[c] = -1; _lastSwitchTick[c] = -SwitchHoldTicks; }
            KickOff(TeamSide.Home);                     // first-half kick-off; the coin toss comes with the match flow (P6)
            SetControl(0, NearestToBall(TeamSide.Home, -1));   // default: controller 0 plays Home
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
                if (Players[i].Side != side || i == except || Teams.Players[i].Role == Role.GK) continue;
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
                    if (Players[i].Side != side || i == cur || Teams.Players[i].Role == Role.GK || ControllerOf(i) >= 0) continue;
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

        /// Law 8: kick-off from the centre mark.
        void KickOff(TeamSide team) => Award(Restart.KickOff, team, new Vec3(0f, Ball.Radius, 0f));

        void Award(Restart type, TeamSide team, Vec3 spot)
        {
            LastRestart = new RestartInfo { Type = type, Team = team, Spot = spot };
            SetPossessor(-1);
            Ball.Place(spot);
        }

        static TeamSide Other(TeamSide s) => s == TeamSide.Home ? TeamSide.Away : TeamSide.Home;

        /// Advance one gameplay tick (1/GameplayHz s): commands, players, ball substeps, rules.
        public void Step(InputFrame frame)
        {
            Tick++;
            float dt = Config.Clock.GameplayDt;

            UpdateControl(frame);
            for (int i = 0; i < Players.Length; i++)
            {
                bool human = _human[i]; var cmd = _cmd[i];
                Vec3 desired = human ? cmd.Move : AiDesire(ref Players[i]);
                bool sprint = !human || (cmd.Held & ActionButtons.Sprint) != 0;
                LocomotionModel.Step(ref Players[i].Pos, ref Players[i].Vel, ref Players[i].Heading, desired, sprint, Teams.Players[i].Attr, dt);
                // Kicks fire on the press (B-014) and never twice within the cooldown.
                if (human && (cmd.Held & ActionButtons.Shoot) != 0 && Tick - _lastKickTick[i] >= KickCooldownTicks)
                    TryKick(ref Players[i], cmd.Power / 255f);
            }

            for (int s = 0; s < Config.Clock.BallSubsteps; s++)
            {
                var contact = Ball.Step(Config.Clock.BallDt);
                if (contact == BallContact.Woodwork)
                    Events.Publish(new WoodworkHit(Tick, Ball.LastContactPoint, Ball.LastContactSpeed));
            }
            Possession();
            Rules();
        }

        void SetPossessor(int id)
        {
            if (id == Possessor) return;
            int prev = Possessor; Possessor = id;
            Events.Publish(new PossessionChanged(Tick, id, prev));
        }

        /// Possession, dribble touches, first touches and loose-ball contests (BallControl; GDD §6).
        void Possession()
        {
            if (Possessor >= 0 && (Ball.Pos.Flat - Players[Possessor].Pos.Flat).Length > BallControl.LoseDistance) SetPossessor(-1);
            int best = -1; float bestScore = float.MaxValue;
            for (int i = 0; i < 22; i++)
            {
                if (Tick - _lastTouchTick[i] < BallControl.MinTouchInterval || Tick - _lastKickTick[i] < KickCooldownTicks) continue;
                if (!BallControl.InReach(Players[i].Pos, Ball)) continue;
                float rel = (Ball.Vel - Players[i].Vel).Flat.Length;
                if (i != Possessor && rel > BallControl.TrapMax(Teams.Players[i].Attr)) continue;   // too fast to control
                float score = BallControl.ContestScore(Players[i].Pos, Ball, Teams.Players[i].Attr);
                if (score < bestScore) { bestScore = score; best = i; }
            }
            if (best < 0) return;
            ref var p = ref Players[best];
            // The possessor touches again only once it has caught up with the ball (ball no longer running away).
            Vec3 toBall = (Ball.Pos - p.Pos).Flat;
            if (best == Possessor && p.Vel.Length < 0.5f && Ball.Vel.Flat.Length < 0.5f) return;   // standing on the ball
            if (best == Possessor && (Ball.Vel - p.Vel).X * toBall.X + (Ball.Vel - p.Vel).Z * toBall.Z > 0f) return;
            float incoming = best == Possessor ? 0f : (Ball.Vel - p.Vel).Flat.Length;
            Vec3 u = BallControl.Touch(Ball, p.Pos, p.Vel, p.Heading, Teams.Players[best].Attr, incoming, _ballRng);
            _lastTouchTick[best] = Tick;
            LastTouchPlayer = best;
            SetPossessor(best);
            Events.Publish(new BallTouched(Tick, best, BodyPart.RightFoot, Ball.Pos, u));
        }

        Vec3 AiDesire(ref PlayerState p)
        {
            if ((p.Target - p.Pos).Flat.Length < 2f)
                p.Target = new Vec3(_aiRng.Range(-45f, 45f), 0f, _aiRng.Range(-30f, 30f));
            // Placeholder: wander between seeded random targets (exercises RNG and locomotion).
            return (p.Target - p.Pos).Flat.Normalized;
        }

        void TryKick(ref PlayerState p, float power)
        {
            Vec3 toBall = Ball.Pos.Flat - p.Pos.Flat;
            if (toBall.Length > KickReach || Ball.Pos.Y > 1.2f) return;
            float goalX = p.Side == TeamSide.Home ? Config.Rules.PitchLength * 0.5f : -Config.Rules.PitchLength * 0.5f;
            Vec3 aim = (new Vec3(goalX, 0f, _ballRng.Range(-3f, 3f)) - Ball.Pos.Flat).Normalized;
            float speed = 12f + 20f * power, elev = 0.12f + _ballRng.Range(0f, 0.1f);
            Vec3 v = (aim * (float)Math.Cos(elev) + Vec3.Up * (float)Math.Sin(elev)) * speed;
            Vec3 w = new Vec3(0f, _ballRng.Range(-8f, 8f), 0f);
            Ball.Kick(v, w, _ballRng);
            LastTouchPlayer = p.Id;
            _lastKickTick[p.Id] = Tick; _lastTouchTick[p.Id] = Tick;
            SetPossessor(-1);
            Events.Publish(new ShotTaken(Tick, p.Id, Ball.Pos, v, w));
            Events.Publish(new BallTouched(Tick, p.Id, BodyPart.RightFoot, Ball.Pos, v));
        }

        void Rules()
        {
            var r = Config.Rules;
            float hl = r.PitchLength * 0.5f, hw = r.PitchWidth * 0.5f, br = Ball.Radius;
            Vec3 b = Ball.Pos;
            // Law 10: whole ball over the goal line, between the posts and under the crossbar.
            if (Math.Abs(b.X) > hl + br && Math.Abs(b.Z) < r.GoalWidth * 0.5f && b.Y < r.GoalHeight)
            {
                var side = b.X > 0 ? TeamSide.Home : TeamSide.Away;   // Home attacks +X, Away attacks -X
                if (side == TeamSide.Home) HomeGoals++; else AwayGoals++;
                bool own = LastTouchPlayer >= 0 && Players[LastTouchPlayer].Side != side;
                Events.Publish(new GoalScored(Tick, side, LastTouchPlayer, own));
                KickOff(Other(side));                                  // Law 8: the team that conceded kicks off
                return;
            }
            // Law 9: whole ball over the touchline or the goal line.
            bool overTouch = Math.Abs(b.Z) > hw + br;
            bool overGoal = Math.Abs(b.X) > hl + br;
            if (!overTouch && !overGoal) return;

            float sx = b.X >= 0f ? 1f : -1f, sz = b.Z >= 0f ? 1f : -1f;
            TeamSide? toucher = LastTouchPlayer >= 0 ? Players[LastTouchPlayer].Side : (TeamSide?)null;
            Restart type; TeamSide team; Vec3 spot;
            if (overTouch)
            {
                // Law 15: throw-in to the opponents of the player who last touched the ball, where it crossed.
                // Nobody has touched it yet (not reachable from a kick-off today): the team defending that half.
                type = Restart.ThrowIn;
                team = toucher.HasValue ? Other(toucher.Value) : (sx > 0 ? TeamSide.Away : TeamSide.Home);
                spot = new Vec3(Math.Max(-hl, Math.Min(hl, b.X)), br, sz * hw);
            }
            else
            {
                // The goal line at +X is defended by Away, at -X by Home.
                var defending = sx > 0 ? TeamSide.Away : TeamSide.Home;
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
            Events.Publish(new BallOutOfPlay(Tick, type, team, b));
            Award(type, team, spot);
        }

        public ulong StateHash()
        {
            var h = StateHasher.Create();
            h.Add(Tick); h.Add(HomeGoals); h.Add(AwayGoals); h.Add(LastTouchPlayer);
            h.Add((int)LastRestart.Type); h.Add((int)LastRestart.Team); h.Add(LastRestart.Spot);
            for (int i = 0; i < 22; i++) { h.Add(_lastKickTick[i]); h.Add(_lastTouchTick[i]); }
            h.Add(Possessor);
            for (int c = 0; c < MaxControllers; c++) { h.Add(_controlled[c]); h.Add(_controllerTeam[c]); h.Add(_lastSwitchTick[c]); h.Add((int)_prevHeld[c]); }
            h.Add(AutoSwitch ? 1 : 0);
            h.Add(_rng.State); h.Add(_aiRng.State); h.Add(_ballRng.State);
            Ball.Hash(ref h);
            for (int i = 0; i < Players.Length; i++) { h.Add(Players[i].Pos); h.Add(Players[i].Vel); h.Add(Players[i].Heading); h.Add(Players[i].Target); }
            return h.Value;
        }
    }
}
