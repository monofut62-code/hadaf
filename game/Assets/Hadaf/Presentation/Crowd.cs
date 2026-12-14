using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hadaf.Presentation
{
    /// M4: the crowd. Original fans painted in code (no asset): one alpha-tested quad per occupied seat, facing the
    /// pitch, cut from an atlas of seated figures. Presentation only; it reads the score, nothing else.
    ///   Atlas: 24 people (shirt, skin, hair, cap) x 4 poses (arms down, clapping, arms up, scarf held up).
    ///   Sections: home fans behind the left goal, away fans behind the right goal, a home-leaning mix on the sides.
    ///   Life: the stands are cut into chunks; each chunk switches between two idle pose sets at its own pace
    ///   (people clap, lift an arm, settle), and after a goal the scoring side's fans stand with arms and scarves up.
    /// Each chunk is one mesh; a pose change rewrites only its UVs.
    public static class Crowd
    {
        public struct Seat { public Vector3 Pos, Inward; public int Segment; public bool Upper; public float Fill; public int Section; }   // Section: 0 home end, 1 away end, 2 side

        public const int Poses = 4, People = 24, CellW = 64, CellH = 112, Columns = 2;   // atlas: 2 blocks of (4 poses x 12 people)
        const float QuadH = 1.2f, QuadW = QuadH * CellW / CellH, Lift = 0.25f;
        // People rows: 0-8 home colours, 9-16 away colours, 17-23 neutral clothes.
        const int HomeFirst = 0, HomeCount = 9, AwayFirst = 9, AwayCount = 8, NeutralFirst = 17, NeutralCount = 7;

        public static GameObject Build(Transform parent, List<Seat> seats, Material template, StadiumResources owned)
        {
            var root = new GameObject("Crowd");
            root.transform.SetParent(parent, false);
            var mat = new Material(template) { name = "Crowd" };
            var atlas = Atlas();
            mat.SetTexture("_BaseMap", atlas); mat.SetColor("_BaseColor", new Color(0.84f, 0.84f, 0.84f));   // a touch darker: clothes, not paint
            owned.Objects.Add(mat); owned.Objects.Add(atlas);
            var rnd = new System.Random(77);
            var view = root.AddComponent<CrowdView>();

            // Chunks: 10 outline segments x tier.
            var groups = new Dictionary<int, List<Seat>>();
            foreach (var s in seats)
            {
                if (rnd.NextDouble() > s.Fill) continue;
                int key = (s.Segment / 10) * 2 + (s.Upper ? 1 : 0);
                if (!groups.TryGetValue(key, out var l)) groups[key] = l = new List<Seat>();
                l.Add(s);
            }
            int people = 0;
            foreach (var kv in groups)
            {
                var list = kv.Value; int n = list.Count; people += n;
                var v = new Vector3[n * 4]; var nr = new Vector3[n * 4]; var t = new int[n * 6];
                var person = new int[n]; var fan = new int[n];   // fan: 0 home, 1 away, 2 neutral
                for (int k = 0; k < n; k++)
                {
                    var s = list[k];
                    var side = Vector3.Cross(Vector3.up, s.Inward).normalized;
                    float sc = 0.92f + 0.16f * (float)rnd.NextDouble();
                    var c = s.Pos + side * (float)(rnd.NextDouble() - 0.5) * 0.08f + s.Inward * 0.12f + Vector3.up * (Lift + (float)(rnd.NextDouble() - 0.5) * 0.06f);
                    float w = QuadW * sc * 0.5f, h = QuadH * sc;
                    // The quad faces the pitch: with the inward normal as "front", left/right as seen from the pitch.
                    v[k * 4 + 0] = c + side * w; v[k * 4 + 1] = c - side * w; v[k * 4 + 2] = c - side * w + Vector3.up * h; v[k * 4 + 3] = c + side * w + Vector3.up * h;
                    for (int q = 0; q < 4; q++) nr[k * 4 + q] = s.Inward;
                    int b = k * 4;
                    bool flip = Vector3.Dot(Vector3.Cross(v[b + 1] - v[b], v[b + 2] - v[b]), s.Inward) < 0;
                    if (flip) { t[k * 6] = b; t[k * 6 + 1] = b + 2; t[k * 6 + 2] = b + 1; t[k * 6 + 3] = b; t[k * 6 + 4] = b + 3; t[k * 6 + 5] = b + 2; }
                    else { t[k * 6] = b; t[k * 6 + 1] = b + 1; t[k * 6 + 2] = b + 2; t[k * 6 + 3] = b; t[k * 6 + 4] = b + 2; t[k * 6 + 5] = b + 3; }
                    // Who sits here: the section sets the odds of home, away and neutral clothes.
                    double r = rnd.NextDouble();
                    int f = s.Section == 0 ? (r < 0.82 ? 0 : r < 0.92 ? 2 : 1) : s.Section == 1 ? (r < 0.80 ? 1 : r < 0.92 ? 2 : 0) : (r < 0.55 ? 0 : r < 0.80 ? 1 : 2);
                    fan[k] = f;
                    person[k] = f == 0 ? HomeFirst + rnd.Next(HomeCount) : f == 1 ? AwayFirst + rnd.Next(AwayCount) : NeutralFirst + rnd.Next(NeutralCount);
                }
                // Pose sets: two idle sets (mostly arms down, some clapping, a few arms up) that differ for about a third
                // of the people, and a goal set for each side (its fans arms up or scarf, the rest arms down).
                var idleA = new int[n]; var idleB = new int[n]; var homeGoal = new int[n]; var awayGoal = new int[n];
                for (int k = 0; k < n; k++)
                {
                    idleA[k] = IdlePose(rnd);
                    idleB[k] = rnd.NextDouble() < 0.35 ? IdlePose(rnd) : idleA[k];
                    int cheer = rnd.NextDouble() < 0.7 ? 2 : 3;
                    homeGoal[k] = fan[k] == 0 ? cheer : fan[k] == 2 && rnd.NextDouble() < 0.4 ? 1 : 0;
                    awayGoal[k] = fan[k] == 1 ? cheer : fan[k] == 2 && rnd.NextDouble() < 0.4 ? 1 : 0;
                }
                var mesh = new Mesh { name = "Crowd", indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.vertices = v; mesh.normals = nr;
                var sets = new[] { UVs(person, idleA), UVs(person, idleB), UVs(person, homeGoal), UVs(person, awayGoal) };
                mesh.uv = sets[0]; mesh.triangles = t; mesh.RecalculateBounds();
                var go = new GameObject("CrowdChunk");
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off;
                owned.Objects.Add(mesh);
                view.Add(mesh, sets, 0.6f + 1.2f * (float)rnd.NextDouble());
            }
            Debug.Log($"HADAF_CROWD people={people} seats={seats.Count} chunks={groups.Count}");
            return root;
        }

        static int IdlePose(System.Random r) { double x = r.NextDouble(); return x < 0.78 ? 0 : x < 0.95 ? 1 : 2; }

        static Vector2[] UVs(int[] person, int[] pose)
        {
            int rows = People / Columns;
            float cw = 1f / (Poses * Columns), ch = 1f / rows;
            var uv = new Vector2[person.Length * 4];
            for (int k = 0; k < person.Length; k++)
            {
                int col = (person[k] / rows) * Poses + pose[k], row = person[k] % rows;
                float u0 = col * cw, v0 = row * ch;
                // vertex order: bottom-left, bottom-right, top-right, top-left as seen from the pitch
                uv[k * 4 + 0] = new Vector2(u0, v0); uv[k * 4 + 1] = new Vector2(u0 + cw, v0);
                uv[k * 4 + 2] = new Vector2(u0 + cw, v0 + ch); uv[k * 4 + 3] = new Vector2(u0, v0 + ch);
            }
            return uv;
        }

        // ------------------------------------------------------------------ atlas
        struct Look { public Color Shirt, Trim, Skin, Hair; public bool Cap, Bald; }

        static Look[] Wardrobe()
        {
            var r = new System.Random(5);
            Color[] skins = { new Color(0.96f, 0.80f, 0.68f), new Color(0.87f, 0.68f, 0.52f), new Color(0.74f, 0.54f, 0.38f), new Color(0.55f, 0.38f, 0.26f), new Color(0.36f, 0.24f, 0.17f) };
            Color[] hairs = { new Color(0.06f, 0.05f, 0.05f), new Color(0.18f, 0.12f, 0.08f), new Color(0.36f, 0.24f, 0.13f), new Color(0.72f, 0.58f, 0.34f), new Color(0.55f, 0.55f, 0.55f) };
            Color[] neutral = { new Color(0.10f, 0.12f, 0.18f), new Color(0.08f, 0.08f, 0.09f), new Color(0.45f, 0.46f, 0.48f), new Color(0.30f, 0.34f, 0.22f), new Color(0.40f, 0.14f, 0.16f), new Color(0.70f, 0.64f, 0.52f), new Color(0.85f, 0.86f, 0.86f) };
            Color C(Color32 c) => c;
            var home = MatchView.Kits[0]; var away = MatchView.Kits[2];
            var w = new Look[People];
            for (int p = 0; p < People; p++)
            {
                var l = new Look { Skin = skins[r.Next(skins.Length)], Hair = hairs[r.Next(hairs.Length)], Bald = r.NextDouble() < 0.1 };
                if (p < HomeCount) { bool alt = p >= 6; l.Shirt = alt ? C(home.Trim) : C(home.Shirt); l.Trim = alt ? C(home.Shirt) : C(home.Trim); l.Cap = r.NextDouble() < 0.3; }
                else if (p < AwayFirst + AwayCount) { bool alt = p >= AwayFirst + 5; l.Shirt = alt ? C(away.Shirt) : C(away.Trim); l.Trim = alt ? C(away.Trim) : C(away.Shirt); l.Cap = r.NextDouble() < 0.3; }
                else { l.Shirt = neutral[p - NeutralFirst]; l.Trim = l.Shirt * 0.8f; l.Cap = false; }
                w[p] = l;
            }
            return w;
        }

        static Texture2D Atlas()
        {
            var looks = Wardrobe();
            int rows = People / Columns, W = CellW * Poses * Columns, H = CellH * rows;
            var px = new Color[W * H];
            for (int p = 0; p < People; p++)
                for (int pose = 0; pose < Poses; pose++)
                {
                    int ox = ((p / rows) * Poses + pose) * CellW, oy = (p % rows) * CellH;
                    var cell = Figure(looks[p], pose);
                    for (int y = 0; y < CellH; y++) for (int x = 0; x < CellW; x++) px[(oy + y) * W + ox + x] = cell[y * CellW + x];
                }
            // Mips made here so the cut-out keeps its coverage far away: each level's alpha is boosted (a plain box
            // filter halves thin shapes' alpha per level, and the far stands would empty out).
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "CrowdAtlas", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            tex.SetPixels(px, 0);
            int mw = W, mh = H; var cur = px;
            for (int m = 1; m < tex.mipmapCount; m++)
            {
                int nw = Mathf.Max(1, mw / 2), nh = Mathf.Max(1, mh / 2); var nxt = new Color[nw * nh];
                for (int y = 0; y < nh; y++)
                    for (int x = 0; x < nw; x++)
                    {
                        Color s = Color.clear; float a = 0f;
                        for (int dy = 0; dy < 2; dy++) for (int dx = 0; dx < 2; dx++)
                        {
                            var c = cur[Mathf.Min(mh - 1, y * 2 + dy) * mw + Mathf.Min(mw - 1, x * 2 + dx)];
                            s += new Color(c.r * c.a, c.g * c.a, c.b * c.a, 0f); a += c.a;
                        }
                        var o = a > 0f ? new Color(s.r / a, s.g / a, s.b / a, Mathf.Clamp01(a / 4f * 1.35f)) : Color.clear;
                        nxt[y * nw + x] = o;
                    }
                tex.SetPixels(nxt, m); cur = nxt; mw = nw; mh = nh;
            }
            tex.Apply(false, true);
            return tex;
        }

        /// One seated person, seen from the front, in a 64 x 112 cell (y up). Head top near y 88; arms up reach y 106.
        static Color[] Figure(Look l, int pose)
        {
            var c = new Color[CellW * CellH];
            void Put(int x, int y, Color col) { if (x >= 0 && x < CellW && y >= 0 && y < CellH) c[y * CellW + x] = col; }
            Color Shade(Color b, float k) => new Color(b.r * k, b.g * k, b.b * k, 1f);
            // Torso: shoulders (y 50-58) round into the trunk, slightly narrower at the waist.
            for (int y = 0; y < 60; y++)
                for (int x = 0; x < CellW; x++)
                {
                    float half = y < 50 ? 18f + y * 0.06f : 21f - (y - 50) * (y - 50) * 0.11f;
                    float dx = Mathf.Abs(x + 0.5f - 32f);
                    if (dx > half) continue;
                    float k = 0.80f + 0.25f * (y / 60f) - 0.22f * Mathf.Pow(dx / half, 3f);
                    Color col = l.Shirt;
                    if (y > 53 && dx < 6f) col = l.Trim;                              // collar
                    if (dx > half - 3.5f && y > 30) col = Color.Lerp(l.Shirt, l.Trim, 0.6f);   // shoulder seam / sleeve top
                    Put(x, y, Shade(col, k));
                }
            // Neck and head.
            for (int y = 56; y < 66; y++) for (int x = 28; x < 36; x++) Put(x, y, Shade(l.Skin, 0.85f));
            for (int y = 62; y < 92; y++)
                for (int x = 18; x < 46; x++)
                {
                    float ex = (x + 0.5f - 32f) / 10.5f, ey = (y + 0.5f - 76f) / 12.5f;
                    float d = ex * ex + ey * ey; if (d > 1f) continue;
                    Color col = Shade(l.Skin, 1.02f - 0.25f * ex * ex);
                    bool hair = !l.Bald && (ey > 0.35f + 0.15f * Mathf.Abs(ex) || (Mathf.Abs(ex) > 0.85f && ey > -0.2f));
                    if (hair) col = l.Hair;
                    if (l.Cap && ey > 0.45f) col = Shade(l.Trim, 0.95f);
                    if (l.Cap && ey > 0.3f && ey <= 0.45f) col = Shade(l.Shirt, 0.9f);   // cap brim
                    if (!hair && Mathf.Abs(ey + 0.05f) < 0.08f && Mathf.Abs(Mathf.Abs(ex) - 0.38f) < 0.12f) col = Shade(l.Skin, 0.45f);   // eyes
                    Put(x, y, col);
                }
            // Arms: thick strokes (sleeve, then skin at the hand).
            void Limb(Vector2 a, Vector2 b, float r, Color col)
            {
                for (int y = 0; y < CellH; y++)
                    for (int x = 0; x < CellW; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f); var ab = b - a;
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                        if ((p - (a + ab * t)).magnitude < r) Put(x, y, col);
                    }
            }
            void Arm(Vector2 sh, Vector2 el, Vector2 hand, bool overTorso)
            {
                var sleeve = Shade(l.Shirt, overTorso ? 0.72f : 0.88f);
                Limb(sh, el, 4.2f, sleeve); Limb(el, hand, 3.6f, Color.Lerp(sleeve, Shade(l.Skin, 0.9f), 0.65f));
                Limb(hand, hand, 3.6f, Shade(l.Skin, 0.95f));
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 M(float x, float y) => new Vector2(32f + s * x, y);
                switch (pose)
                {
                    case 0: Arm(M(19, 52), M(22, 30), M(16, 12), false); break;             // arms down, hands on lap
                    case 1: Arm(M(19, 52), M(20, 30), M(3, 38), true); break;               // clapping
                    case 2: Arm(M(19, 54), M(25, 78), M(23, 104), false); break;            // arms up
                    case 3: Arm(M(19, 54), M(24, 76), M(22, 96), false); break;             // holding a scarf up
                }
            }
            if (pose == 3)
                for (int y = 92; y < 101; y++)
                    for (int x = 4; x < 60; x++)
                        Put(x, y, Shade(((x / 7) & 1) == 0 ? l.Shirt : l.Trim, 0.95f - (y - 92) * 0.02f));
            return c;
        }
    }

    /// Drives the crowd's pose changes from the match (score only) and the view's game time.
    public sealed class CrowdView : MonoBehaviour
    {
        struct Chunk { public Mesh Mesh; public Vector2[][] Sets; public float Period, Clock; public int Shown, Uploaded; }
        readonly List<Chunk> _chunks = new List<Chunk>();
        MatchView _view; int _home = -1, _away = -1; float _cheer; int _cheerSet;

        /// Debug: start a goal celebration now (set 2 = home fans, 3 = away fans).
        public void Cheer(int set, float seconds) { _cheerSet = set; _cheer = seconds; }

        public void Add(Mesh m, Vector2[][] sets, float period) => _chunks.Add(new Chunk { Mesh = m, Sets = sets, Period = period, Clock = period * 0.5f });

        void LateUpdate()
        {
            if (!_view) _view = GetComponentInParent<MatchView>();
            if (!_view || _view.Simulation == null) return;
            var sim = _view.Simulation;
            if (_home < 0) { _home = sim.HomeGoals; _away = sim.AwayGoals; }
            if (sim.HomeGoals > _home) { _cheer = 9f; _cheerSet = 2; }
            if (sim.AwayGoals > _away) { _cheer = 9f; _cheerSet = 3; }
            _home = sim.HomeGoals; _away = sim.AwayGoals;
            float dt = Mathf.Max(0f, _view.FrameGameDt);
            if (_cheer > 0f) _cheer -= Mathf.Max(dt, Time.unscaledDeltaTime);   // the celebration also runs during the goal pause
            for (int i = 0; i < _chunks.Count; i++)
            {
                var c = _chunks[i];
                int want;
                if (_cheer > 0f) want = _cheerSet;
                else
                {
                    c.Clock += dt;
                    if (c.Clock >= c.Period) { c.Clock -= c.Period; c.Shown = c.Shown == 0 ? 1 : 0; }
                    want = c.Shown;
                }
                if (c.Mesh && c.Uploaded != want) { c.Mesh.uv = c.Sets[want]; c.Uploaded = want; }   // UVs only when the pose set changes
                _chunks[i] = c;
            }
        }
    }
}
