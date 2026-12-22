using System;
using System.Linq;
using Hadaf.Animation;
using Hadaf.Sim;
using Hadaf.Sim.Data;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;
using Hadaf.Sim.Training;
using UnityEngine;

namespace Hadaf.Presentation
{
    /// Graybox view of a MatchSimulation: pitch, goal frames, 22 players, ball.
    /// Reads simulation state only. Capture() after each simulation tick; Render(alpha)
    /// each frame interpolates between the last two ticks (Fix Your Timestep).
    /// Players are capsules, or with "-characters ref" the M4 reference character (CharacterSet, a local asset;
    /// when it is missing the view falls back to capsules and says so in the log).
    public sealed class MatchView : MonoBehaviour
    {
        public Material PitchMaterial, BallMaterial, HomeMaterial, AwayMaterial, FrameMaterial;
        /// Ring under the human-controlled player (M2 P8); optional.
        public Material MarkerMaterial;
        public Material CrowdMaterial;   // URP Lit, alpha-tested (PlayerBuild: Mat_Crowd); the crowd is skipped without it
        Transform _marker;
        int _markerTarget = -1;

        MatchSimulation _sim;
        Transform _ball;
        Transform[] _players;
        Vector3[] _prev, _cur;          // index 0..21 players, 22 ball
        float[] _hPrev, _hCur;
        Vector3[] _vPrev, _vCur;        // player velocities (animated characters only)
        CharacterAnimator[] _anim;      // null with capsules
        CharacterSet _set;
        float _bodyLift = 0.9f;         // capsule centre above the ground; 0 for characters (origin at the feet)

        double _lastViewTime = -1;
        /// Game time that passed between the last two Render calls (s); drives the character animation.
        public float FrameGameDt { get; private set; }

        /// True when the players are drawn as the reference character.
        public bool Characters => _anim != null;

        /// "-characters ref" on the command line.
        /// T8 kits (fictional Hadaf sides): shirt, trim (collar, cuffs, side panels, stripes, sock band), shorts, socks.
        /// Second is the pattern's other colour.
        public struct Kit { public Color32 Shirt, Trim, Shorts, Socks, Second; public KitPattern Pattern; }
        static readonly Kit[] GrayboxKits =
        {
            new Kit { Shirt = new Color32(22, 58, 150, 255), Trim = new Color32(240, 240, 236, 255), Shorts = new Color32(240, 240, 236, 255), Socks = new Color32(22, 58, 150, 255) },   // home
            new Kit { Shirt = new Color32(40, 150, 70, 255), Trim = new Color32(20, 22, 24, 255), Shorts = new Color32(20, 22, 24, 255), Socks = new Color32(40, 150, 70, 255) },      // home keeper
            new Kit { Shirt = new Color32(238, 238, 232, 255), Trim = new Color32(150, 24, 40, 255), Shorts = new Color32(150, 24, 40, 255), Socks = new Color32(238, 238, 232, 255) }, // away
            new Kit { Shirt = new Color32(245, 140, 20, 255), Trim = new Color32(20, 22, 24, 255), Shorts = new Color32(20, 22, 24, 255), Socks = new Color32(245, 140, 20, 255) },    // away keeper
            new Kit { Shirt = new Color32(38, 38, 44, 255), Trim = new Color32(228, 186, 58, 255), Shorts = new Color32(24, 24, 28, 255), Socks = new Color32(24, 24, 28, 255) },      // referee
        };
        /// The kits of the match being shown: home, home keeper, away, away keeper, referee. Set before Bind.
        public static Kit[] Kits { get; private set; } = GrayboxKits;
        public static void SetKits(Kit[] kits) => Kits = kits;
        /// Null: the two graybox sides' kits.
        public static void SetKits(ClubKit[] kits)
        {
            Color32 C(KitColour c) => new Color32(c.R, c.G, c.B, 255);
            Kits = kits == null ? GrayboxKits : kits.Select(k => new Kit { Shirt = C(k.Shirt), Trim = C(k.Trim), Shorts = C(k.Shorts), Socks = C(k.Socks), Second = C(k.Second), Pattern = k.Pattern }).ToArray();
        }
        KitPainter _painter;

        /// Shirt names, set by the mode before Bind (player index -> printed name); null = no names.
        public Func<int, string> ShirtName;

        /// Draw the reference character when the flag is absent (matches started from the menu).
        public static bool DefaultCharacters;
        /// Training is played without a crowd.
        public static bool EmptyStands;

        public static bool CharactersRequested()
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++)
                if (string.Equals(a[i], "-characters", StringComparison.OrdinalIgnoreCase)) return string.Equals(a[i + 1], "ref", StringComparison.OrdinalIgnoreCase);
            return DefaultCharacters;
        }

        public Transform Ball => _ball;
        public MatchSimulation Simulation => _sim;        // read-only access for debug overlays

        public static Vector3 ToUnity(Vec3 v) => new Vector3(v.X, v.Y, v.Z);

        public void Bind(MatchSimulation sim)
        {
            _sim = sim;
            var rules = sim.Config.Rules;
            BuildPitch(rules);
            BuildGoals(sim);
            var unlit = MarkerMaterial ? MarkerMaterial.shader : Shader.Find("Universal Render Pipeline/Unlit");
            string look = LookSettings.Lighting == "" ? "day" : LookSettings.Lighting;
            if (!Stadium.Disabled() && unlit)
            {
                Stadium.Build(transform, rules.PitchLength, rules.PitchWidth, PitchMaterial.shader, unlit, look == "evening" || look == "night", EmptyStands ? null : CrowdMaterial);
                Light sun = null;
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional && l.shadows != LightShadows.None) { sun = l; break; }
                // The sky's sun sits where the scene's sun light comes from (at night: the moonless sky, sun unused).
                Sky.Build(transform, look, sun ? -sun.transform.forward : new Vector3(0.3f, 0.6f, 0.7f), unlit);
            }
            _set = null; _kickShown = -1;
            _players = new Transform[sim.Players.Length];
            _anim = null; _bodyLift = 0.9f;
            CharacterSet set = null;
            if (CharactersRequested())
            {
                set = CharacterSet.LoadRef();
                Debug.Log(set ? $"HADAF_CHARACTERS mode=ref model={set.Model.name} clips={set.Forward.Length + 3}"
                              : "HADAF_CHARACTERS mode=ref missing: no CharacterSet in Resources (run tools/ci/run-characterlab.ps1); using capsules");
            }
            _set = set;
            if (set)
            {
                _painter = new KitPainter(Kits);
                _anim = new CharacterAnimator[_players.Length];
                _bodyLift = 0f;
            }
            for (int i = 0; i < _players.Length; i++)
            {
                if (set)
                {
                    var c = Instantiate(set.Model, transform, false);
                    c.name = "Player" + i;
                    _painter.ApplyKit(c, set, (sim.Players[i].Side == Sim.Events.TeamSide.Home ? 0 : 2) + (i % 11 == 0 ? 1 : 0),
                             sim.Teams.Players[i].Number > 0 ? sim.Teams.Players[i].Number : i % 11 + 1, ShirtName?.Invoke(i));
                    _anim[i] = c.AddComponent<CharacterAnimator>();
                    _anim[i].Init(set);
                    _players[i] = c.transform;
                    continue;
                }
                var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(go.GetComponent<Collider>());
                go.name = "Player" + i;
                go.transform.SetParent(transform, false);
                go.transform.localScale = new Vector3(0.5f, 0.9f, 0.5f);             // 1.8 m tall
                go.GetComponent<Renderer>().sharedMaterial = sim.Players[i].Side == Sim.Events.TeamSide.Home ? HomeMaterial : AwayMaterial;
                if (Kits != GrayboxKits) go.GetComponent<Renderer>().material.color = Kits[(i < 11 ? 0 : 2) + (i % 11 == 0 ? 1 : 0)].Shirt;
                _players[i] = go.transform;
            }
            _referee = null; _refAnim = null;
            if (set)
            {
                // The referee: the simulation moves it (Laws: RefereePos); here it is only drawn.
                var rc = Instantiate(set.Model, transform, false);
                rc.name = "Referee";
                _painter.ApplyKit(rc, set, 4, 0, null);
                _refAnim = rc.AddComponent<CharacterAnimator>();
                _refAnim.Init(set);
                _referee = rc.transform;
            }
            var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(b.GetComponent<Collider>());
            b.name = "Ball";
            b.transform.SetParent(transform, false);
            b.transform.localScale = Vector3.one * rules.BallRadius * 2f;
            var bm = new Material(BallMaterial); bm.SetColor("_BaseColor", Color.white); bm.SetTexture("_BaseMap", BallTexture());
            b.GetComponent<Renderer>().sharedMaterial = bm;
            _ballR = rules.BallRadius; _ballOmega = Vector3.zero;
            _ball = b.transform;

            if (MarkerMaterial)
            {
                var m = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(m.GetComponent<Collider>());
                m.name = "ControlledMarker";
                m.transform.SetParent(transform, false);
                m.transform.localScale = new Vector3(1.3f, 0.01f, 1.3f);
                m.GetComponent<Renderer>().sharedMaterial = MarkerMaterial;
                m.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _marker = m.transform;
            }

            int n = _players.Length + 1;
            _prev = new Vector3[n]; _cur = new Vector3[n]; _hPrev = new float[n]; _hCur = new float[n];
            _vPrev = new Vector3[n]; _vCur = new Vector3[n];
            Capture(); Capture();
            Render(1f);
        }

        // ---- instant replays: the view's own state per tick, for the last BufTicks ticks (presentation only;
        // the animation is driven by velocity and game time, so playing these back looks the same as live).
        const int BufTicks = 60 * 12;
        Vector3[] _bufPos, _bufVel; float[] _bufHead; Vector3[] _bufRef; int[] _bufTick;
        int _viewTick, _bufNewest = -1, _bufFirst;
        public bool InReplay { get; private set; }
        /// Oldest and newest ticks held for replays (-1 when empty).
        public int ReplayOldest => _bufNewest < 0 ? -1 : Mathf.Max(_bufNewest - BufTicks + 1, _bufFirst);
        public int ReplayNewest => _bufNewest;
        public Transform PlayerTransform(int i) => _players != null && i >= 0 && i < _players.Length ? _players[i] : null;
        /// The ball's position at a buffered tick (view space), for replay cameras.
        public Vector3 BufferedBall(int tick) => _bufPos[(tick % BufTicks) * (_players.Length + 1) + _players.Length];

        void Store(int tick)
        {
            int n = _players.Length + 1;
            if (_bufPos == null || _bufPos.Length != BufTicks * n)
            {
                _bufPos = new Vector3[BufTicks * n]; _bufVel = new Vector3[BufTicks * n]; _bufHead = new float[BufTicks * n];
                _bufRef = new Vector3[BufTicks]; _bufTick = new int[BufTicks];
                for (int k = 0; k < BufTicks; k++) _bufTick[k] = -1;
                _bufNewest = -1; _bufFirst = tick;
            }
            int b = tick % BufTicks;
            System.Array.Copy(_cur, 0, _bufPos, b * n, n); System.Array.Copy(_vCur, 0, _bufVel, b * n, n); System.Array.Copy(_hCur, 0, _bufHead, b * n, n);
            _bufRef[b] = _refCur; _bufTick[b] = tick;
            _bufNewest = tick;
        }

        /// Replay: show the buffered state of `tick` as the newest captured state (call once per tick, in order).
        public void ReplayCapture(int tick)
        {
            int n = _players.Length + 1, b = tick % BufTicks;
            if (_bufTick == null || _bufTick[b] != tick) return;
            if (!InReplay) { InReplay = true; _lastViewTime = -1; }
            System.Array.Copy(_cur, _prev, n); System.Array.Copy(_hCur, _hPrev, n); System.Array.Copy(_vCur, _vPrev, n);
            System.Array.Copy(_bufPos, b * n, _cur, 0, n); System.Array.Copy(_bufVel, b * n, _vCur, 0, n); System.Array.Copy(_bufHead, b * n, _hCur, 0, n);
            _refPrev = _refCur; _refCur = _bufRef[b];
            _viewTick = tick;
        }

        /// Back to the live match after a replay (the state jumps to the simulation's current tick).
        public void EndReplay()
        {
            if (!InReplay) return;
            InReplay = false;
            Capture(); Capture();
            _lastViewTime = -1;
        }

        public void Capture()
        {
            for (int i = 0; i < _players.Length; i++)
            {
                _prev[i] = _cur[i]; _hPrev[i] = _hCur[i];
                _cur[i] = ToUnity(_sim.Players[i].Pos) + Vector3.up * _bodyLift;
                _hCur[i] = _sim.Players[i].Heading;
                _vPrev[i] = _vCur[i]; _vCur[i] = ToUnity(_sim.Players[i].Vel);
            }
            int bi = _players.Length;
            _prev[bi] = _cur[bi];
            _cur[bi] = ToUnity(_sim.Ball.Pos);
            _refPrev = _refCur; _refCur = ToUnity(_sim.RefereePos); _refCur.y = 0f;
            _viewTick = _sim.Tick;
            Store(_sim.Tick);
        }

        Transform _referee; CharacterAnimator _refAnim; Vector3 _refPrev, _refCur; float _refYaw;

        /// Referee: interpolated position; faces the ball (turning at most 300 deg/s); the gait follows its travel,
        /// so it walks, runs, backpedals or side-steps as it moves relative to where it looks.
        void RenderReferee(float alpha)
        {
            if (!_referee) return;
            if (_sim.Drill) { if (_referee.gameObject.activeSelf) _referee.gameObject.SetActive(false); return; }
            var p = Vector3.LerpUnclamped(_refPrev, _refCur, alpha);
            _referee.localPosition = p;
            var toBall = _ball.localPosition - p; toBall.y = 0f;
            if (toBall.sqrMagnitude > 0.01f)
            {
                float want = Mathf.Atan2(toBall.x, toBall.z) * Mathf.Rad2Deg;
                _refYaw = Mathf.MoveTowardsAngle(_refYaw, want, 300f * FrameGameDt);
            }
            _referee.localRotation = Quaternion.Euler(0f, _refYaw, 0f);
            var v = (_refCur - _refPrev) / (float)_sim.Config.Clock.GameplayDt;
            _refAnim.SetVelocity(transform.TransformDirection(v));
            _refAnim.Advance(FrameGameDt);
        }

        public void Render(float alpha)
        {
            double viewTime = (_viewTick - 1 + alpha) * (double)_sim.Config.Clock.GameplayDt;   // time of the interpolated state
            FrameGameDt = _lastViewTime < 0 ? 0f : Mathf.Max(0f, (float)(viewTime - _lastViewTime));
            _lastViewTime = viewTime;
            for (int i = 0; i < _players.Length; i++)
            {
                if (_sim.Drill)
                {
                    bool on = !_sim.Absent(i);
                    if (_players[i].gameObject.activeSelf != on) _players[i].gameObject.SetActive(on);
                    if (!on) continue;
                }
                _players[i].localPosition = Vector3.LerpUnclamped(_prev[i], _cur[i], alpha);
                float h = Mathf.LerpAngle(_hPrev[i] * Mathf.Rad2Deg, _hCur[i] * Mathf.Rad2Deg, alpha);
                _players[i].localRotation = Quaternion.Euler(0f, 90f - h, 0f);    // heading 0 = +X
                if (_anim != null)
                {
                    ShootoutAction(i, (float)(viewTime / _sim.Config.Clock.GameplayDt));
                    _anim[i].SetVelocity(transform.TransformDirection(Vector3.LerpUnclamped(_vPrev[i], _vCur[i], alpha)));
                    _anim[i].Advance(FrameGameDt);
                }
            }
            int bi = _players.Length;
            _ball.localPosition = Vector3.LerpUnclamped(_prev[bi], _cur[bi], alpha);
            // Visual roll only: on the ground the ball rolls without slipping along its travel; in the air it keeps
            // its last spin. Nothing is read back by the simulation.
            if (FrameGameDt > 0f)
            {
                Vector3 v = (_cur[bi] - _prev[bi]) / (float)_sim.Config.Clock.GameplayDt; v.y = 0f;
                if (_ball.localPosition.y < _ballR + 0.05f) _ballOmega = Vector3.Cross(Vector3.up, v) / _ballR;
                float w = _ballOmega.magnitude;
                if (w > 1e-3f) _ball.localRotation = Quaternion.AngleAxis(w * FrameGameDt * Mathf.Rad2Deg, _ballOmega / w) * _ball.localRotation;
            }
            // A caught penalty is drawn in his gloves (the simulation holds it over his feet).
            if (_anim != null && _sim.Period == Period.Shootout && _sim.KeeperHolding >= 0) _ball.position = _anim[_sim.KeeperHolding].Hands + _players[_sim.KeeperHolding].forward * 0.08f;
            RenderReferee(alpha);
            if (_aim) _aim.gameObject.SetActive(_aimAt.HasValue);
            if (_aim && _aimAt.HasValue) _aim.localPosition = _aimAt.Value;
            if (_marker)
            {
                _marker.gameObject.SetActive(_markerTarget >= 0);
                if (_markerTarget >= 0) { var p = _players[_markerTarget].localPosition; _marker.localPosition = new Vector3(p.x, 0.02f, p.z); }
            }
            if (_targetRing && _drillTarget >= 0) { var p = _players[_drillTarget].localPosition; _targetRing.localPosition = new Vector3(p.x, 0.025f, p.z); }
        }

        // ---- training: the cones of the dribbling course, and a ring under the marked teammate
        Transform _targetRing; int _drillTarget = -1, _gateShown = -1;
        Renderer[] _gateStrips; Material _gateNext, _gateLater;
        static readonly Color Amber = new Color(1f, 0.72f, 0.1f);

        public void SetDrill(System.Collections.Generic.IReadOnlyList<DrillGate> gates, int next, int target)
        {
            var unlit = MarkerMaterial ? MarkerMaterial.shader : Shader.Find("Universal Render Pipeline/Unlit");
            Material Flat(Color c) { var m = new Material(unlit); m.SetColor("_BaseColor", c); return m; }
            if (gates.Count > 0 && _gateStrips == null)
            {
                _gateNext = Flat(Amber); _gateLater = Flat(new Color(0.85f, 0.9f, 0.85f));
                var lit = new Material(PitchMaterial.shader); lit.SetColor("_BaseColor", new Color(1f, 0.35f, 0.05f));
                var cone = ConeMesh();
                _gateStrips = new Renderer[gates.Count];
                for (int g = 0; g < gates.Count; g++)
                {
                    var at = ToUnity(gates[g].Pos);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        var c = new GameObject("Cone", typeof(MeshFilter), typeof(MeshRenderer));
                        c.transform.SetParent(transform, false); c.transform.localPosition = at + Vector3.forward * (s * (DrillGate.HalfWidth + 0.2f));
                        c.GetComponent<MeshFilter>().sharedMesh = cone; c.GetComponent<MeshRenderer>().sharedMaterial = lit;
                    }
                    var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(strip.GetComponent<Collider>());
                    strip.name = "GateLine"; strip.transform.SetParent(transform, false);
                    strip.transform.localPosition = at + Vector3.up * 0.012f; strip.transform.localScale = new Vector3(0.14f, 0.01f, 2f * DrillGate.HalfWidth);
                    _gateStrips[g] = strip.GetComponent<Renderer>(); _gateStrips[g].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                _gateShown = -1;
            }
            if (_gateStrips != null && _gateShown != next)
            {
                _gateShown = next;
                for (int g = 0; g < _gateStrips.Length; g++)
                {
                    _gateStrips[g].enabled = g >= next; _gateStrips[g].sharedMaterial = g == next ? _gateNext : _gateLater;
                    var s = _gateStrips[g].transform.localScale; s.x = g == next ? 0.3f : 0.12f; _gateStrips[g].transform.localScale = s;
                }
            }
            if (target >= 0 && !_targetRing)
            {
                var go = new GameObject("MarkedPlayer", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = RingMesh(0.75f, 1.05f);
                var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = Flat(Amber); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _targetRing = go.transform;
            }
            _drillTarget = target;
            if (_targetRing) _targetRing.gameObject.SetActive(target >= 0);
        }

        static Mesh ConeMesh()
        {
            const int N = 16; const float R = 0.17f, Top = 0.035f, H = 0.42f;
            var v = new System.Collections.Generic.List<Vector3>(); var t = new System.Collections.Generic.List<int>();
            for (int i = 0; i < N; i++)
            {
                float a = 2f * Mathf.PI * i / N, b = 2f * Mathf.PI * (i + 1) / N; int k = v.Count;
                var da = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var db = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                v.Add(da * R); v.Add(db * R); v.Add(db * Top + Vector3.up * H); v.Add(da * Top + Vector3.up * H); v.Add(Vector3.up * H);
                t.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2, k + 3, k + 4, k + 2 });
            }
            var m = new Mesh { name = "Cone" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); return m;
        }

        static Mesh RingMesh(float inner, float outer)
        {
            const int N = 40; var v = new Vector3[N * 2]; var t = new int[N * 6];
            for (int i = 0; i < N; i++)
            {
                float a = 2f * Mathf.PI * i / N; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[2 * i] = d * inner; v[2 * i + 1] = d * outer;
                int n = (i + 1) % N, k = 6 * i;
                t[k] = 2 * i; t[k + 1] = 2 * n + 1; t[k + 2] = 2 * i + 1; t[k + 3] = 2 * i; t[k + 4] = 2 * n; t[k + 5] = 2 * n + 1;
            }
            var m = new Mesh { name = "Ring" }; m.vertices = v; m.triangles = t; m.RecalculateNormals(); return m;
        }

        // When the foot meets the ball in the kick clip, and where in the dive clips his standing foot pushes off (CharacterLabTests.ActionSheet).
        const float KickContact = 0.75f, DiveLeftFrom = 0.52f, DiveRightFrom = 0.45f;
        int _kickShown = -1;

        /// The taker's run-up and strike, the keeper's stance and dive, timed from the simulation's own ticks.
        void ShootoutAction(int i, float tick)
        {
            if (_sim.Penalties == null || _set == null || !_set.Penalty) return;
            if (i == 0 && _kickShown != _sim.Penalties.Kicks.Count && _sim.KickStage == KickStage.Ready)
            {
                _kickShown = _sim.Penalties.Kicks.Count;                         // everyone has been placed anew
                foreach (var a in _anim) a.CutAction();
            }
            float dt = (float)_sim.Config.Clock.GameplayDt;
            // After the last kick everyone keeps his pose, as the match does at full time.
            if (i == _sim.Taker && _sim.StrikeTick >= 0)
            {
                float t = KickContact + (tick - _sim.StrikeTick) * dt;
                _anim[i].SetAction(t >= 0f && t < _set.Penalty.length - 0.15f ? _set.Penalty : null, t);
            }
            else if (i == _sim.KickKeeper)
            {
                bool dive = _sim.DiveTick >= 0 && _sim.DiveSide != 0;
                // Facing the taker, +Z is on his right.
                if (dive) _anim[i].SetAction(_sim.DiveSide > 0 ? _set.DiveRight : _set.DiveLeft, (_sim.DiveSide > 0 ? DiveRightFrom : DiveLeftFrom) + Mathf.Max(0f, tick - _sim.DiveTick) * dt);
                else _anim[i].SetAction(Mathf.Abs(_vCur[i].z) > 0.3f ? null : _set.KeeperIdle, tick * dt);
            }
            else _anim[i].SetAction(null);
        }

        Transform _aim; Vector3? _aimAt;
        /// Shows where a human taker aims, on the goal (null: hidden).
        public void SetAim(Sim.Vec3? at)
        {
            _aimAt = at.HasValue ? ToUnity(at.Value) : (Vector3?)null;
            if (_aim || !at.HasValue || !MarkerMaterial) return;
            var m = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(m.GetComponent<Collider>());
            m.name = "PenaltyAim";
            m.transform.SetParent(transform, false);
            m.transform.localScale = new Vector3(0.02f, 0.26f, 0.26f);
            m.GetComponent<Renderer>().sharedMaterial = MarkerMaterial;
            m.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _aim = m.transform;
        }

        /// The player to mark as human-controlled (-1: none).
        public void SetMarker(int playerId) => _markerTarget = playerId;

        /// Removes everything Bind created (used when a new match starts in the same scene).
        public void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            _painter?.Clear(); _painter = null;
            _targetRing = null; _drillTarget = -1; _gateStrips = null; _gateShown = -1;
            _marker = null; _aim = null; _aimAt = null; _markerTarget = -1; _anim = null; _lastViewTime = -1;
            _bufPos = null; _bufNewest = -1; InReplay = false;
        }

        void BuildGoals(MatchSimulation sim)
        {
            foreach (var cap in sim.Ball.Frame.Parts)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(go.GetComponent<Collider>());
                go.name = "GoalFrame";
                go.transform.SetParent(transform, false);
                Vector3 a = ToUnity(cap.A), c = ToUnity(cap.B);
                go.transform.localPosition = (a + c) * 0.5f;
                go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (c - a).normalized);
                go.transform.localScale = new Vector3(cap.Radius * 2f, (c - a).magnitude * 0.5f, cap.Radius * 2f);
                go.GetComponent<Renderer>().sharedMaterial = FrameMaterial;
            }
            foreach (float end in new[] { -1f, 1f }) BuildNet(sim.Config.Rules, end);
        }

        /// The goal nets, drawn as lines (the simulation stops or slows the ball itself). Same shape as the shootout's net
        /// (MatchShootout): NetTop deep at the bar, NetBottom on the grass.
        void BuildNet(RulesConfig r, float end)
        {
            const float Mesh = 0.15f, Top = MatchSimulation.NetTop, Bottom = MatchSimulation.NetBottom;
            float half = r.GoalWidth * 0.5f, high = r.GoalHeight, x0 = r.PitchLength * 0.5f;
            var v = new System.Collections.Generic.List<Vector3>();
            void Line(float d0, float y0, float z0, float d1, float y1, float z1) { v.Add(new Vector3(end * (x0 + d0), y0, z0)); v.Add(new Vector3(end * (x0 + d1), y1, z1)); }
            float Deep(float y) => Bottom + (Top - Bottom) * y / high;
            int n = Mathf.RoundToInt(2f * half / Mesh);
            for (int i = 0; i <= n; i++) { float z = -half + 2f * half * i / n; Line(0f, high, z, Top, high, z); Line(Top, high, z, Bottom, 0f, z); }
            n = Mathf.RoundToInt(high / Mesh);
            for (int i = 0; i <= n; i++)
            {
                float y = high * i / n;
                Line(Deep(y), y, -half, Deep(y), y, half);
                foreach (float z in new[] { -half, half }) Line(0f, y, z, Deep(y), y, z);
            }
            for (float d = Mesh; d < Bottom; d += Mesh)
            {
                if (d < Top) Line(d, high, -half, d, high, half);
                float y = d < Top ? high : high * (Bottom - d) / (Bottom - Top);
                foreach (float z in new[] { -half, half }) Line(d, 0f, z, d, y, z);
            }
            var mesh = new Mesh { name = "GoalNet" };
            mesh.SetVertices(v);
            var idx = new int[v.Count]; for (int i = 0; i < idx.Length; i++) idx[i] = i;
            mesh.SetIndices(idx, MeshTopology.Lines, 0);
            var go = new GameObject("GoalNet", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(MarkerMaterial ? MarkerMaterial.shader : Shader.Find("Universal Render Pipeline/Unlit"));
            mr.sharedMaterial.SetColor("_BaseColor", LookSettings.Lighting == "night" || LookSettings.Lighting == "evening" ? new Color(0.5f, 0.52f, 0.55f) : new Color(0.72f, 0.74f, 0.76f));
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        float _ballR; Vector3 _ballOmega;

        /// Original Hadaf ball: 32 panels (12 pentagons, 20 hexagons) of a truncated icosahedron on the sphere's
        /// longitude/latitude UVs. Pentagons in the Hadaf blue, hexagons white, thin grey seams.
        public static Texture2D BallTexture()
        {
            const int W = 512, H = 256;
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var c = new System.Collections.Generic.List<Vector3>();
            foreach (var v in new[] { new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                                      new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                                      new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) })
                c.Add(v.normalized);
            int nPent = c.Count;
            for (int a = 0; a < nPent; a++) for (int b2 = a + 1; b2 < nPent; b2++) for (int d = b2 + 1; d < nPent; d++)
                    if (Vector3.Dot(c[a], c[b2]) > 0.4f && Vector3.Dot(c[a], c[d]) > 0.4f && Vector3.Dot(c[b2], c[d]) > 0.4f)
                        c.Add((c[a] + c[b2] + c[d]).normalized);                     // the 20 face centres
            var px = new Color32[W * H];
            Color32 white = new Color32(242, 242, 238, 255), blue = new Color32(24, 52, 120, 255), seam = new Color32(120, 120, 125, 255);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float lon = (x + 0.5f) / W * 2f * Mathf.PI, lat = ((y + 0.5f) / H - 0.5f) * Mathf.PI;
                    var dir = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                    // Weighted nearest centre: pentagons are smaller than hexagons on a truncated icosahedron.
                    float best = -9f, second = -9f; int bi = 0;
                    for (int k = 0; k < c.Count; k++)
                    {
                        float s = Vector3.Dot(dir, c[k]) + (k < nPent ? -0.045f : 0f);
                        if (s > best) { second = best; best = s; bi = k; } else if (s > second) second = s;
                    }
                    px[y * W + x] = best - second < 0.006f ? seam : (bi < nPent ? blue : white);
                }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { anisoLevel = 2, wrapMode = TextureWrapMode.Clamp, name = "HadafBall" };
            tex.SetPixels32(px); tex.Apply(true, true);
            return tex;
        }

        /// Tiling grass detail (grey around 0.5, multiplied x2 by URP Lit's detail map): short random blade strokes,
        /// drawn with wrap-around so the tile repeats without seams.
        static Texture2D GrassDetail()
        {
            const int N = 256;
            var v = new float[N * N];
            for (int i = 0; i < v.Length; i++) v[i] = 0.5f;
            var rnd = new System.Random(1234);                                   // fixed: the same pitch every run
            for (int n = 0; n < 9000; n++)
            {
                float x0 = (float)rnd.NextDouble() * N, y0 = (float)rnd.NextDouble() * N, ang = (float)rnd.NextDouble() * Mathf.PI;
                float len = 3f + (float)rnd.NextDouble() * 7f, d = ((float)rnd.NextDouble() - 0.5f) * 0.28f;
                for (float s = 0; s < len; s += 0.7f)
                {
                    int x = ((int)(x0 + Mathf.Cos(ang) * s) % N + N) % N, y = ((int)(y0 + Mathf.Sin(ang) * s) % N + N) % N;
                    v[y * N + x] += d * (1f - s / len);
                }
            }
            var px = new Color32[N * N];
            for (int i = 0; i < px.Length; i++) { byte g = (byte)Mathf.Clamp(v[i] * 255f, 60f, 200f); px[i] = new Color32(g, g, g, 255); }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { anisoLevel = 8, wrapMode = TextureWrapMode.Repeat, name = "HadafGrassDetail" };
            tex.SetPixels32(px); tex.Apply(true, true);
            return tex;
        }

        void BuildPitch(RulesConfig r)
        {
            float halfL = r.PitchLength * 0.5f, halfW = r.PitchWidth * 0.5f, margin = 5f;
            float sizeX = r.PitchLength + 2 * margin, sizeZ = r.PitchWidth + 2 * margin;
            const float ppm = 16f;                                  // texels per metre
            int w = Mathf.NextPowerOfTwo((int)(sizeX * ppm)), h = (int)(w * sizeZ / sizeX);
            float tpm = w / sizeX;
            var px = new Color32[w * h];
            Color32 a = new Color32(50, 98, 38, 255), b = new Color32(62, 116, 46, 255), line = new Color32(232, 234, 228, 255);
            Color32 worn = new Color32(112, 112, 70, 255);                      // bare, dry turf
            float lw = 0.12f * 0.5f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float mx = x / tpm - sizeX * 0.5f, mz = y / tpm - sizeZ * 0.5f;
                    bool stripe = ((int)Mathf.Floor((mx + halfL) / (r.PitchLength / 20f)) & 1) == 1;
                    if (OnLine(mx, mz, lw, halfL, halfW)) { px[y * w + x] = line; continue; }
                    float n = (Mathf.PerlinNoise(mx * 0.05f + 13f, mz * 0.05f + 7f) - 0.5f) * 0.22f        // large patches
                            + (Mathf.PerlinNoise(mx * 0.25f + 5f, mz * 0.25f + 17f) - 0.5f) * 0.10f        // metre-scale
                            + (Mathf.PerlinNoise(mx * 0.9f + 3f, mz * 0.9f + 29f) - 0.5f) * 0.06f;         // fine
                    // Wear: goalmouths (6 m around the goal centre) and the centre spot area, broken up by noise.
                    float wear = 0f;
                    for (int sgn = -1; sgn <= 1; sgn += 2)
                    {
                        float dx = (mx - sgn * (halfL - 3f)) / 6f, dz = mz / 5f;
                        wear = Mathf.Max(wear, 1f - Mathf.Sqrt(dx * dx + dz * dz));
                    }
                    wear = Mathf.Max(wear, 0.6f * (1f - Mathf.Sqrt(mx * mx + mz * mz) / 4f));
                    wear = Mathf.Clamp01(wear * 1.4f - 0.2f + (Mathf.PerlinNoise(mx * 0.8f, mz * 0.8f) - 0.5f) * 0.9f) * 0.55f;
                    Color32 g = Color32.Lerp(stripe ? b : a, worn, wear);
                    px[y * w + x] = new Color32((byte)Mathf.Clamp(g.r * (1f + n), 0, 255), (byte)Mathf.Clamp(g.g * (1f + n), 0, 255), (byte)Mathf.Clamp(g.b * (1f + n), 0, 255), 255);
                }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { anisoLevel = 4, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply(true, true);
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Destroy(go.GetComponent<Collider>());
            go.name = "Pitch";
            go.transform.SetParent(transform, false);
            go.transform.localScale = new Vector3(sizeX / 10f, 1f, sizeZ / 10f);    // Plane is 10 x 10 m
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);             // texture u along +X
            var mat = new Material(PitchMaterial);
            mat.SetTexture("_BaseMap", tex);
            // Grass detail: one tile per 1.5 m (the material asset has _DETAIL_MULX2 on, so the variant is in builds).
            mat.SetTexture("_DetailAlbedoMap", GrassDetail());
            mat.SetTextureScale("_DetailAlbedoMap", new Vector2(sizeX / 1.5f, sizeZ / 1.5f));
            mat.SetFloat("_DetailAlbedoMapScale", 1f);
            mat.EnableKeyword("_DETAIL_MULX2");
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static float RectSd(float x, float z, float cx, float cz, float hx, float hz)
        {
            float dx = Mathf.Abs(x - cx) - hx, dz = Mathf.Abs(z - cz) - hz;
            return new Vector2(Mathf.Max(dx, 0), Mathf.Max(dz, 0)).magnitude + Mathf.Min(Mathf.Max(dx, dz), 0f);
        }

        /// Law 1 markings: boundary, halfway line, centre circle (9.15 m), penalty and goal areas, spots.
        static bool OnLine(float x, float z, float h, float halfL, float halfW)
        {
            if (Mathf.Abs(RectSd(x, z, 0, 0, halfL, halfW)) < h) return true;
            if (Mathf.Abs(x) < h && Mathf.Abs(z) <= halfW) return true;
            float r = Mathf.Sqrt(x * x + z * z);
            if (Mathf.Abs(r - 9.15f) < h || r < 0.16f) return true;
            for (int s = -1; s <= 1; s += 2)
            {
                float gx = s * halfL;
                if (Mathf.Abs(RectSd(x, z, gx - s * 8.25f, 0, 8.25f, 20.16f)) < h && Mathf.Abs(x) <= halfL) return true;
                if (Mathf.Abs(RectSd(x, z, gx - s * 2.75f, 0, 2.75f, 9.16f)) < h && Mathf.Abs(x) <= halfL) return true;
                float px = gx - s * 11f;
                if (Mathf.Sqrt((x - px) * (x - px) + z * z) < 0.16f) return true;
                float d = Mathf.Sqrt((x - px) * (x - px) + z * z);
                if (Mathf.Abs(d - 9.15f) < h && s * (x - (gx - s * 16.5f)) < 0f) return true;   // penalty arc outside the area
            }
            return false;
        }
    }
}
