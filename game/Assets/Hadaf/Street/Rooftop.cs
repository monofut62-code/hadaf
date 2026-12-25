using System.Collections.Generic;
using Hadaf.Presentation;
using Hadaf.Sim.Street;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hadaf.Street
{
    /// The roof the match is played on, built in code: painted court, whitewashed walls with blue trim, wire fence,
    /// goals, neighbours on the roofs around, laundry, water tanks and strings of bulbs under an evening sky.
    public sealed class Rooftop
    {
        public Light Sun; public Material Bulbs; public CrowdView Crowd;
        readonly Transform _root; readonly Shader _lit, _unlit; readonly StreetTuning _t; readonly System.Random _r = new System.Random(21);
        readonly Material _cut, _ground, _water; public readonly List<Light> Floods = new List<Light>();

        static readonly Color White = new Color(0.90f, 0.87f, 0.81f), Blue = new Color(0.10f, 0.33f, 0.62f), Roof = new Color(0.62f, 0.53f, 0.44f);

        public Rooftop(Transform parent, StreetTuning t, Material lit, Material unlit, Material cutout, Material ground, Material water)
        {
            _t = t; _lit = lit.shader; _unlit = unlit.shader; _cut = cutout; _ground = ground; _water = water;
            _root = new GameObject("Rooftop").transform; _root.SetParent(parent, false);
            Lights(); Court(); Walls(); Basin(); City(); Strings(); StaticBatchingUtility.Combine(_root.gameObject);
            Goals(); People();                  // after the batching: it keeps only triangles, and the nets are lines
        }

        float HL => _t.Length * 0.5f; float HW => _t.Width * 0.5f;
        float R(float a, float b) => a + (b - a) * (float)_r.NextDouble();

        Material Lit(Color c, float smooth = 0.1f) { var m = new Material(_lit); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Detail", smooth < 0.35f ? 1f : 0.2f); return m; }
        Material Flat(Color c) { var m = new Material(_unlit); m.SetColor("_BaseColor", c); return m; }

        GameObject Shape(PrimitiveType type, Vector3 at, Vector3 size, Material m, bool shadow = true, Quaternion? rot = null)
        {
            var g = GameObject.CreatePrimitive(type); Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(_root, false); g.transform.localPosition = at; g.transform.localScale = size; if (rot.HasValue) g.transform.localRotation = rot.Value;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return g;
        }
        GameObject Box(float x, float y, float z, float sx, float sy, float sz, Material m, bool shadow = true) => Shape(PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(sx, sy, sz), m, shadow);

        void Lights()
        {
            Sun = new GameObject("Sun").AddComponent<Light>(); Sun.transform.SetParent(_root, false);
            Sun.type = LightType.Directional; Sun.shadows = LightShadows.Soft; Sun.intensity = 1.55f; Sun.color = new Color(1f, 0.80f, 0.58f); Sun.transform.rotation = Quaternion.Euler(34f, 52f, 0f);
            RenderSettings.sun = Sun; RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.64f, 0.78f); RenderSettings.ambientEquatorColor = new Color(0.66f, 0.55f, 0.52f); RenderSettings.ambientGroundColor = new Color(0.26f, 0.22f, 0.22f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(0.86f, 0.60f, 0.48f); RenderSettings.fogStartDistance = 45f; RenderSettings.fogEndDistance = 190f;
        }

        /// 0 sunset, 1 night under the floodlights, 2 midday.
        public void Light(int kind)
        {
            if (kind == _kind) return; _kind = kind; if (_sky) Object.Destroy(_sky); var sun = kind == 1 ? new Vector3(0.3f, 0.5f, 0.6f) : new Vector3(-0.8f, 0.25f, 0.5f); _sky = Sky.Build(_root, kind == 1 ? "night" : kind == 2 ? "day" : "evening", sun, _unlit);
            void Set(Color c, float power, float down, float round, Color top, Color middle, Color ground, Color fog, float from, float to)
            {
                Sun.color = c; Sun.intensity = power; Sun.transform.rotation = Quaternion.Euler(down, round, 0f); RenderSettings.ambientSkyColor = top; RenderSettings.ambientEquatorColor = middle; RenderSettings.ambientGroundColor = ground; RenderSettings.fogColor = fog; RenderSettings.fogStartDistance = from; RenderSettings.fogEndDistance = to;
            }
            if (kind == 1) Set(new Color(0.95f, 0.96f, 1f), 1.0f, 58f, 24f, new Color(0.26f, 0.28f, 0.40f), new Color(0.29f, 0.27f, 0.33f), new Color(0.11f, 0.10f, 0.12f), new Color(0.07f, 0.08f, 0.15f), 30f, 130f);
            else if (kind == 2) Set(new Color(1f, 0.95f, 0.86f), 1.30f, 54f, 38f, new Color(0.46f, 0.52f, 0.62f), new Color(0.42f, 0.42f, 0.42f), new Color(0.24f, 0.22f, 0.20f), new Color(0.74f, 0.82f, 0.90f), 55f, 230f);
            else Set(new Color(1f, 0.80f, 0.58f), 1.55f, 34f, 52f, new Color(0.66f, 0.64f, 0.78f), new Color(0.66f, 0.55f, 0.52f), new Color(0.26f, 0.22f, 0.22f), new Color(0.86f, 0.60f, 0.48f), 45f, 190f);
            if (_lamps == null) { _lamps = new GameObject("Lamps"); _lamps.transform.SetParent(_root, false); var pole = Lit(new Color(0.22f, 0.23f, 0.26f), 0.4f); var glow = Flat(new Color(5f, 5.3f, 6f)); foreach (float s in new[] { -1f, 1f }) { Lamp(s * (HL - 5f), pole, glow, s); } }
            _lamps.SetActive(kind == 1);
        }
        int _kind = -1; GameObject _sky, _lamps;

        /// A floodlight on a mast behind the crowd, and the pool of light it throws.
        void Lamp(float x, Material pole, Material glow, float s)
        {
            float z = HW + 5f; var parts = new[] { Shape(PrimitiveType.Cylinder, new Vector3(x, 3.5f, z), new Vector3(0.18f, 5.5f, 0.18f), pole, false), Shape(PrimitiveType.Cube, new Vector3(x, 9f, z), new Vector3(2.6f, 1.1f, 0.18f), pole, false) }; foreach (var g in parts) g.transform.SetParent(_lamps.transform, true);
            for (int i = 0; i < 8; i++) Shape(PrimitiveType.Sphere, new Vector3(x - 0.96f + i % 4 * 0.64f, 8.74f + i / 4 * 0.5f, z - 0.1f), new Vector3(0.44f, 0.4f, 0.12f), glow, false).transform.SetParent(_lamps.transform, true);
            var l = new GameObject("Flood").AddComponent<Light>(); l.transform.SetParent(_lamps.transform, false); l.type = LightType.Spot; l.spotAngle = 95f; l.innerSpotAngle = 50f; l.range = 40f; l.intensity = 120f; l.color = new Color(1f, 0.95f, 0.86f); l.shadows = LightShadows.None; Floods.Add(l); l.transform.position = new Vector3(x, 9f, z - 0.4f); l.transform.rotation = Quaternion.LookRotation(new Vector3(-s * 4f, -9f, -HW - 3f));
        }

        // The net gives where the ball goes in, and swings back.
        readonly Mesh[] _net = new Mesh[2]; readonly Vector3[][] _still = new Vector3[2][]; int _hit = -1; float _since; Vector3 _at; Vector3[] _moved;
        public void Net(Vector3 at) { _hit = at.x < 0f ? 0 : 1; _since = 0f; _at = at; }
        public void Sway(float dt)
        {
            if (_hit < 0) return; _since += dt; float s = _hit == 0 ? -1f : 1f, a = _since > 1.6f ? 0f : 0.6f * Mathf.Exp(-_since * 2.6f) * Mathf.Cos(_since * 11f); var from = _still[_hit]; if (_moved == null || _moved.Length != from.Length) _moved = new Vector3[from.Length];
            var c = new Vector3(s * (HL + _t.GoalDepth), Mathf.Max(0.5f, _at.y), _at.z);
            for (int i = 0; i < from.Length; i++) { float free = Mathf.Clamp01((s * from[i].x - HL) / _t.GoalDepth); _moved[i] = from[i] + new Vector3(s * a * free * Mathf.Exp(-(from[i] - c).sqrMagnitude * 0.7f), 0f, 0f); }
            _net[_hit].SetVertices(_moved); if (a == 0f) _hit = -1;
        }

        // ------------------------------------------------------------------ the painted court
        void Court()
        {
            const int W = 2048; float sx = _t.Length + 6f, sz = _t.Width + 6f; int H = Mathf.RoundToInt(W * sz / sx); float m = sx / W;
            var px = new Color32[W * H];
            Color court = new Color(0.09f, 0.36f, 0.40f), box = new Color(0.80f, 0.42f, 0.22f), line = new Color(0.94f, 0.90f, 0.80f), bare = new Color(0.50f, 0.44f, 0.38f);
            float gw = _t.GoalWidth * 0.5f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float X = (x + 0.5f) * m - sx * 0.5f, Z = (y + 0.5f) * m - sz * 0.5f, ax = Mathf.Abs(X), az = Mathf.Abs(Z);
                    float r = Mathf.Sqrt(X * X + Z * Z), gx = HL - ax, area = Mathf.Sqrt(gx * gx + Mathf.Pow(Mathf.Max(0f, az - gw), 2f));
                    bool inside = ax < HL && az < HW;
                    Color c = !inside ? bare : area < 5f ? box : court;
                    // An eight-pointed star in the middle: two squares, one turned by 45 degrees.
                    float s1 = Mathf.Max(ax, az), s2 = (ax + az) * 0.7071f, star = Mathf.Min(s1, s2);
                    if (inside && star < 1.75f) c = star < 1.2f ? box : line;
                    if (inside && star < 0.55f) c = line;
                    float l = 9f;
                    if (inside) { l = Mathf.Min(l, Mathf.Abs(ax)); if (star < 1.75f) l = 9f; l = Mathf.Min(l, Mathf.Abs(r - 3f)); l = Mathf.Min(l, Mathf.Abs(area - 5f)); l = Mathf.Min(l, Mathf.Min(HL - ax, HW - az) - 0.12f); }
                    // Wear: the paint has gone where people play and where the slab has cracked.
                    float n = Mathf.PerlinNoise(X * 0.35f + 40f, Z * 0.35f + 9f), f = Mathf.PerlinNoise(X * 2.7f + 3f, Z * 2.7f + 71f), g = Mathf.PerlinNoise(X * 13f, Z * 13f);
                    float worn = Mathf.Clamp01((n * 0.6f + f * 0.4f - 0.64f) * 3f) * (inside ? 0.28f : 0f);
                    // The slab under the paint was poured in 4 m squares; the joints show faintly.
                    float joint = Mathf.Min(Mathf.Abs(Mathf.Repeat(X + 2f, 4f) - 2f), Mathf.Abs(Mathf.Repeat(Z + 2f, 4f) - 2f));
                    c = Color.Lerp(c, bare, worn); if (joint < 0.018f) c *= 0.88f; c = Color.Lerp(line, c, Mathf.Clamp01((l - 0.055f) / m + 0.5f));
                    c *= 0.90f + 0.12f * f + 0.08f * g; c.a = 1f; px[y * W + x] = c;
                }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { anisoLevel = 8, wrapMode = TextureWrapMode.Clamp, name = "Court" };
            tex.SetPixels32(px); tex.Apply(true); tex.Compress(true); tex.Apply(false, true);
            var mat = new Material(_ground); mat.SetTexture("_BaseMap", tex);
            Shape(PrimitiveType.Plane, Vector3.zero, new Vector3(sx / 10f, 1f, sz / 10f), mat, false, Quaternion.Euler(0f, 180f, 0f)).layer = StreetLook.NotMirrored;
        }

        void Walls()
        {
            var white = Lit(White); var far = Lit(White); far.SetFloat("_Glint", 0.55f); var blue = Lit(Blue, 0.3f); var wire = Lit(new Color(0.30f, 0.32f, 0.35f), 0.4f);
            const float T = 0.35f, H = 1.25f, Near = 0.2f; float top = 4.6f, gw = _t.GoalWidth * 0.5f + 0.1f;
            // Far side and ends: low wall, blue cap, fence. Near side: a low kerb only, so it hides nothing.
            Box(0f, H / 2f, HW + T / 2f, _t.Length + 2f * T, H, T, far); Box(0f, H + 0.05f, HW + T / 2f, _t.Length + 2f * T + 0.1f, 0.1f, T + 0.1f, blue);
            Box(0f, 0.16f, HW - 0.005f, _t.Length, 0.32f, 0.02f, blue, false);
            Box(0f, Near / 2f, -HW - T / 2f, _t.Length + 2f * T, Near, T, white); Box(0f, Near + 0.03f, -HW - T / 2f, _t.Length + 2f * T + 0.1f, 0.06f, T + 0.1f, blue);
            foreach (float s in new[] { -1f, 1f })
                foreach (float e in new[] { -1f, 1f })
                {
                    float w = HW - gw; float z = e * (gw + w / 2f);
                    Box(s * (HL + T / 2f), H / 2f, z, T, H, w, white); Box(s * (HL + T / 2f), H + 0.05f, z, T + 0.1f, 0.1f, w, blue);
                    Box(s * (HL - 0.005f), 0.16f, z, 0.02f, 0.32f, w, blue, false);
                }
            var mesh = Fence();
            Panel(new Vector3(0f, (H + top) / 2f, HW + T / 2f), _t.Length, top - H, 0f, mesh);
            foreach (float s in new[] { -1f, 1f }) Panel(new Vector3(s * (HL + T / 2f), (_t.GoalHeight + 0.2f + top) / 2f, 0f), _t.Width, top - _t.GoalHeight - 0.2f, 90f, mesh);
            for (float x = -HL; x <= HL + 0.1f; x += _t.Length / 8f) Box(x, top / 2f, HW + T / 2f, 0.07f, top, 0.07f, wire);
            foreach (float s in new[] { -1f, 1f }) for (int k = 0; k <= 4; k++) { float z = -HW + _t.Width * k / 4f; if (Mathf.Abs(z) > gw || k == 0) Box(s * (HL + T / 2f), top / 2f, z, 0.07f, top, 0.07f, wire); }
            Box(0f, top, HW + T / 2f, _t.Length, 0.06f, 0.06f, wire); foreach (float s in new[] { -1f, 1f }) Box(s * (HL + T / 2f), top, 0f, 0.06f, 0.06f, _t.Width, wire);
        }

        /// The basin the roof is washed from, along the near side: a white rim with a blue lip, and water over old tiles.
        void Basin()
        {
            var white = Lit(White); var blue = Lit(Blue, 0.3f); const float half = 14f, rim = 0.24f; float near = -HW - 2.75f, far = -HW - 0.62f, mid = (near + far) / 2f, wide = far - near;
            foreach (float z in new[] { near - rim / 2f, far + rim / 2f }) { Box(0f, 0.13f, z, 2f * (half + rim), 0.26f, rim, white); Box(0f, 0.28f, z, 2f * (half + rim) + 0.06f, 0.05f, rim + 0.06f, blue); }
            foreach (float s in new[] { -1f, 1f }) { Box(s * (half + rim / 2f), 0.13f, mid, rim, 0.26f, wide, white); Box(s * (half + rim / 2f), 0.28f, mid, rim + 0.06f, 0.05f, wide, blue); }
            var water = new Material(_water); water.SetVector("_Edge", new Vector4(half, near, far)); Shape(PrimitiveType.Plane, new Vector3(0f, 0.17f, mid), new Vector3(2f * half / 10f, 1f, wide / 10f), water, false).layer = StreetLook.NotMirrored;
        }

        Material Fence()
        {
            const int N = 128; var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = (x + y) % N, v = (x - y + N) % N; float d = Mathf.Min(Mathf.Min(u, N - u), Mathf.Min(v, N - v)) * 0.7071f;
                    px[y * N + x] = new Color32(150, 155, 160, (byte)(Mathf.Clamp01(5.5f - d) * 255f));
                }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { anisoLevel = 8, name = "Wire" }; tex.SetPixels32(px); tex.Apply(true, true);
            var m = new Material(_cut); m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", new Color(0.55f, 0.57f, 0.6f)); m.SetFloat("_Cutoff", 0.35f); return m;
        }

        void Panel(Vector3 at, float w, float h, float yaw, Material m)
        {
            var own = new Material(m); own.SetTextureScale("_BaseMap", new Vector2(w / 0.34f, h / 0.34f));
            foreach (float turn in new[] { 0f, 180f }) Shape(PrimitiveType.Quad, at, new Vector3(w, h, 1f), own, false, Quaternion.Euler(0f, yaw + turn, 0f));
        }

        void Goals()
        {
            var frame = Lit(new Color(0.95f, 0.95f, 0.93f), 0.5f); var net = Flat(new Color(0.80f, 0.80f, 0.80f));
            float gw = _t.GoalWidth * 0.5f + 0.06f, gh = _t.GoalHeight + 0.06f, d = _t.GoalDepth;
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * HL;
                foreach (float z in new[] { -gw, gw }) Shape(PrimitiveType.Cylinder, new Vector3(x, gh / 2f, z), new Vector3(0.12f, gh / 2f, 0.12f), frame);
                Shape(PrimitiveType.Cylinder, new Vector3(x, gh, 0f), new Vector3(0.12f, gw + 0.06f, 0.12f), frame, true, Quaternion.Euler(90f, 0f, 0f));
                var v = new List<Vector3>(); const float step = 0.16f;
                void L(float a, float b, float c, float e, float f, float g) { v.Add(new Vector3(x + s * a, b, c)); v.Add(new Vector3(x + s * e, f, g)); }
                for (float z = -gw; z <= gw + 0.01f; z += step) { L(d, 0f, z, d, gh, z); L(0f, gh, z, d, gh, z); }
                for (float y = 0f; y <= gh; y += step) { L(d, y, -gw, d, y, gw); L(0f, y, -gw, d, y, -gw); L(0f, y, gw, d, y, gw); }
                for (float a = 0f; a <= d; a += step) { L(a, gh, -gw, a, gh, gw); L(a, 0f, -gw, a, gh, -gw); L(a, 0f, gw, a, gh, gw); }
                var mesh = new Mesh { name = "Net" }; mesh.SetVertices(v); var idx = new int[v.Count]; for (int i = 0; i < idx.Length; i++) idx[i] = i; mesh.SetIndices(idx, MeshTopology.Lines, 0);
                _net[s < 0f ? 0 : 1] = mesh; _still[s < 0f ? 0 : 1] = v.ToArray(); mesh.MarkDynamic(); mesh.bounds = new Bounds(new Vector3(x, 1f, 0f), Vector3.one * 8f); var go = new GameObject("Net", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(_root, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh; var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = net; r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // ------------------------------------------------------------------ the neighbourhood
        void City()
        {
            var walls = new[] { Lit(White), Lit(new Color(0.84f, 0.74f, 0.60f)), Lit(new Color(0.78f, 0.62f, 0.50f)), Lit(new Color(0.86f, 0.80f, 0.74f)) };
            var roof = Lit(Roof); var blue = Lit(Blue, 0.3f); var dark = Lit(new Color(0.12f, 0.12f, 0.16f), 0.5f); var warm = Flat(new Color(1.6f, 1.05f, 0.5f)); var tank = Lit(new Color(0.86f, 0.87f, 0.88f), 0.4f);
            // The building underfoot, then blocks in rings round it; lower ones near, so the court stands out.
            Box(0f, -8.06f, 0f, _t.Length + 6f, 16f, _t.Width + 6f, walls[1], false).layer = StreetLook.NotMirrored;
            var taken = new List<Rect>(); var own = new Rect(-HL - 4.5f, -HW - 14f, _t.Length + 9f, _t.Width + 18.5f);
            for (int n = 0; n < 520 && taken.Count < 150; n++)
            {
                float w = R(6f, 13f), l = R(6f, 12f), x = R(-85f, 85f), z = R(-20f, 120f); var rect = new Rect(x - w / 2f, z - l / 2f, w, l);
                if (rect.Overlaps(own)) continue; bool hit = false; foreach (var o in taken) if (o.Overlaps(rect)) { hit = true; break; }
                if (hit) continue; taken.Add(rect);
                float far = Mathf.Max(0f, new Vector2(Mathf.Max(0f, Mathf.Abs(x) - HL), Mathf.Max(0f, z - HW)).magnitude), top = R(-4.5f, -0.8f) + Mathf.Min(6f, far * 0.07f) * R(0f, 1f), h = 24f;
                var m = walls[_r.Next(walls.Length)]; bool near = far < 45f;
                Box(x, top - h / 2f, z, w, h, l, m, near); Box(x, top + 0.02f, z, w - 0.5f, 0.06f, l - 0.5f, roof, false);
                if (near) { Box(x, top + 0.3f, z - l / 2f + 0.1f, w, 0.6f, 0.2f, m); Box(x, top + 0.3f, z + l / 2f - 0.1f, w, 0.6f, 0.2f, m); Box(x - w / 2f + 0.1f, top + 0.3f, z, 0.2f, 0.6f, l, m); Box(x + w / 2f - 0.1f, top + 0.3f, z, 0.2f, 0.6f, l, m); }
                // Windows on the side seen from the court; some are lit.
                for (float y = top - 1.9f; y > top - 9f; y -= 3f) for (float a = -w / 2f + 1.4f; a < w / 2f - 0.9f; a += 2.4f)
                    { if (_r.NextDouble() < 0.25) continue; bool on = _r.NextDouble() < 0.4; Box(x + a, y, z - l / 2f - 0.02f, 0.95f, 1.25f, 0.06f, on ? warm : _r.NextDouble() < 0.5 ? blue : dark, false); }
                double k = _r.NextDouble();
                if (k < 0.35) { Shape(PrimitiveType.Cylinder, new Vector3(x + w * 0.2f, top + 1.1f, z), new Vector3(1.5f, 0.75f, 1.5f), tank); Box(x + w * 0.2f, top + 0.2f, z, 1.3f, 0.4f, 1.3f, walls[2]); }
                else if (k < 0.55) { Box(x - w * 0.15f, top + 1.2f, z + l * 0.1f, 2.6f, 2.4f, 2.6f, m); Box(x - w * 0.15f, top + 0.95f, z + l * 0.1f - 1.32f, 0.9f, 1.9f, 0.05f, blue, false); }
                else if (k < 0.68) { Box(x, top + 0.75f, z, w * 0.45f, 1.5f, w * 0.45f, walls[0]); Shape(PrimitiveType.Sphere, new Vector3(x, top + 1.5f, z), Vector3.one * w * 0.42f, walls[0]); }
                else if (k < 0.85 && near) Laundry(x, top, z, w);
                if (k > 0.8) Shape(PrimitiveType.Sphere, new Vector3(x + w * 0.3f, top + 1.3f, z - l * 0.3f), new Vector3(1.1f, 1.1f, 0.22f), tank, true, Quaternion.Euler(-35f, R(-40f, 40f), 0f));
            }
        }

        void Laundry(float x, float top, float z, float w)
        {
            var pole = Lit(new Color(0.35f, 0.33f, 0.32f));
            Box(x - w * 0.38f, top + 1.1f, z, 0.06f, 2.2f, 0.06f, pole); Box(x + w * 0.38f, top + 1.1f, z, 0.06f, 2.2f, 0.06f, pole); Box(x, top + 2.15f, z, w * 0.76f, 0.02f, 0.02f, pole, false);
            for (float a = -w * 0.33f; a < w * 0.33f; a += R(0.9f, 1.4f)) { float h = R(0.6f, 1.2f); Box(x + a, top + 2.13f - h / 2f, z, R(0.5f, 0.85f), h, 0.03f, Lit(Color.HSVToRGB(R(0f, 1f), R(0.1f, 0.7f), R(0.7f, 0.95f)))); }
        }

        void Strings()
        {
            Bulbs = Flat(new Color(2.4f, 1.7f, 0.9f)); var cord = Flat(new Color(0.12f, 0.11f, 0.12f)); var parts = new List<CombineInstance>(); var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere); var mesh = ball.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(ball);
            void Rope(Vector3 a, Vector3 b, float sag, int n)
            {
                var prev = a;
                for (int i = 1; i <= n; i++)
                {
                    float u = i / (float)n; var p = Vector3.Lerp(a, b, u) + Vector3.down * (sag * 4f * u * (1f - u));
                    var c = Shape(PrimitiveType.Cube, (p + prev) / 2f, new Vector3(0.02f, 0.02f, (p - prev).magnitude), cord, false, Quaternion.LookRotation(p - prev)); c.name = "Cord";
                    if (i < n) parts.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(p + Vector3.down * 0.1f, Quaternion.identity, Vector3.one * 0.15f) });
                    prev = p;
                }
            }
            // Along the far fence and behind the goals: in view, never over the play.
            for (int k = 0; k < 4; k++) Rope(new Vector3(-HL + _t.Length * k / 4f, 4.6f, HW + 0.2f), new Vector3(-HL + _t.Length * (k + 1) / 4f, 4.6f, HW + 0.2f), 0.7f, 12);
            foreach (float s in new[] { -1f, 1f }) for (int k = 0; k < 2; k++) Rope(new Vector3(s * (HL + 0.2f), 4.6f, -HW + _t.Width * k / 2f), new Vector3(s * (HL + 0.2f), 4.6f, -HW + _t.Width * (k + 1) / 2f), 0.7f, 12);
            var all = new Mesh { name = "Bulbs", indexFormat = IndexFormat.UInt32 }; all.CombineMeshes(parts.ToArray());
            var go = new GameObject("Bulbs", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(_root, false); go.GetComponent<MeshFilter>().sharedMesh = all; var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = Bulbs; r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// The neighbours: three steps of them behind the far wall, two behind each goal.
        void People()
        {
            var seats = new List<Crowd.Seat>(); var step = Lit(new Color(0.70f, 0.58f, 0.47f)); int seg = 0;
            for (int row = 0; row < 3; row++)
            {
                float y = 0.75f + row * 0.62f, z = HW + 1.35f + row * 0.95f; Box(0f, y - 1.5f, z + 0.1f, _t.Length + 1f, 3f, 0.95f, step);
                for (float x = -HL + 0.3f; x < HL; x += 0.62f) seats.Add(new Crowd.Seat { Pos = new Vector3(x, y, z), Inward = Vector3.back, Segment = (seg++ % 57) / 6 * 10, Fill = 0.86f, Section = x < -4f ? 0 : x > 4f ? 1 : 2 });
            }
            foreach (float s in new[] { -1f, 1f }) for (int row = 0; row < 2; row++)
                {
                    float y = 0.75f + row * 0.62f, x = s * (HL + 1.9f + row * 0.95f); Box(x + s * 0.1f, y - 1.5f, 0f, 0.95f, 3f, _t.Width, step);
                    for (float z = -HW + 0.5f; z < HW; z += 0.62f) seats.Add(new Crowd.Seat { Pos = new Vector3(x, y, z), Inward = new Vector3(-s, 0f, 0f), Segment = 100 + (s > 0f ? 10 : 0), Fill = 0.8f, Section = s < 0f ? 0 : 1 });
                }
            var go = Presentation.Crowd.Build(_root, seats, _cut, _root.gameObject.AddComponent<StadiumResources>());
            Crowd = go.GetComponent<CrowdView>();
        }
    }
}
