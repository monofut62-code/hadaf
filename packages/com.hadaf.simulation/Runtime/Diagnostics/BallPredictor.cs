using System.Collections.Generic;
using Hadaf.Sim.Ball;
using Hadaf.Sim.Data;

namespace Hadaf.Sim.Diagnostics
{
    /// Predicts the ball's free path by stepping a private copy of the ball model with the same
    /// ball tick (Physics Specification §2). The real ball is never touched, so prediction cannot
    /// change the match. Not modelled: player touches, and the restart placement after the ball
    /// leaves the pitch or a goal is scored. The prediction is therefore the path "if nobody touches it".
    public sealed class BallPredictor
    {
        readonly BallModel _ghost;
        readonly float _dt;

        public BallPredictor(SimConfig cfg, string surface = "dry")
        {
            _ghost = new BallModel(cfg, surface);
            _dt = cfg.Clock.BallDt;
        }

        /// Fills <paramref name="points"/> with the centre position at every ball step, starting with the
        /// current position, for up to <paramref name="seconds"/>; stops early once the ball is at rest.
        /// Contact points (ground bounces, woodwork, net) go to <paramref name="contacts"/> when given.
        public int Predict(BallModel ball, float seconds, List<Vec3> points, List<Vec3> contacts = null)
        {
            points.Clear(); contacts?.Clear();
            _ghost.CopyStateFrom(ball);
            points.Add(_ghost.Pos);
            int steps = (int)(seconds / _dt);
            for (int i = 0; i < steps; i++)
            {
                var c = _ghost.Step(_dt);
                points.Add(_ghost.Pos);
                if (c != BallContact.None) contacts?.Add(_ghost.LastContactPoint);
                if (_ghost.Vel.Length < 0.05f && _ghost.Pos.Y <= _ghost.Radius + 1e-3f) break;
            }
            return points.Count;
        }
    }
}
