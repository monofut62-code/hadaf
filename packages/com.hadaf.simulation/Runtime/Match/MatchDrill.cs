using System;
using System.Collections.Generic;
using Hadaf.Sim.Events;

namespace Hadaf.Sim.Match
{
    /// Where one player of a training drill starts.
    public struct DrillPlace
    {
        public int Id; public Vec3 Pos; public float Heading;
        public DrillPlace(int id, Vec3 pos, Vec3 facing) { Id = id; Pos = pos; Vec3 d = (facing - pos).Flat; Heading = (float)Math.Atan2(d.Z, d.X); }
    }

    /// Training (M5 P8): play from a given start, with only some of the players. The game itself is the match's own; the
    /// differences are that nobody restarts play (the ball is dead until the next start) and that no half ends.
    /// What the drill asks for and how it is scored is TrainingDrill's business.
    public sealed partial class MatchSimulation
    {
        /// True from the first StartDrill.
        public bool Drill { get; private set; }
        /// The attempt is over: the ball rolls on, but nobody can play it.
        public bool BallDead { get; private set; }
        bool _inNet;
        /// Not taking part in the drill.
        public bool Absent(int i) => Drill && _sentOff[i];

        /// Puts the given players and the ball in place and takes everyone else off. May be called before the first Step and
        /// after any other; controller 0 gets <paramref name="controlled"/> (-1: keep the binding, as tests without a human do).
        public void StartDrill(IReadOnlyList<DrillPlace> places, Vec3 ball, int controlled)
        {
            Drill = true; BallDead = false; _inNet = false;
            ClearSnapshot();
            _adv.Active = false; _ifkClean = false; _handReleaser = -1;
            RestartPending = false; KeeperHolding = -1; PassReceiver = -1; LastTouchPlayer = -1; _lastTouchDeliberate = false;
            SetPossessor(-1);
            _keeper[0] = 0; _keeper[1] = 11;
            for (int i = 0; i < 22; i++)
            {
                _sentOff[i] = true; _yellows[i] = 0; _stunUntil[i] = 0; _slideUntil[i] = 0;
                Players[i].Pos = new Vec3(-8f + (i % 11) * 1.5f, 0f, -(HalfWidth + 6f)); Players[i].Vel = Vec3.Zero;
            }
            foreach (var d in places)
            {
                ref var p = ref Players[d.Id];
                _sentOff[d.Id] = false;
                p.Pos = d.Pos.Flat; p.Heading = d.Heading; p.Target = p.Pos;
            }
            Ball.Place(new Vec3(ball.X, Ball.Radius, ball.Z));
            if (controlled >= 0) SetControl(0, controlled);
        }

        /// Ends the attempt: the ball is dead from here to the next StartDrill.
        public void StopDrill()
        {
            BallDead = true; _adv.Active = false; RestartPending = false; PassReceiver = -1;
            if (KeeperHolding < 0) SetPossessor(-1);
        }

        /// The drill is over, as a match is at full time.
        public void EndDrill()
        {
            StopDrill();
            Period = Period.FullTime;
            Events.Publish(new PeriodChanged(Tick, (byte)Period.FullTime));
        }

        /// A goal leaves the ball in the net; a low ball that misses comes back off the boards.
        void BallBehindLine(bool inNet)
        {
            var r = Config.Rules;
            float s = Ball.Pos.X >= 0f ? 1f : -1f, beyond = Ball.Pos.X * s - HalfLength;
            if (inNet)
            {
                float deep = NetBottom + (NetTop - NetBottom) * Math.Min(1f, Ball.Pos.Y / r.GoalHeight) - Ball.Radius;
                if (beyond > deep && Ball.Vel.X * s > 0f) Ball.Vel = new Vec3(-0.1f * Ball.Vel.X, Math.Min(0f, Ball.Vel.Y), Ball.Vel.Z * 0.2f);
                if (Math.Abs(Ball.Pos.Z) > r.GoalWidth * 0.5f - Ball.Radius && Ball.Pos.Z * Ball.Vel.Z > 0f) Ball.Vel = new Vec3(Ball.Vel.X, Ball.Vel.Y, -0.1f * Ball.Vel.Z);
                if (Ball.Pos.Y > r.GoalHeight - Ball.Radius && Ball.Vel.Y > 0f) Ball.Vel = new Vec3(Ball.Vel.X, 0f, Ball.Vel.Z);
                return;
            }
            if (Ball.Pos.Y > BoardHeight) return;
            if (beyond > BoardDistance && Ball.Vel.X * s > 0f) Ball.Vel = new Vec3(-0.3f * Ball.Vel.X, Ball.Vel.Y, Ball.Vel.Z * 0.6f);
            if (Math.Abs(Ball.Pos.Z) - HalfWidth > BoardDistance && Ball.Pos.Z * Ball.Vel.Z > 0f) Ball.Vel = new Vec3(Ball.Vel.X * 0.6f, Ball.Vel.Y, -0.3f * Ball.Vel.Z);
        }
        /// The advertising boards (presentation builds them here): used only once the ball is dead.
        public const float BoardDistance = 3.3f, BoardHeight = 1f;
    }
}
