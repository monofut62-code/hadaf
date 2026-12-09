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

    /// Deterministic match simulation skeleton (M1). Owns all mutable match state.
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
            KickOff();
        }

        void KickOff() => Ball.Place(new Vec3(0f, Ball.Radius, 0f));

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
                if (human && (cmd.Held & ActionButtons.Shoot) != 0) TryKick(ref Players[i], cmd.Power / 255f);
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
                var side = b.X > 0 ? TeamSide.Home : TeamSide.Away;
                if (side == TeamSide.Home) HomeGoals++; else AwayGoals++;
                bool own = LastTouchPlayer >= 0 && Players[LastTouchPlayer].Side != side;
                Events.Publish(new GoalScored(Tick, side, LastTouchPlayer, own));
                KickOff();
                return;
            }
            // Law 9: whole ball over the goal line or touchline.
            if (Math.Abs(b.X) > hl + br + 0.01f || Math.Abs(b.Z) > hw + br)
            {
                var restart = Math.Abs(b.Z) > hw + br ? Restart.ThrowIn : Restart.GoalKick;
                Events.Publish(new BallOutOfPlay(Tick, restart, TeamSide.Home, b));
                Ball.Place(new Vec3(Math.Max(-hl + 5f, Math.Min(hl - 5f, b.X)) * 0.5f, br, Math.Max(-hw + 2f, Math.Min(hw - 2f, b.Z)) * 0.5f));
            }
        }

        public ulong StateHash()
        {
            var h = StateHasher.Create();
            h.Add(Tick); h.Add(HomeGoals); h.Add(AwayGoals); h.Add(LastTouchPlayer);
            h.Add(_rng.State); h.Add(_aiRng.State); h.Add(_ballRng.State);
            Ball.Hash(ref h);
            for (int i = 0; i < Players.Length; i++) { h.Add(Players[i].Pos); h.Add(Players[i].Vel); h.Add(Players[i].Heading); h.Add(Players[i].Target); }
            return h.Value;
        }
    }
}
