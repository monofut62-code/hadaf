using Hadaf.Animation;
using Hadaf.Presentation;
using Hadaf.Sim;
using Hadaf.Sim.Street;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hadaf.Street
{
    /// Draws a StreetMatch: ten players whose kicks, tackles and dives are timed from the simulation's own ticks, the ball
    /// with its trail, the ring under the controlled player. Reads the simulation, never writes to it.
    public sealed class StreetView : MonoBehaviour
    {
        public Material Unlit, Cutout, Glass, Wall, Ground, Water, Bake, Many, People, Masonry, Card, Net; public UnityEngine.Rendering.Universal.ScriptableRendererFeature Occlusion;
        /// The project's own player (tools/blender/street_player.py): one body with ten heads and heads of hair on one skeleton, and what each man wears.
        /// Faces from pictures, named TEAM.PLACE, and their shapes; none need be there.
        public Texture2D[] Faces; public TextAsset[] Shapes; /// Whole men with an anatomy of their own (tools/people), named like the faces: a model, NAME_look, NAME_normal, NAME_face and NAME.txt.
        /// The bodies and the head with a real anatomy (tools/people), and their ten painted faces (the kits are in Looks). Without them: the older players.
        public GameObject Men_; public Texture2D[] MenLooks; public Material Hair; bool _new; public GameObject Body; public Material[] Looks; /// The clips alone, without the classic mode's model and kits (StreetBuild).
        public CharacterSet Moves;
        readonly Material[] _kits = new Material[StreetMatch.Count]; Color? _kit; int _against = -2;
        public Rooftop Roof { get; private set; }
        /// The rivals' shirts in another colour than the red they are painted in; null: that red.
        public void Kit(Color? c) { _kit = c; for (int i = 5; i < _kits.Length; i++) if (_kits[i]) _kits[i].SetColor("_Kit", c is Color k ? new Color(k.r, k.g, k.b, 1f) : Color.clear); }
        public Transform Ball { get; private set; } public StreetLimbs Limbs { get; private set; }
        StreetMatch _m; CharacterSet _set; readonly Transform[] _p = new Transform[StreetMatch.Count]; readonly CharacterAnimator[] _a = new CharacterAnimator[StreetMatch.Count];
        readonly Vector3[] _prev = new Vector3[StreetMatch.Count + 1], _cur = new Vector3[StreetMatch.Count + 1], _vp = new Vector3[StreetMatch.Count], _vc = new Vector3[StreetMatch.Count], _lean = new Vector3[StreetMatch.Count];
        readonly float[] _hp = new float[StreetMatch.Count], _hc = new float[StreetMatch.Count]; readonly StreetAct[] _was = new StreetAct[StreetMatch.Count];
        sealed class Marks { public Transform Ring, Bar, Fill, Sweet, Arrow; } readonly Marks[] _marks = new Marks[2]; Transform _target; TrailRenderer _trail; ParticleSystem _dust, _spark; Vector3 _spin; double _last = -1; Light _spot;

        public static readonly Color Us = new Color(1f, 0.76f, 0.12f), Them = new Color(0.88f, 0.17f, 0.22f);
        static MatchView.Kit[] Kits()
        {
            Color32 y = new Color32(255, 204, 20, 255), k = new Color32(24, 24, 30, 255), r = new Color32(200, 30, 44, 255), w = new Color32(240, 238, 230, 255), g = new Color32(40, 170, 90, 255), v = new Color32(120, 80, 200, 255);
            return new[] { new MatchView.Kit { Shirt = y, Trim = k, Shorts = k, Socks = y, Second = k }, new MatchView.Kit { Shirt = g, Trim = w, Shorts = k, Socks = g, Second = w },
                           new MatchView.Kit { Shirt = r, Trim = w, Shorts = w, Socks = r, Second = w }, new MatchView.Kit { Shirt = v, Trim = w, Shorts = k, Socks = v, Second = w }, new MatchView.Kit { Shirt = k, Trim = w, Shorts = k, Socks = k, Second = w } };
        }

        public static Vector3 U(Vec3 v) => new Vector3(v.X, v.Y, v.Z);

        public void Bind(StreetMatch m)
        {
            bool fresh = Roof == null; _m = m; _last = -1;
            if (fresh)
            {
                float t0 = Time.realtimeSinceStartup; MatchView.SetKits(Kits());                            // before the roof: the neighbours wear the two sides' colours
                Roof = new Rooftop(transform, m.T, Wall, Unlit, Cutout, Ground, Water, Many, People, Masonry, Card, Net); float t1 = Time.realtimeSinceStartup;
                _set = Moves; if (!_set) Debug.LogError("HADAF_STREET no character set");
                _poses = new StreetPoses(_set); 
                Men(0, -1);
                Debug.Log("HADAF_LOD " + string.Join("; ", _p[0].GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => true).Select(r => $"{r.name} {r.sharedMesh.vertexCount} corners, triangles " + string.Join("/", Enumerable.Range(0, r.sharedMesh.lodCount).Select(l => r.sharedMesh.GetLod(0, l).indexCount / 3)))));
                Debug.Log($"HADAF_OPEN before {t0:0.00} roof {t1 - t0:0.00} men {Time.realtimeSinceStartup - t1:0.00}"); BuildBall(); BuildMarks();
            }
            foreach (var a in _a) { a.CutAction(); a.Pose.Legs = a.Pose.Arms = 0f; }
            Capture(); Capture(); _trail.Clear();
        }

        /// Those we play against in a chapter (-1: outside the story). Before Bind.
        public void Against(int chapter) { if (Roof != null && chapter != _against) Men(5, chapter); _start = chapter; }
        int _start = -1, _line = StreetMen.First;
        /// The four of ours who play. Before Bind.
        public void Ours(int line) { int was = _line; _line = line; if (Roof != null) { if (((was ^ line) & StreetMen.Keeper) != 0) Men(0, _against, 1); for (int s = 0; s < StreetMen.Slots; s++) if (StreetMen.At(was, s) != StreetMen.At(line, s)) Men(1 + s, _against, 2 + s); } }
        Color _ball = StreetPrizes.Paint[0]; Material _leather; GameObject _cup;
        /// The ball he has chosen.
        public void Leather(Color c) { _ball = c; if (_leather) _leather.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.46f)); }
        /// The cup stands on the ground beside whoever won it. Null: put away.
        public void Cup(Vector3? at) { if (!_cup) { if (at == null) return; _cup = StreetPrizes.Trophy(Looks[0], transform); } _cup.SetActive(at != null); if (at is Vector3 p) { _cup.transform.position = p; _cup.transform.rotation = Quaternion.Euler(0f, 12f, 0f); } }

        void Men(int from, int chapter, int to = StreetMatch.Count)
        {
            if (from == 0 && to == StreetMatch.Count) chapter = _start; _against = chapter;
            for (int i = from; i < to; i++)
            {
                if (_p[i]) { foreach (var r in _skin[i]) { if (r.name != "Body") Destroy(r.sharedMesh); Destroy(r.sharedMaterial); } _p[i].gameObject.SetActive(false); Destroy(_p[i].gameObject); }
                var who = StreetSquad.Of(i, chapter, _line); string key = StreetSquad.Name(i, chapter, _line).Substring(11); _new = Men_; var photo = Faces?.FirstOrDefault(x => x && x.name == key); var points = Shapes?.FirstOrDefault(x => x && x.name == key); if (photo && points) who = who.With(photo, points.text); var c = Man(i, who); var skull = c.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head); _level[i] = Quaternion.Inverse(c.transform.rotation) * skull.rotation; _a[i] = c.AddComponent<CharacterAnimator>(); _a[i].Fluid = true; _a[i].Init(Fitted(c)); _a[i].Manner = StreetSquad.Manner(key); _a[i].ActionFade = 0.06f; _a[i].ActionFadeOut = 0.20f; _a[i].ActionSwap = 0.09f; _p[i] = c.transform; _shown[i] = true;
                var cap = _skin[i].FirstOrDefault(r => r.name.StartsWith("Hair_")); if (cap) StreetFace.Hair(cap, c.transform, who); _face[i] = new StreetFace(_skin[i].First(r => r.name.StartsWith("Head_")), c.transform, i, who, _new && cap);
            }
            Kit(_kit); Limbs = new StreetLimbs(_a);
        }

        /// The new body and head on the bones of the older ones, in their place.
        void Dress(GameObject c, bool keeper, StreetSquad.Man who)
        {
            var bones = c.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            foreach (var r in c.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (!who.Photo || !r.name.StartsWith("Hair_")) { r.name = "Gone"; }
            foreach (var r in Men_.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.name == (keeper ? "Body_Field" : "Body_Keeper") || r.name.StartsWith("Hair_") && (who.Photo || r.name != "Hair_" + who.Hair)) continue;
                var o = new GameObject(r.name == "Head" ? "Head_New" : r.name.StartsWith("Hair_") ? r.name : "Body"); o.transform.SetParent(c.transform, false); var n = o.AddComponent<SkinnedMeshRenderer>(); n.sharedMesh = r.sharedMesh; n.bones = r.bones.Select(b => bones[b.name]).ToArray(); n.rootBone = bones[r.rootBone.name]; n.localBounds = r.localBounds;
            }
        }

        GameObject Man(int i, StreetSquad.Man who)
        {
            var c = Instantiate(Body, transform, false); c.name = "Player" + i; c.transform.localScale = new Vector3(who.Wide, who.Tall, who.Wide); var worn = new System.Collections.Generic.List<SkinnedMeshRenderer>();
            if (_new) Dress(c, i % 5 == 0, who);
            foreach (var r in c.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                bool body = r.name == "Body", head = r.name == (_new ? "Head_New" : "Head_" + who.Head), hair = !(who.Photo && who.Shaven) && r.name == "Hair_" + who.Hair; if (!body && !head && !hair) { r.gameObject.SetActive(false); Destroy(r.gameObject); continue; }
                // Each part keeps the picture it was painted in, and is told what its skin and hair were there and what they are on him.
                int look = body ? i : head ? who.Head : who.Hair; var m = new Material(Looks[look]); Color was = StreetSquad.SkinWas(look), hw = StreetSquad.HairWas(look);
                m.SetVector("_Was", new Vector4(was.r, was.g, was.b, body ? 1f : head ? 2f : 3f)); m.SetVector("_HairWas", hw); m.SetVector("_SkinIs", who.Skin); m.SetVector("_HairIs", head ? who.Roots : who.HairColour); if (body) _kits[i] = m;
                if (!body && who.Photo) { m.SetTexture("_Photo", who.Photo); m.SetFloat("_Wrapped", 1f); m.SetFloat("_BumpScale", head ? 0.25f : 0.5f); }
                if (head && !who.Photo) { m.SetVector("_Beard", who.Beard); m.SetVector("_Marks", who.Marks); m.SetVector("_Iris", new Vector4(who.Iris.r, who.Iris.g, who.Iris.b, 1f)); }
                if (_new && head) { m.SetTexture("_BumpMap", null); if (!who.Photo) { m.SetTexture("_Photo", MenLooks.First(x => x && x.name == "Skin")); m.SetTexture("_Hairs", MenLooks.First(x => x && x.name == "Hairs")); m.SetFloat("_Wrapped", 2f); m.SetVector("_Scalp", StreetSquad.Sides(who.Hair)); } }
                if (_new && hair && !who.Photo) { Destroy(m); m = new Material(Hair); m.SetColor("_HairIs", who.HairColour); }
                r.sharedMaterial = m; r.quality = SkinQuality.Bone4; r.updateWhenOffscreen = false; r.meshLodSelectionBias = -1f; r.localBounds = new Bounds(r.localBounds.center, Vector3.one * 3f); worn.Add(r);
            }
            _skin[i] = worn.ToArray(); return c;
        }

        /// The clips' ground speeds were measured on the first model: a longer leg covers more ground at the same pace.
        CharacterSet Fitted(GameObject man)
        {
            float k = man.GetComponent<Animator>().humanScale * man.transform.localScale.y / _set.HumanScale;
            var s = Instantiate(_set); s.Forward = (CharacterSet.Clip[])_set.Forward.Clone(); for (int n = 0; n < s.Forward.Length; n++) s.Forward[n].GroundSpeed *= k;
            s.Backward.GroundSpeed *= k; s.StrafeLeft.GroundSpeed *= k; s.StrafeRight.GroundSpeed *= k; return s;
        }

        void BuildBall()
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(b.GetComponent<Collider>()); b.name = "Ball"; Ball = b.transform; Ball.SetParent(transform, false);
            Ball.localScale = Vector3.one * (_m.Ball.Radius * 2f * 1.3f);                        // drawn a little larger than it is, to be followed easily
            var mat = new Material(Looks[0]); _leather = mat; mat.SetColor("_BaseColor", new Color(_ball.r, _ball.g, _ball.b, 0.46f)); mat.SetTexture("_BumpMap", null); mat.SetFloat("_Skin", 0f); mat.SetFloat("_GrainTile", 5f); mat.SetFloat("_Rim", 0.5f); mat.SetTexture("_BaseMap", MatchView.BallTexture()); b.GetComponent<Renderer>().sharedMaterial = mat;
            var t = new GameObject("Trail"); t.transform.SetParent(transform, false); _trail = t.AddComponent<TrailRenderer>();
            _trail.time = 0.22f; _trail.widthCurve = AnimationCurve.Linear(0f, 0.26f, 1f, 0f); _trail.minVertexDistance = 0.08f; _trail.shadowCastingMode = ShadowCastingMode.Off;
            _trail.sharedMaterial = new Material(Glass); _trail.sharedMaterial.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.45f));
            _spot = new GameObject("Spot").AddComponent<Light>(); _spot.transform.SetParent(transform, false); _spot.type = LightType.Spot; _spot.spotAngle = 58f; _spot.innerSpotAngle = 30f; _spot.range = 26f; _spot.intensity = 0f; _spot.shadows = LightShadows.None; _spot.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            _dust = Puff("Dust", new Color(0.95f, 0.86f, 0.74f, 0.35f), 0.35f, 0.5f); _spark = Puff("Spark", new Color(2.2f, 1.6f, 0.7f, 0.9f), 0.09f, 0.45f);
        }

        ParticleSystem Puff(string name, Color c, float size, float life)
        {
            var g = new GameObject(name); g.transform.SetParent(transform, false); var p = g.AddComponent<ParticleSystem>(); p.Stop();
            var m = p.main; m.playOnAwake = false; m.loop = false; m.startLifetime = life; m.startSpeed = new ParticleSystem.MinMaxCurve(1f, 4f); m.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size); m.gravityModifier = 0.35f; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 300;
            var e = p.emission; e.enabled = false; var s = p.shape; s.shapeType = ParticleSystemShapeType.Hemisphere; s.radius = 0.12f; s.rotation = new Vector3(-90f, 0f, 0f);
            var z = p.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = new Material(Glass); r.sharedMaterial.SetColor("_BaseColor", c); r.sharedMaterial.SetTexture("_BaseMap", Disc()); r.shadowCastingMode = ShadowCastingMode.Off;
            return p;
        }

        static Texture2D _disc;
        static Texture2D Disc()
        {
            if (_disc) return _disc; const int N = 64; var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f; px[y * N + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(1.2f - 1.2f * d))); }
            _disc = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; _disc.SetPixels32(px); _disc.Apply(); return _disc;
        }

        public Light Spot => _spot;
        public void Dust(Vector3 at, int n) { _dust.transform.position = at; _dust.Emit(n); }
        public void Sparks(Vector3 at, int n) { _spark.transform.position = at; _spark.Emit(n); }

        static Mesh Ring(float inner, float outer, int n = 48)
        {
            var v = new Vector3[n * 2]; var t = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                float a = 2f * Mathf.PI * i / n; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); v[2 * i] = d * inner; v[2 * i + 1] = d * outer; int m = (i + 1) % n, k = 6 * i;
                t[k] = 2 * i; t[k + 1] = 2 * m + 1; t[k + 2] = 2 * i + 1; t[k + 3] = 2 * i; t[k + 4] = 2 * m; t[k + 5] = 2 * m + 1;
            }
            var mesh = new Mesh { name = "Ring", vertices = v, triangles = t }; mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }

        Transform Mark(string name, Mesh mesh, Color c)
        {
            var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(transform, false); g.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = new Material(Glass); r.sharedMaterial.SetColor("_BaseColor", c); r.shadowCastingMode = ShadowCastingMode.Off; g.layer = StreetLook.NotMirrored; return g.transform;
        }

        void BuildMarks()
        {
            _target = Mark("Target", Ring(0.36f, 0.44f), new Color(1.3f, 1.1f, 0.5f, 0.8f));
            var quad = new Mesh { vertices = new[] { new Vector3(0f, 0f), new Vector3(1f, 0f), new Vector3(1f, 1f), new Vector3(0f, 1f) }, triangles = new[] { 0, 2, 1, 0, 3, 2 } }; quad.RecalculateBounds();
            for (int h = 0; h < 2; h++)
            {
                // The second person's man has two arrow heads, one over the other: told apart without colours too.
                var v = new System.Collections.Generic.List<Vector3>(); for (int k = 0; k <= h; k++) { float y = k * 0.2f; v.Add(new Vector3(-0.16f, 0.24f + y, 0f)); v.Add(new Vector3(0.16f, 0.24f + y, 0f)); v.Add(new Vector3(0f, y + k * 0.06f, 0f)); }
                var tri = new Mesh(); tri.SetVertices(v); tri.triangles = System.Linq.Enumerable.Range(0, v.Count).ToArray(); tri.RecalculateBounds();
                _marks[h] = new Marks { Ring = Mark("Ring", Ring(0.48f, 0.62f), new Color(1.5f, 1.5f, 1.4f, 0.95f)), Arrow = Mark("Arrow", tri, new Color(1.5f, 1.4f, 1.1f, 1f)), Bar = Mark("Bar", quad, new Color(0f, 0f, 0f, 0.6f)), Sweet = Mark("Sweet", quad, new Color(0.25f, 1.5f, 0.45f, 0.75f)), Fill = Mark("Fill", quad, new Color(1.4f, 1.1f, 0.3f, 1f)) };
            }
        }

        /// The colour a person's man is marked in; null: the light one of a match of one.
        public void Paint(int hand, Color? c)
        {
            var arrow = c ?? new Color(1.5f, 1.4f, 1.1f); var ring = c ?? new Color(1.5f, 1.5f, 1.4f); arrow.a = 1f; ring.a = 0.95f;
            _marks[hand].Arrow.GetComponent<Renderer>().sharedMaterial.SetColor("_BaseColor", arrow); _marks[hand].Ring.GetComponent<Renderer>().sharedMaterial.SetColor("_BaseColor", ring);
        }

        public void Capture()
        {
            for (int i = 0; i < StreetMatch.Count; i++)
            {
                var p = _m.Players[i]; _prev[i] = _cur[i]; _cur[i] = U(p.Pos); _vp[i] = _vc[i]; _vc[i] = U(p.Vel); _hp[i] = _hc[i]; _hc[i] = p.Heading; if (p.In == _m.Tick) { _prev[i] = _cur[i]; _vp[i] = _vc[i]; _hp[i] = _hc[i]; }
                if ((_cur[i] - _prev[i]).sqrMagnitude > 1.5f) _prev[i] = _cur[i];                // put somewhere else: no gliding there
                if (p.Act == StreetAct.Tackle && _was[i] != StreetAct.Tackle) Dust(_cur[i], 6);
                _was[i] = p.Act;
            }
            int b = StreetMatch.Count; _prev[b] = _cur[b]; _cur[b] = U(_m.Ball.Pos); if ((_cur[b] - _prev[b]).sqrMagnitude > 4f) { _prev[b] = _cur[b]; if (_trail) _trail.Clear(); }
        }

        /// Seconds of the match between the last two pictures.
        public float Passed { get; private set; }
        /// alpha: how far between the last two ticks; hands: how many people's men are marked.
        public void Render(float alpha, int hands, Camera cam, float lit)
        {
            int b = StreetMatch.Count; var ball = Vector3.LerpUnclamped(_prev[b], _cur[b], alpha) + Vector3.up * (_m.Ball.Radius * 0.3f); double now = _m.Tick - 1 + alpha; float dt = _last < 0 ? 0f : Mathf.Max(0f, (float)(now - _last) / StreetMatch.Hz); _last = now; Passed = dt;
            for (int i = 0; i < StreetMatch.Count; i++)
            {
                var t = _p[i]; var v = Vector3.LerpUnclamped(_vp[i], _vc[i], alpha); t.localPosition = Vector3.LerpUnclamped(_prev[i], _cur[i], alpha);
                // He leans into what he does: starts, stops and turns are read from the body before the feet.
                var acc = (_vc[i] - _vp[i]) * StreetMatch.Hz; var s = _m.Players[i]; bool down = s.Act == StreetAct.Dive || s.Act == StreetAct.Catch || s.Act == StreetAct.Tackle;
                var want = down ? Vector3.zero : Vector3.ClampMagnitude(acc * 0.0075f, 0.21f); if (s.Act == StreetAct.Skill) want = U(s.ActDir) * (s.Trick == StreetTrick.Back ? 0.16f : 0.30f); else if (!down && _m.Tick - s.LeanTick < 5) want += Against(i, s);
                _lean[i] = Vector3.Lerp(_lean[i], want, 1f - Mathf.Exp(-dt * 14f));
                float h = Mathf.LerpAngle(_hp[i] * Mathf.Rad2Deg, _hc[i] * Mathf.Rad2Deg, alpha); if (dt <= 0f && _reach[i] == 0f) _turn[i] = h; h = _turn[i] = Mathf.LerpAngle(_turn[i], h, 1f - Mathf.Exp(-dt * 22f));
                t.localPosition += Vector3.up * Leap(s, (float)now); float fall = ((float)now - s.In) / 34f; if (fall < 1f) t.localPosition += new Vector3(0f, 1.45f * (1f - fall * fall), 1.5f * (1f - fall));     // down from the stands
                t.localRotation = Quaternion.FromToRotation(Vector3.up, (Vector3.up + _lean[i]).normalized) * Quaternion.Euler(0f, 90f - h, 0f);
                _poses.Pose(_m, i, s, (float)now, dt, _a[i]); Arms(i, s, (float)now, i == _m.Owner && _m.Held ? Ball.position : ball, dt); Mood(i, s, dt); _a[i].SetLook(Eyes(i, s, ball), down || s.Act == StreetAct.Stumble ? 0f : 0.85f); _a[i].Low = s.Act == StreetAct.Tackle && s.Kind == 1 || s.Act == StreetAct.Stumble; _a[i].SetVelocity(v); _a[i].Advance(dt);
            }
            Limbs.Part(_p, dt); ball = Roof.Netted(ball);
            Ball.localPosition = ball;
            if (dt > 0f && !_m.Held)
            {
                var bv = (_cur[b] - _prev[b]) * StreetMatch.Hz; bv.y = 0f; if (Ball.localPosition.y < 0.25f || _m.Owner >= 0) _spin = Vector3.Cross(Vector3.up, bv) / _m.Ball.Radius; float w = _spin.magnitude;
                if (w > 0.01f) Ball.localRotation = Quaternion.AngleAxis(w * dt * Mathf.Rad2Deg, _spin / w) * Ball.localRotation;
            }
            if (_m.Held)
            {
                // In his hands it goes where they go and turns only with him.
                int k = _m.Owner; var q = _m.Players[k]; bool thrown = q.Act == StreetAct.Pass; var at = thrown ? _a[k].Hand(1) + _p[k].forward * 0.05f : _a[k].Hands + _p[k].forward * 0.09f;
                // On his feet with it: hugged to the chest, elbows bent.
                _hug = Mathf.MoveTowards(_hug, q.Act == StreetAct.None || q.Act == StreetAct.Catch && _m.Tick - q.ActHit > (q.Kind == 1 ? 44 : 12) ? 1f : 0f, dt * 5f);
                if (!thrown) at = Vector3.Lerp(at, (_a[k].Shoulder(0) + _a[k].Shoulder(1)) * 0.5f + _p[k].forward * 0.30f - Vector3.up * 0.24f, Mathf.SmoothStep(0f, 1f, _hug));
                if (_inHands <= 0f) _heldTurn = Quaternion.Inverse(_p[k].rotation) * Ball.rotation;
                _inHands = Mathf.MoveTowards(_inHands, 1f, dt * 12f); Ball.position = Vector3.Lerp(ball, at, _inHands); Ball.rotation = _p[k].rotation * _heldTurn; _spin = Vector3.zero;
            }
            else { _inHands = 0f; _hug = 0f; }
            _trail.transform.position = Ball.position; _trail.emitting = _m.Owner < 0 && _m.Ball.Vel.Length > 8f; if (_m.Owner >= 0) Hot = false; _trail.time = Hot ? 0.42f : 0.22f; if (Hot && dt > 0f && Random.value < dt * 60f) Sparks(Ball.position, 1);
            _trail.sharedMaterial.SetColor("_BaseColor", Hot || lit > 0f ? new Color(2.6f, 1.1f, 0.25f, 0.85f) : new Color(_ball.r / 1.2f, _ball.g / 1.2f, _ball.b / 1.2f, 0.45f));
            _spot.transform.localPosition = Vector3.Lerp(_spot.transform.localPosition, new Vector3(Ball.position.x, 13f, Ball.position.z), 1f - Mathf.Exp(-dt * 6f)); _spot.intensity = lit * 300f; _spot.enabled = lit > 0.001f; _spot.color = _m.LitSide == 1 ? new Color(1f, 0.55f, 0.5f) : new Color(1f, 0.88f, 0.55f);

            for (int h = 0; h < 2; h++)
            {
                var k = _marks[h]; int me = h < hands ? _m.Controlled[h] : -1; bool on = me >= 0 && _m.Phase != StreetPhase.Goal && _m.Phase != StreetPhase.Over;
                k.Ring.gameObject.SetActive(on); k.Arrow.gameObject.SetActive(on); float charge = on ? _m.Charge(h) : 0f; k.Bar.gameObject.SetActive(charge > 0f); k.Fill.gameObject.SetActive(charge > 0f); k.Sweet.gameObject.SetActive(charge > 0f);
                if (on)
                {
                    var at = _p[me].localPosition; k.Ring.localPosition = at + Vector3.up * 0.02f; float bob = Mathf.Sin(Time.time * 6f) * 0.04f; var face = Quaternion.LookRotation(cam.transform.forward);
                    k.Arrow.SetPositionAndRotation(at + Vector3.up * (2.05f + bob), face);
                    k.Bar.SetPositionAndRotation(at + Vector3.up * 2.42f - cam.transform.right * 0.5f, face); k.Bar.localScale = new Vector3(1f, 0.12f, 1f); k.Fill.SetPositionAndRotation(k.Bar.position - cam.transform.forward * 0.02f, face); k.Fill.localScale = new Vector3(charge, 0.12f, 1f);
                    float sweet = _m.T.SweetFrom - _m.Players[me].Gift.Touch; k.Sweet.SetPositionAndRotation(k.Bar.position + cam.transform.right * sweet - cam.transform.forward * 0.01f, face); k.Sweet.localScale = new Vector3(_m.T.SweetTo - sweet, 0.12f, 1f);
                    k.Fill.GetComponent<Renderer>().sharedMaterial.SetColor("_BaseColor", charge > _m.T.SweetTo ? new Color(1.8f, 0.4f, 0.2f, 1f) : charge >= sweet ? new Color(0.4f, 2.4f, 0.6f, 1f) : new Color(1.4f, 1.1f, 0.3f, 1f));
                }
            }
            bool to = hands > 0 && _m.PassTo >= 0 && _m.Players[_m.PassTo].Side == 0 && _m.HandOf(_m.Players[_m.PassTo]) < 0 && _m.Phase == StreetPhase.Play; _target.gameObject.SetActive(to); if (to) _target.localPosition = _p[_m.PassTo].localPosition + Vector3.up * 0.02f;
        }

        /// Shoulder to shoulder he puts his weight against the other man.
        Vector3 Against(int i, StreetPlayer p)
        {
            foreach (var q in _m.Players) if (q.Side != p.Side && !q.Keeper) { var d = U(q.Pos - p.Pos); float l = d.magnitude; if (l < 0.95f && l > 0.05f) return d / l * (0.13f + 0.03f * Mathf.Min(3f, U(p.Vel).magnitude / 2.5f)); }
            return Vector3.zero;
        }

        /// A dive for a high ball leaves the ground higher than the clip does: up to it when the ball is there, and down again as things fall.
        static float Leap(StreetPlayer p, float now)
        {
            bool caught = p.Act == StreetAct.Catch && p.Kind == 1; if (p.Act != StreetAct.Dive && !caught || p.ActAt.Y < 1.25f) return 0f;
            float top = Mathf.Min(0.55f, (p.ActAt.Y - 1.25f) * 0.75f), t = now - p.ActHit; return top * (t < 0f ? Mathf.SmoothStep(0f, 1f, 1f + t / 12f) : Mathf.Max(0f, 1f - t * t / 260f));
        }

        /// The ball he had struck was stopped or went by: for a moment his hands go to his head.
        readonly StreetFace[] _face = new StreetFace[StreetMatch.Count];
        public StreetFace Face(int who) => who >= 0 ? _face[who] : null;
        public Vector3 Front(int who) => _p[who].forward;
        public void Turn(int who, Vector3 to) => _p[who].rotation = Quaternion.LookRotation(to);
        /// His head straight on his shoulders, for a picture.
        /// How far the nearest head is.
        public float Nearest(Vector3 from) { float d = 99f; for (int i = 0; i < StreetMatch.Count; i++) if (_shown[i]) d = Mathf.Min(d, (Head(i).position - from).sqrMagnitude); return Mathf.Sqrt(d); }
        public void Level(int who) => Head(who).rotation = _p[who].rotation * _level[who];
        readonly Quaternion[] _level = new Quaternion[StreetMatch.Count];
        public Transform Head(int who) => _a[who].GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
        public void Rue(int who) { if (who >= 0) _rue[who] = 1.1f; }
        readonly float[] _rue = new float[StreetMatch.Count], _call = new float[StreetMatch.Count], _single = new float[StreetMatch.Count];

        /// Free, further up than the man with the ball: now and then he puts an arm up for it.
        bool Calls(int i, StreetPlayer p)
        {
            if (p.Keeper || p.Act != StreetAct.None || _m.Phase != StreetPhase.Play || _m.Owner < 0 || _m.Owner == i || _m.Held || _m.Players[_m.Owner].Side != p.Side || (_m.Tick / 50 + i * 3) % 5 != 0) return false;
            float ahead = (p.Pos.X - _m.Ball.Pos.X) * StreetMatch.Dir(p.Side); if (ahead < 1f) return false; foreach (var q in _m.Players) if (q.Side != p.Side && (q.Pos - p.Pos).Length < 2.4f) return false; return true;
        }

        /// Eyes on the ball; the man who has it looks up at the goal, and down at it now and then.
        Vector3 Eyes(int i, StreetPlayer p, Vector3 ball)
        {
            if (p.Act == StreetAct.Celebrate && (i == _m.Scorer || p.Kind >= StreetParty.Mates)) return i == _m.Scorer ? _p[i].position + new Vector3(0f, 2.1f, -7f) : _p[_m.Scorer].position + Vector3.up * 1.5f;
            if (_m.Phase == StreetPhase.Over && p.Side == _m.Winner) return _p[i].position + new Vector3(0f, 2.4f, -7f);
            if (_m.Phase == StreetPhase.Goal && _m.Scorer >= 0 && p.Side != _m.Players[_m.Scorer].Side || _m.Phase == StreetPhase.Over) return _p[i].position + _p[i].forward * 2.5f;
            if (_m.Phase == StreetPhase.Goal && i == _m.Scorer) return _p[i].position + _p[i].forward * 5f + Vector3.up * 2.4f;
            if (_m.Owner != i || _m.Held || p.Act != StreetAct.None) return ball;
            var up = _p[i].position + _p[i].forward * 7f + Vector3.up * 1.2f; return Vector3.Lerp(ball + _p[i].forward * 0.8f, up, Mathf.SmoothStep(0f, 1f, Mathf.PingPong(_m.Tick * 0.022f + i, 1f) * 2f - 0.3f));
        }

        /// Joy and gloom, and in play an arm out: for balance in a turn or a dodge, between the ball and the man who wants it.
        void Mood(int i, StreetPlayer p, float dt)
        {
            var a = _a[i]; int kind = StreetParty.Of(_m, p, out float t); bool legs = kind >= 0 && StreetParty.Show(a.Pose, kind, t, i);
            _rue[i] -= dt; bool rue = kind < 0 && _rue[i] > 0f && p.Act == StreetAct.None && _m.Phase == StreetPhase.Play && _m.Owner != i && _m.PassTo != i; if (rue) { StreetParty.Show(a.Pose, StreetParty.Sad, 1.1f - _rue[i], i); kind = StreetParty.Sad; }
            _face[i].Frame(_m, p, kind, t, dt);
            bool feet = p.Act == StreetAct.Skill && p.Trick >= StreetTrick.Side; if (feet) StreetParty.Trick(a.Pose, p.Trick == StreetTrick.Back, p.Trick == StreetTrick.Back ? (p.TrickTick & 1) == 0 : Vector3.Dot(U(p.ActDir), _p[i].right) > 0f, (_m.Tick - p.TrickTick) / (float)_m.T.TrickTicks[(int)p.Trick]);
            a.Pose.Legs = Mathf.MoveTowards(a.Pose.Legs, legs || feet ? 1f : 0f, dt * (feet || p.Act == StreetAct.None && _m.Tick - p.TrickTick < 40 ? 18f : 6.5f)); a.Pose.Arms = Mathf.MoveTowards(a.Pose.Arms, kind >= 0 ? 1f : 0f, dt * 6.5f);
            float l = 0f, r = 0f; var right = _p[i].right;
            if (p.Act == StreetAct.Skill) l = r = 0.75f;
            else if (!p.Keeper && p.Act == StreetAct.None && _m.Phase == StreetPhase.Play)
            {
                // Turning at speed, the arm on the outside goes out.
                float turn = Vector3.Dot((_vc[i] - _vp[i]) * StreetMatch.Hz, right) / 40f; if (turn > 0.2f) l = turn; else if (turn < -0.2f) r = -turn;
                if (_m.Owner >= 0 && (_m.Owner == i || _m.Players[_m.Owner].Side != p.Side))
                    foreach (var q in _m.Players)
                    {
                        if (q.Side == p.Side || _m.Owner != i && q.Id != _m.Owner) continue; var to = U(q.Pos - p.Pos); float d = to.magnitude; if (d > 1.9f || d < 0.05f) continue; float near = Mathf.InverseLerp(1.9f, 1.0f, d), s = Vector3.Dot(to / d, right);
                        // With it, the arm on his side; without it, low and ready, both.
                        if (_m.Owner == i) { if (s > 0f) r = Mathf.Max(r, near * s * 0.9f); else l = Mathf.Max(l, -near * s * 0.9f); } else l = r = Mathf.Max(l, 0.55f * near);
                    }
            }
            a.SetWide(Mathf.Clamp01(l), Mathf.Clamp01(r));
        }

        /// The camera does not look out of somebody's chest: whoever is on top of it is not drawn.
        /// In a party nor is an opponent who stands before the man of the moment (`star`).
        public void Clear(Vector3 eye, int star = -1)
        {
            for (int i = 0; i < StreetMatch.Count; i++) { var d = eye - _p[i].position; float up = Mathf.Max(0f, d.y - 1.8f); d.y = 0f; bool show = !_m.Players[i].Off && d.sqrMagnitude + up * up > 1.5f * 1.5f;
                if (star >= 0 && i != star) { Vector3 to = _p[star].position - eye, at = _p[i].position - eye; to.y = at.y = 0f; float k = Vector3.Dot(at, to) / Mathf.Max(0.1f, to.sqrMagnitude); if (k < 0.93f && (at - to * Mathf.Max(0f, k)).magnitude < (_m.Players[i].Side == _m.Players[star].Side ? 0.7f : 1.3f)) show = false; }
                if (show == _shown[i]) continue; _shown[i] = show; foreach (var r in _skin[i]) r.enabled = show; }
        }
        readonly bool[] _shown = Enumerable.Repeat(true, StreetMatch.Count).ToArray(); readonly SkinnedMeshRenderer[][] _skin = new SkinnedMeshRenderer[StreetMatch.Count][];

        /// Arms: a keeper's go to the ball as it arrives and stay on it while he has it.
        void Arms(int i, StreetPlayer p, float tick, Vector3 ball, float dt)
        {
            var a = _a[i]; var t = _p[i]; bool has = _m.Owner == i && _m.Held; float want = 0f; Vector3 l = Vector3.zero, r = Vector3.zero;
            if (has) { want = p.Act == StreetAct.Pass ? 0f : 0.9f; l = ball - t.right * 0.12f; r = ball + t.right * 0.12f; }
            else if ((p.Act == StreetAct.Dive || p.Act == StreetAct.Save) && tick > p.ActHit - 12 && tick < p.ActHit + 7 && Vector3.Distance(ball, (a.Shoulder(0) + a.Shoulder(1)) * 0.5f) < 1.35f) { want = 0.85f; l = ball - t.right * 0.07f; r = ball + t.right * 0.07f; }
            _call[i] = Mathf.MoveTowards(_call[i], want <= 0f && Calls(i, p) ? 0.95f : 0f, dt * 4f); if (_call[i] > 0f && _reach[i] <= 0f && want <= 0f) { a.SetReach(0, l, 0f); a.SetReach(1, a.Shoulder(1) + Vector3.up * 0.56f + t.right * 0.10f + t.forward * 0.08f, Mathf.SmoothStep(0f, 1f, _call[i])); return; }
            _reach[i] = Mathf.MoveTowards(_reach[i], want, dt * (want > 0f ? 9f : 6f)); if (want > 0f) { _lt[i] = l; _rt[i] = r; }
            a.SetReach(0, _lt[i], _reach[i]); a.SetReach(1, _rt[i], _reach[i]);
        }
        readonly float[] _reach = new float[StreetMatch.Count], _turn = new float[StreetMatch.Count]; readonly Vector3[] _lt = new Vector3[StreetMatch.Count], _rt = new Vector3[StreetMatch.Count];
        StreetPoses _poses; float _inHands, _hug; Quaternion _heldTurn;

        /// The ball has been struck sweetly: it burns until someone has it.
        public bool Hot;

        /// Paper in the winning colour over the scorers.
        public void Paper(Vector3 at, Color c, int n)
        {
            foreach (var tint in new[] { c, Color.white }) {
            int k = tint == Color.white ? 1 : 0; var _paper = _papers[k]; if (!_paper) { _paper = _papers[k] = Puff("Paper", Color.white, 0.13f, 2.6f); var m = _paper.main; m.gravityModifier = 0.22f; m.startSpeed = new ParticleSystem.MinMaxCurve(3f, 8f); m.maxParticles = 400; m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f); var d = _paper.limitVelocityOverLifetime; d.enabled = true; d.dampen = 0.12f; d.limit = 1.6f; var w = _paper.noise; w.enabled = true; w.strength = 0.8f; var sh = _paper.shape; sh.radius = 2.4f; var r = _paper.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial.SetTexture("_BaseMap", Texture2D.whiteTexture); }
            _paper.GetComponent<ParticleSystemRenderer>().sharedMaterial.SetColor("_BaseColor", tint); _paper.transform.position = at; _paper.Emit(n / 2); }
        }
        readonly ParticleSystem[] _papers = new ParticleSystem[2];

        /// A knock: he gives with it, away from where it came.
        public void Hit(int who, Vector3 way, float speed) { if (who < 0) return; _lean[who] += Vector3.ClampMagnitude(way.normalized * speed * 0.02f, 0.45f); _a[who].Knock(way, speed); }
    }
}
