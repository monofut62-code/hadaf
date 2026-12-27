using System;
using System.Collections.Generic;

namespace Hadaf.Street
{
    /// The net of one goal as knots and cords with weight: it hangs from the posts, the bar and two stays, the ball runs into it, stretches it, is thrown back by it and drops.
    /// Only for the eye: the simulation has given the goal by then. In the goal's own axes: x into the goal, y up, z along the line. No Unity in here, so that it can be tried alone.
    public sealed class NetCloth
    {
        public readonly float[] X, Y, Z; readonly float[] _px, _py, _pz, _w; public readonly int[] A, B; readonly float[] _long; public readonly int Knots, Cords;
        /// The ball, while it is in there.
        public float Bx, By, Bz, Vx, Vy, Vz; public bool Has, Awake; readonly float _r, _gw, _gh, _d; float _rest, _over, _in, _h = Slow;
        const float Slow = 1f / 240f, Quick = 1f / 960f, KnotWeight = 0.012f, BallWeight = 0.43f, Slack = 1.035f; const int Rounds = 5;

        public NetCloth(float halfWidth, float height, float depth, float cell, float ball)
        {
            _r = ball; _gw = halfWidth; _gh = height; _d = depth; int nz = (int)Math.Round(2 * halfWidth / cell), ny = (int)Math.Round(height / cell), nd = Math.Max(3, (int)Math.Round(depth / cell));
            var x = new List<float>(); var y = new List<float>(); var z = new List<float>(); var w = new List<float>(); var a = new List<int>(); var b = new List<int>(); var at = new Dictionary<(int, int, int), int>();
            int K(int i, int j, int k)
            {
                if (at.TryGetValue((i, j, k), out int n)) return n; n = at[(i, j, k)] = x.Count; x.Add(depth * i / nd); y.Add(height * j / ny); z.Add(-halfWidth + 2 * halfWidth * k / nz);
                // Tied to the posts, the bar and the ground, and held up at the two corners behind.
                bool tied = i == 0 || j == 0 || i == nd && j == ny && (k == 0 || k == nz); w.Add(tied ? 0f : 1f / KnotWeight); return n;
            }
            void L(int p, int q) { a.Add(p); b.Add(q); }
            for (int j = 0; j <= ny; j++) for (int k = 0; k <= nz; k++) { int n = K(nd, j, k); if (k > 0) L(K(nd, j, k - 1), n); if (j > 0) L(K(nd, j - 1, k), n); }                    // behind
            for (int i = 1; i <= nd; i++) for (int k = 0; k <= nz; k++) { int n = K(i, ny, k); L(K(i - 1, ny, k), n); if (k > 0 && i < nd) L(K(i, ny, k - 1), n); }                       // over
            foreach (int k in new[] { 0, nz }) for (int i = 1; i <= nd; i++) for (int j = 0; j < ny; j++) { int n = K(i, j, k); L(K(i - 1, j, k), n); if (i < nd) L(n, K(i, j + 1, k)); }  // beside
            X = x.ToArray(); Y = y.ToArray(); Z = z.ToArray(); _w = w.ToArray(); A = a.ToArray(); B = b.ToArray(); Knots = X.Length; Cords = A.Length; _px = (float[])X.Clone(); _py = (float[])Y.Clone(); _pz = (float[])Z.Clone(); _long = new float[Cords];
            for (int i = 0; i < Cords; i++) { float dx = X[A[i]] - X[B[i]], dy = Y[A[i]] - Y[B[i]], dz = Z[A[i]] - Z[B[i]]; _long[i] = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz) * Slack; }
            for (int i = 0; i < 260; i++) Once(0.96f); Awake = false;
        }

        /// The ball comes in: where, and how fast.
        public void Enter(float x, float y, float z, float vx, float vy, float vz) { Bx = x; By = y; Bz = z; Vx = vx; Vy = vy; Vz = vz; Has = Awake = true; _rest = 3.5f; _over = 0f; _in = 0f; Pace(Quick); }
        /// Short steps while the ball strikes, longer ones after it. A knot's speed is kept as the way it went in one step.
        void Pace(float h) { if (h == _h) return; float k = h / _h; _h = h; for (int i = 0; i < Knots; i++) { _px[i] = X[i] - (X[i] - _px[i]) * k; _py[i] = Y[i] - (Y[i] - _py[i]) * k; _pz[i] = Z[i] - (Z[i] - _pz[i]) * k; } }
        public void Leave() { if (!Has) return; Has = false; _rest = 1.5f; }

        public void Move(float dt)
        {
            if (!Awake) return; _over = Math.Min(_over + dt, 0.05f); while (_over >= _h) { _over -= _h; _in += _h; if (_in > 0.13f) Pace(Slow); Once(_h == Slow ? 0.992f : 0.998f); }
            _rest -= dt; if (_rest <= 0f) Awake = false;
        }

        void Once(float keep)
        {
            float Step = _h, fall = 9.81f * Step * Step;
            for (int i = 0; i < Knots; i++)
            {
                if (_w[i] == 0f) continue; float x = X[i], y = Y[i], z = Z[i]; X[i] += (x - _px[i]) * keep; Y[i] += (y - _py[i]) * keep - fall; Z[i] += (z - _pz[i]) * keep; _px[i] = x; _py[i] = y; _pz[i] = z; if (Y[i] < 0.004f) Y[i] = 0.004f;
            }
            float ox = Bx, oy = By, oz = Bz; if (Has) { Vy -= 9.81f * Step; Bx += Vx * Step; By += Vy * Step; Bz += Vz * Step; }
            float pace = (float)Math.Sqrt(Vx * Vx + Vy * Vy + Vz * Vz), ux = 0f, uy = 0f, uz = 0f; if (Has && pace > 9f) { ux = Vx / pace; uy = Vy / pace; uz = Vz / pace; }
            const float wb = 1f / BallWeight; float far = _r + 0.004f;
            int touched = 0;
            for (int round = 0; round < Rounds; round++)
            {
                // A cord pulls, and never pushes.
                for (int i = 0; i < Cords; i++)
                {
                    int a = A[i], b = B[i]; float w = _w[a] + _w[b]; if (w == 0f) continue; float dx = X[b] - X[a], dy = Y[b] - Y[a], dz = Z[b] - Z[a], l2 = dx * dx + dy * dy + dz * dz, l = _long[i]; if (l2 <= l * l) continue;
                    float s = (float)Math.Sqrt(l2), k = (s - l) / (s * w), ka = k * _w[a], kb = k * _w[b]; X[a] += dx * ka; Y[a] += dy * ka; Z[a] += dz * ka; X[b] -= dx * kb; Y[b] -= dy * kb; Z[b] -= dz * kb;
                }
                if (!Has) continue;
                for (int i = 0; i < Knots; i++)
                {
                    float dx = X[i] - Bx; if (dx > far || dx < -far) continue; float dy = Y[i] - By, dz = Z[i] - Bz, l2 = dx * dx + dy * dy + dz * dz; if (l2 >= far * far || l2 < 1e-8f) continue;
                    if (dx * ux + dy * uy + dz * uz < 0f && _w[i] > 0f)
                    {
                        // Overtaken in one step: the cord is taken along on the front of the ball, not let past.
                        float back = -2f * (dx * ux + dy * uy + dz * uz); X[i] += ux * back; Y[i] += uy * back; Z[i] += uz * back; dx += ux * back; dy += uy * back; dz += uz * back;
                    }
                    float s = (float)Math.Sqrt(l2), k = (far - s) / (s * (_w[i] + wb)); X[i] += dx * k * _w[i]; Y[i] += dy * k * _w[i]; Z[i] += dz * k * _w[i]; Bx -= dx * k * wb; By -= dy * k * wb; Bz -= dz * k * wb; touched++;
                }
                if (By < _r) By = _r;
            }
            if (!Has) return;
            // The hardest shots: past this the cords have no more to give, whatever the rounds above left.
            const float give = 0.38f; Bx = Math.Min(Bx, _d + give); By = Math.Min(By, _gh + give * 0.7f); if (Bx > 0.15f) Bz = Math.Clamp(Bz, -_gw - give, _gw + give);
            float vx = (Bx - ox) / Step, vy = (By - oy) / Step, vz = (Bz - oz) / Step; bool ground = By <= _r + 0.001f; if (ground && Vy < -0.8f) vy = -Vy * 0.45f; float drag = (ground ? 1f - 1.9f * Step : 1f) / (1f + 1.2f * Step * touched);              // cords rubbing along the leather take the pace off it
            Vx = vx * drag; Vy = vy; Vz = vz * drag;
        }
    }
}
