using System;
using Hadaf.Animation;
using Hadaf.Sim;
using Hadaf.Sim.Data;
using Hadaf.Sim.Match;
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
        Transform _marker;
        int _markerTarget = -1;

        MatchSimulation _sim;
        Transform _ball;
        Transform[] _players;
        Vector3[] _prev, _cur;          // index 0..21 players, 22 ball
        float[] _hPrev, _hCur;
        Vector3[] _vPrev, _vCur;        // player velocities (animated characters only)
        CharacterAnimator[] _anim;      // null with capsules
        float _bodyLift = 0.9f;         // capsule centre above the ground; 0 for characters (origin at the feet)

        double _lastViewTime = -1;
        /// Game time that passed between the last two Render calls (s); drives the character animation.
        public float FrameGameDt { get; private set; }

        /// True when the players are drawn as the reference character.
        public bool Characters => _anim != null;

        /// "-characters ref" on the command line.
        /// T8 kit colours (fictional Hadaf sides): home outfield, home keeper, away outfield, away keeper.
        /// The coloured areas of the kit take the colour; the black trim and the shorts stay dark.
        public static readonly Color[] KitColors =
        {
            new Color(0.10f, 0.28f, 0.80f), new Color(0.15f, 0.65f, 0.25f),
            new Color(0.95f, 0.95f, 0.92f), new Color(1.00f, 0.55f, 0.08f),
        };
        Material[] _kits;   // [kit * 2 + slot], one material per kit and slot, shared by the players wearing it

        void ApplyKit(GameObject c, CharacterSet set, bool home, bool keeper)
        {
            if (!set.KitShirt || !set.KitShorts) return;                    // older set: keep the reference kit
            int kit = (home ? 0 : 2) + (keeper ? 1 : 0);
            Material K(int slot)
            {
                ref var m = ref _kits[kit * 2 + slot];
                if (!m) { m = new Material(slot == 0 ? set.KitShirt : set.KitShorts); m.name = $"Kit{kit}_{slot}"; m.SetColor("_BaseColor", KitColors[kit]); }
                return m;
            }
            foreach (var r in c.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int j = 0; j < mats.Length; j++)
                    if (mats[j] && mats[j].name.StartsWith("M4_Shirt")) mats[j] = K(0);
                    else if (mats[j] && mats[j].name.StartsWith("M4_ShortsSocks")) mats[j] = K(1);
                r.sharedMaterials = mats;
            }
        }

        public static bool CharactersRequested()
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++)
                if (string.Equals(a[i], "-characters", StringComparison.OrdinalIgnoreCase)) return string.Equals(a[i + 1], "ref", StringComparison.OrdinalIgnoreCase);
            return false;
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
            _players = new Transform[sim.Players.Length];
            _anim = null; _bodyLift = 0.9f;
            CharacterSet set = null;
            if (CharactersRequested())
            {
                set = CharacterSet.LoadRef();
                Debug.Log(set ? $"HADAF_CHARACTERS mode=ref model={set.Model.name} clips={set.Forward.Length + 3}"
                              : "HADAF_CHARACTERS mode=ref missing: no CharacterSet in Resources (run tools/ci/run-characterlab.ps1); using capsules");
            }
            if (set)
            {
                _kits = new Material[8];
                _anim = new CharacterAnimator[_players.Length];
                _bodyLift = 0f;
            }
            for (int i = 0; i < _players.Length; i++)
            {
                if (set)
                {
                    var c = Instantiate(set.Model, transform, false);
                    c.name = "Player" + i;
                    ApplyKit(c, set, sim.Players[i].Side == Sim.Events.TeamSide.Home, i % 11 == 0);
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
                _players[i] = go.transform;
            }
            var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(b.GetComponent<Collider>());
            b.name = "Ball";
            b.transform.SetParent(transform, false);
            b.transform.localScale = Vector3.one * rules.BallRadius * 2f;
            b.GetComponent<Renderer>().sharedMaterial = BallMaterial;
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
        }

        public void Render(float alpha)
        {
            double viewTime = (_sim.Tick - 1 + alpha) * (double)_sim.Config.Clock.GameplayDt;   // time of the interpolated state
            FrameGameDt = _lastViewTime < 0 ? 0f : Mathf.Max(0f, (float)(viewTime - _lastViewTime));
            _lastViewTime = viewTime;
            for (int i = 0; i < _players.Length; i++)
            {
                _players[i].localPosition = Vector3.LerpUnclamped(_prev[i], _cur[i], alpha);
                float h = Mathf.LerpAngle(_hPrev[i] * Mathf.Rad2Deg, _hCur[i] * Mathf.Rad2Deg, alpha);
                _players[i].localRotation = Quaternion.Euler(0f, 90f - h, 0f);    // heading 0 = +X
                if (_anim != null)
                {
                    _anim[i].SetVelocity(transform.TransformDirection(Vector3.LerpUnclamped(_vPrev[i], _vCur[i], alpha)));
                    _anim[i].Advance(FrameGameDt);
                }
            }
            int bi = _players.Length;
            _ball.localPosition = Vector3.LerpUnclamped(_prev[bi], _cur[bi], alpha);
            if (_marker)
            {
                _marker.gameObject.SetActive(_markerTarget >= 0);
                if (_markerTarget >= 0) { var p = _players[_markerTarget].localPosition; _marker.localPosition = new Vector3(p.x, 0.02f, p.z); }
            }
        }

        /// The player to mark as human-controlled (-1: none).
        public void SetMarker(int playerId) => _markerTarget = playerId;

        /// Removes everything Bind created (used when a new match starts in the same scene).
        public void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            if (_kits != null) foreach (var m in _kits) if (m) Destroy(m);
            _kits = null;
            _marker = null; _markerTarget = -1; _anim = null; _lastViewTime = -1;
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
        }

        void BuildPitch(RulesConfig r)
        {
            float halfL = r.PitchLength * 0.5f, halfW = r.PitchWidth * 0.5f, margin = 5f;
            float sizeX = r.PitchLength + 2 * margin, sizeZ = r.PitchWidth + 2 * margin;
            const float ppm = 16f;                                  // texels per metre
            int w = Mathf.NextPowerOfTwo((int)(sizeX * ppm)), h = (int)(w * sizeZ / sizeX);
            float tpm = w / sizeX;
            var px = new Color32[w * h];
            Color32 a = new Color32(41, 102, 36, 255), b = new Color32(48, 117, 41, 255), line = new Color32(235, 235, 235, 255);
            float lw = 0.12f * 0.5f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float mx = x / tpm - sizeX * 0.5f, mz = y / tpm - sizeZ * 0.5f;
                    bool stripe = ((int)Mathf.Floor((mx + halfL) / (r.PitchLength / 20f)) & 1) == 1;
                    px[y * w + x] = OnLine(mx, mz, lw, halfL, halfW) ? line : (stripe ? b : a);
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
