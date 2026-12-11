using System;
using Hadaf.Sim.Ball;
using Hadaf.Sim.Data;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;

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
        readonly ActionButtons[] _prevHeld = new ActionButtons[22];
        readonly int[] _lastKickTick = new int[22];

        readonly DetRng _rng, _aiRng, _ballRng;
        const float TopSpeed = 8.5f, Accel = 6f, KickReach = 0.9f;

        public MatchSimulation(SimConfig config, ulong seed, string surface = "dry")
        {
            Config = config;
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
            for (int i = 0; i < 22; i++) _lastKickTick[i] = -KickCooldownTicks;
            KickOff(TeamSide.Home);                     // first-half kick-off; the coin toss comes with the match flow (P6)
        }

        /// Law 8: kick-off from the centre mark.
        void KickOff(TeamSide team) => Award(Restart.KickOff, team, new Vec3(0f, Ball.Radius, 0f));

        void Award(Restart type, TeamSide team, Vec3 spot)
        {
            LastRestart = new RestartInfo { Type = type, Team = team, Spot = spot };
            Ball.Place(spot);
        }

        static TeamSide Other(TeamSide s) => s == TeamSide.Home ? TeamSide.Away : TeamSide.Home;

        /// Advance one gameplay tick (1/GameplayHz s): commands, players, ball substeps, rules.
        public void Step(InputFrame frame)
        {
            Tick++;
            float dt = Config.Clock.GameplayDt;

            for (int i = 0; i < Players.Length; i++)
            {
                PlayerCommand cmd = default; bool human = false;
                if (frame != null)
                    foreach (var c in frame.Commands)
                        if (c.Controller == i) { cmd = c; human = true; break; }
                Vec3 desired = human ? cmd.Move : AiDesire(ref Players[i]);
                Locomote(ref Players[i], desired, (cmd.Held & ActionButtons.Sprint) != 0 || !human, dt);
                // A kick fires on the press, not while the button is held (B-014), and never twice
                // within the cooldown, so one ball contact produces exactly one ShotTaken.
                var pressed = cmd.Held & ~_prevHeld[i];
                _prevHeld[i] = cmd.Held;
                if (human && (pressed & ActionButtons.Shoot) != 0 && Tick - _lastKickTick[i] >= KickCooldownTicks)
                    TryKick(ref Players[i], cmd.Power / 255f);
            }

            for (int s = 0; s < Config.Clock.BallSubsteps; s++)
            {
                var contact = Ball.Step(Config.Clock.BallDt);
                if (contact == BallContact.Woodwork)
                    Events.Publish(new WoodworkHit(Tick, Ball.LastContactPoint, Ball.LastContactSpeed));
            }
            Rules();
        }

        Vec3 AiDesire(ref PlayerState p)
        {
            if ((p.Target - p.Pos).Flat.Length < 2f)
                p.Target = new Vec3(_aiRng.Range(-45f, 45f), 0f, _aiRng.Range(-30f, 30f));
            // Placeholder: wander between seeded random targets (exercises RNG and locomotion).
            return (p.Target - p.Pos).Flat.Normalized;
        }

        static void Locomote(ref PlayerState p, Vec3 desired, bool sprint, float dt)
        {
            float want = Math.Min(desired.Length, 1f) * (sprint ? TopSpeed : TopSpeed * 0.7f);
            float speed = p.Vel.Length;
            speed += Math.Max(-Accel * 1.5f * dt, Math.Min(Accel * dt, want - speed));
            if (desired.LengthSq > 0.01f)
            {
                float target = (float)Math.Atan2(desired.Z, desired.X);
                float rate = (720f + (200f - 720f) * Math.Min(speed / TopSpeed, 1f)) * 0.0174532925f;
                float diff = (float)Math.IEEERemainder(target - p.Heading, 2.0 * Math.PI);
                p.Heading += Math.Max(-rate * dt, Math.Min(rate * dt, diff));
                speed *= 1f - Math.Min(Math.Abs(diff) / 3.14159265f, 1f) * 0.6f * dt * 4f;
            }
            p.Vel = new Vec3((float)Math.Cos(p.Heading), 0f, (float)Math.Sin(p.Heading)) * Math.Max(speed, 0f);
            p.Pos += p.Vel * dt;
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
            _lastKickTick[p.Id] = Tick;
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
            for (int i = 0; i < 22; i++) { h.Add((int)_prevHeld[i]); h.Add(_lastKickTick[i]); }
            h.Add(_rng.State); h.Add(_aiRng.State); h.Add(_ballRng.State);
            Ball.Hash(ref h);
            for (int i = 0; i < Players.Length; i++) { h.Add(Players[i].Pos); h.Add(Players[i].Vel); h.Add(Players[i].Heading); h.Add(Players[i].Target); }
            return h.Value;
        }
    }
}
