using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hadaf.Presentation
{
    /// M4: the first Hadaf stadium, an original bowl built in code (no external asset). Presentation only.
    /// Plan, as offsets from the pitch boundary (the corners round off with radius = offset):
    ///    0-5 m    grass (the pitch plane)          3.5 m      advertising boards (fictional brands)
    ///    5-10 m   apron: tunnel mouth, two dugouts 10 m       front wall, 2.5 m high
    ///   10-27.6   lower tier: 22 rows (0.8 x 0.42 m)          27.6-31.5 concourse at 11.7 m
    ///   31.5-46.8 upper tier: 18 rows (0.85 x 0.55 m) from 14.5 m; back wall to the roof
    ///   24-50 m   roof, 28 m at the front edge rising to 30 m; the broadcast camera (24 m high, 28 m behind
    ///             the near touch line) sits under its front edge, above the lower tier, like a gantry.
    /// Every part is merged into one mesh per material (about 10 draw calls).
    public static class Stadium
    {
        public const float WallOffset = 10f, WallHeight = 2.5f;
        const int LowerRows = 22, UpperRows = 18;
        const float LowerTread = 0.8f, LowerRiser = 0.42f, UpperTread = 0.85f, UpperRiser = 0.55f;
        const float UpperFront = 31.5f, UpperBase = 14.5f, RoofFront = 24f, RoofBack = 50f, RoofLow = 28f, RoofHigh = 30f;
        const float BoardOffset = 3.5f, BoardHeight = 0.9f;
        const float TunnelHalfWidth = 3f;

        /// On by default; "-stadium off" leaves the bare pitch (as before M4 stadium work).
        public static bool Disabled()
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-stadium" && a[i + 1] == "off") return true;
            return false;
        }

        /// "-crowd off" leaves the stands empty.
        public static bool CrowdDisabled()
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-crowd" && a[i + 1] == "off") return true;
            return false;
        }

        // ------------------------------------------------------------------ outline
        /// Closed loop around the pitch rectangle: points on the rectangle with their outward normals. A point at
        /// offset d is Base + Normal * d, so every offset is the same loop with rounded corners of radius d, and
        /// rows built from the same samples line up quad for quad.
        struct Loop { public Vector3[] Base, Normal; public bool[] Tunnel; }

        static Loop Outline(float hx, float hz)
        {
            var b = new List<Vector3>(); var n = new List<Vector3>(); var tun = new List<bool>();
            // Counter-clockwise seen from above, starting at the near-side left corner (-hx, -hz); the near side
            // (z < 0) is the camera side. Long sides in 35 segments (3 m), short sides in 20, corners in 10.
            var corners = new[] { new Vector3(-hx, 0, -hz), new Vector3(hx, 0, -hz), new Vector3(hx, 0, hz), new Vector3(-hx, 0, hz) };
            var sideN = new[] { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
            for (int s = 0; s < 4; s++)
            {
                Vector3 a = corners[s], c = corners[(s + 1) % 4];
                int segs = s % 2 == 0 ? 35 : 20;
                var ts = new List<float>();
                for (int k = 0; k < segs; k++) ts.Add(k / (float)segs);
                if (s == 0)   // near side: exact breakpoints at the tunnel edges
                {
                    ts.RemoveAll(t => Mathf.Abs(Mathf.Lerp(a.x, c.x, t)) < TunnelHalfWidth + 1f);
                    ts.Add(Mathf.InverseLerp(a.x, c.x, -TunnelHalfWidth)); ts.Add(Mathf.InverseLerp(a.x, c.x, TunnelHalfWidth));
                    ts.Sort();
                }
                foreach (var t in ts)
                {
                    b.Add(Vector3.Lerp(a, c, t)); n.Add(sideN[s]); tun.Add(false);
                }
                // corner arc from this side's normal to the next side's normal, around corner c
                for (int k = 0; k < 10; k++)
                {
                    float t = k / 10f;
                    b.Add(c); n.Add(Vector3.Slerp(sideN[s], sideN[(s + 1) % 4], t).normalized); tun.Add(false);
                }
            }
            // Tunnel: the two near-side segments either side of x = 0 (x in -3..3).
            for (int i = 0; i < b.Count; i++)
            {
                int j = (i + 1) % b.Count;
                if (n[i] == Vector3.back && n[j] == Vector3.back && b[i].z == b[j].z && Mathf.Abs((b[i].x + b[j].x) * 0.5f) < TunnelHalfWidth) tun[i] = true;
            }
            return new Loop { Base = b.ToArray(), Normal = n.ToArray(), Tunnel = tun.ToArray() };
        }

        // ------------------------------------------------------------------ mesh building
        sealed class Builder
        {
            public readonly List<Vector3> V = new List<Vector3>(); public readonly List<Vector2> U = new List<Vector2>(); public readonly List<int> T = new List<int>();
            /// Quad a-b-c-d (in order around it) facing roughly `face`.
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 face)
            {
                int i = V.Count;
                V.Add(a); V.Add(b); V.Add(c); V.Add(d); U.Add(ua); U.Add(ub); U.Add(uc); U.Add(ud);
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), face) < 0;
                if (flip) T.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                else T.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 face, float uScale = 0.25f)
            {
                float w = (b - a).magnitude * uScale, h = (d - a).magnitude * uScale;
                Quad(a, b, c, d, new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, h), new Vector2(0, h), face);
            }
            public void Box(Vector3 min, Vector3 max, Vector3 skipFace = default)
            {
                Vector3 p(float x, float y, float z) => new Vector3(x, y, z);
                if (skipFace != Vector3.up) Quad(p(min.x, max.y, min.z), p(max.x, max.y, min.z), p(max.x, max.y, max.z), p(min.x, max.y, max.z), Vector3.up);
                if (skipFace != Vector3.back) Quad(p(min.x, min.y, min.z), p(max.x, min.y, min.z), p(max.x, max.y, min.z), p(min.x, max.y, min.z), Vector3.back);
                if (skipFace != Vector3.forward) Quad(p(min.x, min.y, max.z), p(max.x, min.y, max.z), p(max.x, max.y, max.z), p(min.x, max.y, max.z), Vector3.forward);
                if (skipFace != Vector3.left) Quad(p(min.x, min.y, min.z), p(min.x, min.y, max.z), p(min.x, max.y, max.z), p(min.x, max.y, min.z), Vector3.left);
                if (skipFace != Vector3.right) Quad(p(max.x, min.y, min.z), p(max.x, min.y, max.z), p(max.x, max.y, max.z), p(max.x, max.y, min.z), Vector3.right);
            }
            public Mesh Build(string name)
            {
                var m = new Mesh { name = name, indexFormat = V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(V); m.SetUVs(0, U); m.SetTriangles(T, 0);
                m.RecalculateNormals(); m.RecalculateBounds();
                return m;
            }
        }

        // ------------------------------------------------------------------ build
        public static GameObject Build(Transform parent, float pitchLength, float pitchWidth, Shader lit, Shader unlit, bool lampsOn, Material crowd = null)
        {
            var root = new GameObject("Stadium");
            root.transform.SetParent(parent, false);
            var loop = Outline(pitchLength * 0.5f, pitchWidth * 0.5f);
            int N = loop.Base.Length;
            Vector3 At(int i, float off, float y) { var p = loop.Base[i % N] + loop.Normal[i % N] * off; p.y = y; return p; }

            var tread = new Builder(); var riser = new Builder(); var seats = new Builder(); var roof = new Builder();
            var fascia = new Builder(); var wall = new Builder(); var dark = new Builder(); var boards = new Builder();
            var boardBack = new Builder(); var shell = new Builder();

            // Arc length along a loop at a given offset, for seat UVs (one seat block = 9.2 m: 16 seats + aisle).
            float[] ArcAt(float off)
            {
                var s = new float[N + 1];
                for (int i = 0; i < N; i++) s[i + 1] = s[i] + (At(i + 1, off, 0) - At(i, off, 0)).magnitude;
                return s;
            }
            const float SeatBlock = 9.2f;

            var seatList = new List<Crowd.Seat>();
            void Tier(float front, float baseY, float floorY, int rows, float tr, float rs, bool tunnelUnder)
            {
                bool upper = !tunnelUnder;
                // Front wall of the tier from floorY to baseY (the tunnel mouth is left open in the lower one).
                for (int i = 0; i < N; i++)
                    if (!(tunnelUnder && loop.Tunnel[i]))
                        wall.Quad(At(i, front, floorY), At(i + 1, front, floorY), At(i + 1, front, baseY), At(i, front, baseY), -loop.Normal[i], 0.5f);
                for (int r = 0; r < rows; r++)
                {
                    float o0 = front + r * tr, o1 = o0 + tr, y = baseY + r * rs, so = o0 + tr * 0.6f;
                    var arc = ArcAt(so);
                    for (int i = 0; i < N; i++)
                    {
                        Vector3 inward = -loop.Normal[i];
                        if (r > 0) riser.Quad(At(i, o0, y - rs), At(i + 1, o0, y - rs), At(i + 1, o0, y), At(i, o0, y), inward, 0.5f);
                        tread.Quad(At(i, o0, y), At(i + 1, o0, y), At(i + 1, o1, y), At(i, o1, y), Vector3.up, 0.5f);
                        // Seat backs: a 0.45 m strip 60 % into the tread, facing the pitch, textured in seat blocks.
                        float u0 = arc[i] / SeatBlock, u1 = arc[i + 1] / SeatBlock;
                        seats.Quad(At(i, so, y), At(i + 1, so, y), At(i + 1, so, y + 0.45f), At(i, so, y + 0.45f),
                                   new Vector2(u0, 0), new Vector2(u1, 0), new Vector2(u1, 1), new Vector2(u0, 1), inward);
                        // Seats for the crowd: every 0.5 m of this row's arc, skipping the aisles (as painted).
                        for (float sa = Mathf.Ceil((arc[i] - 0.25f) / 0.5f) * 0.5f + 0.25f; sa < arc[i + 1]; sa += 0.5f)
                        {
                            if (Mathf.Repeat(sa, SeatBlock) >= 8f) continue;
                            float f = (sa - arc[i]) / Mathf.Max(arc[i + 1] - arc[i], 1e-4f);
                            var pos = Vector3.Lerp(At(i, so, y), At(i + 1, so, y), f);
                            var nrm = loop.Normal[i];
                            int section = nrm.x < -0.7f ? 0 : nrm.x > 0.7f ? 1 : 2;
                            bool corner = Mathf.Abs(nrm.x) > 0.2f && Mathf.Abs(nrm.z) > 0.2f;
                            float fill = (upper ? 0.82f : 0.92f) - (corner ? 0.2f : 0f) - (upper ? r * 0.008f : 0f);
                            seatList.Add(new Crowd.Seat { Pos = pos, Inward = -nrm, Segment = i, Upper = upper, Fill = fill, Section = section });
                        }
                    }
                }
                // Last riser up to the back of the tier.
                for (int i = 0; i < N; i++)
                {
                    float o = front + rows * tr, y = baseY + (rows - 1) * rs;
                    riser.Quad(At(i, o, y), At(i + 1, o, y), At(i + 1, o, y + rs), At(i, o, y + rs), -loop.Normal[i], 0.5f);
                }
            }

            // Lower tier: front wall at 10 m, 0 -> 2.5 m, then 22 rows.
            Tier(WallOffset, WallHeight, 0f, LowerRows, LowerTread, LowerRiser, true);
            float lowerTop = WallHeight + (LowerRows - 1) * LowerRiser + LowerRiser, lowerBack = WallOffset + LowerRows * LowerTread;
            // Concourse floor between the tiers, and the upper tier (its front wall rises from the concourse).
            for (int i = 0; i < N; i++)
                tread.Quad(At(i, lowerBack, lowerTop), At(i + 1, lowerBack, lowerTop), At(i + 1, UpperFront, lowerTop), At(i, UpperFront, lowerTop), Vector3.up, 0.5f);
            Tier(UpperFront, UpperBase, lowerTop, UpperRows, UpperTread, UpperRiser, false);
            float upperTop = UpperBase + UpperRows * UpperRiser, upperBack = UpperFront + UpperRows * UpperTread;
            // Back wall from the last row up to the roof, and the outside face from the ground.
            for (int i = 0; i < N; i++)
            {
                float yRoof = Mathf.Lerp(RoofLow, RoofHigh, (upperBack - RoofFront) / (RoofBack - RoofFront));
                wall.Quad(At(i, upperBack, upperTop), At(i + 1, upperBack, upperTop), At(i + 1, upperBack, yRoof), At(i, upperBack, yRoof), -loop.Normal[i], 0.5f);
                shell.Quad(At(i, upperBack + 0.5f, 0f), At(i + 1, upperBack + 0.5f, 0f), At(i + 1, upperBack + 0.5f, yRoof), At(i, upperBack + 0.5f, yRoof), loop.Normal[i], 0.25f);
            }
            // Roof: underside (seen from the pitch), top, and the front fascia.
            for (int i = 0; i < N; i++)
            {
                roof.Quad(At(i, RoofFront, RoofLow), At(i + 1, RoofFront, RoofLow), At(i + 1, RoofBack, RoofHigh), At(i, RoofBack, RoofHigh), Vector3.down, 0.2f);
                shell.Quad(At(i, RoofFront, RoofLow + 0.6f), At(i + 1, RoofFront, RoofLow + 0.6f), At(i + 1, RoofBack, RoofHigh + 0.6f), At(i, RoofBack, RoofHigh + 0.6f), Vector3.up, 0.1f);
                fascia.Quad(At(i, RoofFront, RoofLow - 1.4f), At(i + 1, RoofFront, RoofLow - 1.4f), At(i + 1, RoofFront, RoofLow + 0.6f), At(i, RoofFront, RoofLow + 0.6f), -loop.Normal[i], 0.25f);
            }

            // Floodlights: a ring of lamp panels hung below the roof's front edge, one per outline segment (about every
            // 3 m), tilted 50 degrees down toward the pitch, each in a dark housing.
            var lamps = new Builder();
            for (int i = 0; i < N; i++)
            {
                var a = At(i, RoofFront - 0.5f, 0f); var b = At(i + 1, RoofFront - 0.5f, 0f);
                var tan = b - a; float len = tan.magnitude; if (len < 0.5f) continue;
                tan /= len;
                var mid = (a + b) * 0.5f; mid.y = RoofLow - 2.0f;   // hung just below and in front of the fascia
                var inward = Vector3.Cross(Vector3.up, tan).normalized;   // toward the pitch (the loop runs counter-clockwise)
                if (Vector3.Dot(inward, -loop.Normal[i]) < 0) inward = -inward;
                var face = (inward * Mathf.Cos(50f * Mathf.Deg2Rad) + Vector3.down * Mathf.Sin(50f * Mathf.Deg2Rad)).normalized;
                var up = Vector3.Cross(tan, face).normalized; if (up.y < 0) up = -up;
                float hw = Mathf.Min(0.9f, len * 0.35f), hh = 0.38f;
                lamps.Quad(mid - tan * hw - up * hh, mid + tan * hw - up * hh, mid + tan * hw + up * hh, mid - tan * hw + up * hh, face);
                var back = -face * 0.12f; float m = 0.12f;
                dark.Quad(mid - tan * (hw + m) - up * (hh + m) + back, mid + tan * (hw + m) - up * (hh + m) + back, mid + tan * (hw + m) + up * (hh + m) + back, mid - tan * (hw + m) + up * (hh + m) + back, face);
                dark.Quad(mid - tan * (hw + m) - up * (hh + m) + back, mid + tan * (hw + m) - up * (hh + m) + back, mid + tan * (hw + m) + up * (hh + m) + back, mid - tan * (hw + m) + up * (hh + m) + back, -face);
            }

            // Tunnel (near side, x -3..3): a dark passage under the lower tier and a short covered walkway.
            float zw = -(pitchWidth * 0.5f + WallOffset);
            dark.Quad(new Vector3(-TunnelHalfWidth, 0.01f, zw - 6f), new Vector3(TunnelHalfWidth, 0.01f, zw - 6f), new Vector3(TunnelHalfWidth, WallHeight, zw - 6f), new Vector3(-TunnelHalfWidth, WallHeight, zw - 6f), Vector3.forward);
            dark.Quad(new Vector3(-TunnelHalfWidth, WallHeight, zw), new Vector3(TunnelHalfWidth, WallHeight, zw), new Vector3(TunnelHalfWidth, WallHeight, zw - 6f), new Vector3(-TunnelHalfWidth, WallHeight, zw - 6f), Vector3.down);
            for (int s = -1; s <= 1; s += 2)
                dark.Quad(new Vector3(s * TunnelHalfWidth, 0, zw), new Vector3(s * TunnelHalfWidth, 0, zw - 6f), new Vector3(s * TunnelHalfWidth, WallHeight, zw - 6f), new Vector3(s * TunnelHalfWidth, WallHeight, zw), new Vector3(-s, 0, 0));
            // walkway canopy out to 6 m behind the line: roof and two sides, open towards the pitch
            float zc = -(pitchWidth * 0.5f + 6f);
            shell.Box(new Vector3(-TunnelHalfWidth - 0.15f, 2.4f, zw), new Vector3(TunnelHalfWidth + 0.15f, 2.6f, zc));
            for (int s = -1; s <= 1; s += 2)
                shell.Box(new Vector3(s * TunnelHalfWidth - 0.15f, 0f, zw), new Vector3(s * TunnelHalfWidth + 0.15f, 2.4f, zc));
            dark.Quad(new Vector3(-TunnelHalfWidth, 2.39f, zw), new Vector3(TunnelHalfWidth, 2.39f, zw), new Vector3(TunnelHalfWidth, 2.39f, zc), new Vector3(-TunnelHalfWidth, 2.39f, zc), Vector3.down);

            // Dugouts: x 6.5..14.5 each side of the tunnel, 2.5 m deep at 6.5-9 m behind the line, open to the pitch.
            for (int s = -1; s <= 1; s += 2)
            {
                float x0 = s < 0 ? -14.5f : 6.5f, x1 = x0 + 8f, z0 = -(pitchWidth * 0.5f + 9f), z1 = -(pitchWidth * 0.5f + 6.5f);
                shell.Box(new Vector3(x0, 2.0f, z0), new Vector3(x1, 2.15f, z1));                 // roof
                shell.Box(new Vector3(x0, 0f, z0 - 0.15f), new Vector3(x1, 2.15f, z0));           // back
                shell.Box(new Vector3(x0 - 0.12f, 0f, z0), new Vector3(x0, 2.15f, z1));           // sides
                shell.Box(new Vector3(x1, 0f, z0), new Vector3(x1 + 0.12f, 2.15f, z1));
                dark.Quad(new Vector3(x0, 0.02f, z0), new Vector3(x1, 0.02f, z0), new Vector3(x1, 1.99f, z0), new Vector3(x0, 1.99f, z0), Vector3.forward);   // inside back
                dark.Box(new Vector3(x0 + 0.2f, 0f, z0), new Vector3(x1 - 0.2f, 0.45f, z0 + 0.6f));                                                         // bench
            }

            // Advertising boards: 0.9 m high, 3.5 m behind the lines, along the four straight sides.
            float hx = pitchLength * 0.5f, hz = pitchWidth * 0.5f;
            void Board(Vector3 a, Vector3 b, Vector3 face)
            {
                float len = (b - a).magnitude; Vector3 back = -face * 0.08f, up = Vector3.up * BoardHeight;
                float u = len / (BoardPanel * Brands.Length);
                boards.Quad(a + Vector3.up * 0.05f, b + Vector3.up * 0.05f, b + up, a + up, new Vector2(u, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(u, 1), face);   // u runs right-to-left from a to b: reads correctly from the pitch
                boardBack.Quad(a + back, b + back, b + back + up, a + back + up, -face);
                boardBack.Quad(a + up, b + up, b + up + back, a + up + back, Vector3.up);
            }
            Board(new Vector3(-hx + 2f, 0, -hz - BoardOffset), new Vector3(hx - 2f, 0, -hz - BoardOffset), Vector3.forward);
            Board(new Vector3(hx - 2f, 0, hz + BoardOffset), new Vector3(-hx + 2f, 0, hz + BoardOffset), Vector3.back);
            Board(new Vector3(-hx - BoardOffset, 0, hz - 4f), new Vector3(-hx - BoardOffset, 0, -hz + 4f), Vector3.right);
            Board(new Vector3(hx + BoardOffset, 0, -hz + 4f), new Vector3(hx + BoardOffset, 0, hz - 4f), Vector3.left);

            // Ground around the pitch (apron and beyond), just under the pitch plane.
            var ground = new Builder();
            ground.Quad(new Vector3(-170, -0.05f, -130), new Vector3(170, -0.05f, -130), new Vector3(170, -0.05f, 130), new Vector3(-170, -0.05f, 130), Vector3.up, 0.1f);

            // Materials (textures made in code).
            var owned = root.AddComponent<StadiumResources>();
            Material Lit(string name, Texture2D tex, Color tint, float smooth = 0.15f)
            {
                var m = new Material(lit) { name = name };
                owned.Objects.Add(m); owned.Objects.Add(tex);
                m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", tint); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
                return m;
            }
            var concrete = Noise(128, 0.82f, 0.08f, 11);
            Add(root, "Treads", tread.Build("Treads"), Lit("Tread", concrete, new Color(0.62f, 0.63f, 0.64f)));
            Add(root, "Risers", riser.Build("Risers"), Lit("Riser", concrete, new Color(0.40f, 0.41f, 0.43f)));
            Add(root, "Seats", seats.Build("Seats"), Lit("Seats", SeatTexture(), Color.white, 0.35f));
            Add(root, "Walls", wall.Build("Walls"), Lit("Wall", WallTexture(), Color.white, 0.2f));
            Add(root, "Roof", roof.Build("Roof"), Lit("RoofUnder", RoofTexture(), Color.white, 0.25f));
            Add(root, "Fascia", fascia.Build("Fascia"), Lit("Fascia", concrete, new Color(0.92f, 0.93f, 0.94f), 0.4f));
            Add(root, "Shell", shell.Build("Shell"), Lit("Shell", concrete, new Color(0.78f, 0.79f, 0.80f), 0.3f));
            Add(root, "Dark", dark.Build("Dark"), Lit("Dark", concrete, new Color(0.06f, 0.065f, 0.07f), 0.1f));
            Add(root, "BoardBacks", boardBack.Build("BoardBacks"), Lit("BoardBack", concrete, new Color(0.08f, 0.09f, 0.1f), 0.2f));
            Add(root, "Ground", ground.Build("Ground"), Lit("Ground", Noise(128, 0.5f, 0.12f, 5), new Color(0.22f, 0.34f, 0.19f), 0.05f));
            Add(root, "Boards", boards.Build("Boards"), Lit("Boards", BoardTexture(), Color.white, 0.45f)).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // Lamps: unlit; switched on (HDR white, so the bloom catches them) for evening and night, a dull grey by day.
            var lampMat = new Material(unlit) { name = "Lamps" }; owned.Objects.Add(lampMat);
            lampMat.SetColor("_BaseColor", lampsOn ? new Color(4.2f, 4.0f, 3.7f) : new Color(0.62f, 0.64f, 0.66f));
            var lr = Add(root, "Lamps", lamps.Build("Lamps"), lampMat).GetComponent<MeshRenderer>();
            lr.shadowCastingMode = ShadowCastingMode.Off;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>()) owned.Objects.Add(mf.sharedMesh);
            if (crowd && !CrowdDisabled()) Crowd.Build(root.transform, seatList, crowd, owned);
            Debug.Log($"HADAF_STADIUM built loop={N} tris={(tread.T.Count + riser.T.Count + seats.T.Count + wall.T.Count + roof.T.Count + fascia.T.Count + shell.T.Count + dark.T.Count + boards.T.Count + boardBack.T.Count) / 3}");
            return root;
        }

        static GameObject Add(GameObject root, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            return go;
        }

        // ------------------------------------------------------------------ textures
        static Texture2D Make(int w, int h, Color32[] px, string name, bool repeat = true)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, anisoLevel = 4 };
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        /// Grey value noise around `level` (fixed seed: the same stadium every run).
        static Texture2D Noise(int n, float level, float amp, int seed)
        {
            var px = new Color32[n * n]; var rnd = new System.Random(seed);
            for (int i = 0; i < px.Length; i++)
            {
                int x = i % n, y = i / n;
                float v = level + (Mathf.PerlinNoise(x * 0.06f + seed, y * 0.06f) - 0.5f) * amp * 2f + ((float)rnd.NextDouble() - 0.5f) * amp;
                byte g = (byte)Mathf.Clamp(v * 255f, 0, 255); px[i] = new Color32(g, g, g, 255);
            }
            return Make(n, n, px, "Noise" + seed);
        }

        /// One seat block (u 0..1 = 9.2 m): 16 seats of 0.5 m in the Hadaf teal with dark gaps, then a 1.2 m aisle.
        static Texture2D SeatTexture()
        {
            const int W = 512, H = 32; var px = new Color32[W * H];
            Color32 seat = new Color32(18, 112, 118, 255), seatDark = new Color32(12, 78, 84, 255), gap = new Color32(28, 30, 32, 255), aisle = new Color32(96, 98, 100, 255);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float m = x / (float)W * 9.2f;                     // metres into the block
                    Color32 c;
                    if (m >= 8f) c = aisle;
                    else
                    {
                        float f = m / 0.5f - Mathf.Floor(m / 0.5f), v = y / (float)H;
                        bool inSeat = f > 0.08f && f < 0.92f && v > 0.05f && v < 0.95f - Mathf.Pow(Mathf.Abs(f - 0.5f) * 2f, 4f) * 0.3f;
                        c = inSeat ? Color32.Lerp(seatDark, seat, v) : gap;
                    }
                    px[y * W + x] = c;
                }
            return Make(W, H, px, "Seats");
        }

        /// Front walls: Hadaf teal with a white band at the top (u repeats every 4 m at the 0.5 scale used).
        static Texture2D WallTexture()
        {
            const int N = 64; var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float v = y / (float)N;
                    px[y * N + x] = (v % 1f) > 0.9f ? new Color32(230, 232, 228, 255) : new Color32(14, 70, 76, 255);
                }
            return Make(N, N, px, "Wall");
        }

        /// Roof underside: steel panels with darker beams every 5 m (u at 0.2 scale: one texture = 5 m).
        static Texture2D RoofTexture()
        {
            const int N = 128; var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    bool beam = x < 10 || y < 4;
                    byte g = (byte)(beam ? 70 : 150 + (y / 16 % 2) * 8);
                    px[y * N + x] = new Color32(g, g, (byte)(g + 4), 255);
                }
            return Make(N, N, px, "Roof");
        }

        // ---- advertising boards
        public const float BoardPanel = 12f;   // metres per brand panel
        /// Fictional brands only (invented names, no real company): name, background, text colour.
        static readonly (string Name, Color32 Bg, Color32 Fg)[] Brands =
        {
            ("HADAF", new Color32(14, 70, 76, 255), new Color32(240, 240, 236, 255)),
            ("ORVANTA", new Color32(200, 40, 50, 255), new Color32(255, 255, 255, 255)),
            ("TELVIQ", new Color32(20, 24, 30, 255), new Color32(80, 220, 160, 255)),
            ("MIRZALO", new Color32(250, 196, 40, 255), new Color32(30, 30, 30, 255)),
            ("KAVENO", new Color32(36, 80, 170, 255), new Color32(255, 255, 255, 255)),
            ("ZUREL", new Color32(240, 240, 236, 255), new Color32(170, 30, 90, 255)),
        };

        /// The board strip: one texture holding all brand panels side by side (u 0..1 = one panel, the brands
        /// follow each other via the texture's width: u is in panels, the texture covers 6 panels).
        static Texture2D BoardTexture()
        {
            int P = Brands.Length, PW = 672, W = PW * P, H = 48;   // 56 texels per metre
            var px = new Color32[W * H];
            for (int b = 0; b < P; b++)
            {
                var (name, bg, fg) = Brands[b];
                for (int y = 0; y < H; y++) for (int x = 0; x < PW; x++) px[y * W + b * PW + x] = bg;
                DrawText(px, W, name, b * PW + PW / 2f, H * 0.5f, H * 0.62f, fg);
            }
            return Make(W, H, px, "Boards");
        }

        /// Draws capitals and digits with the Hadaf stroke font (KitPainter.FontStrokes), centred at (cx, cy),
        /// letters `h` texels tall, anti-aliased by distance to the strokes.
        static void DrawText(Color32[] px, int W, string text, float cx, float cy, float h, Color32 fg)
        {
            float w = h * 0.62f, gap = h * 0.26f, stroke = h * 0.1f;
            float total = text.Length * w + (text.Length - 1) * gap, x0 = cx - total * 0.5f;
            int H = px.Length / W;
            for (int c = 0; c < text.Length; c++)
            {
                char ch = char.ToUpperInvariant(text[c]);
                int g = ch >= '0' && ch <= '9' ? ch - '0' : ch >= 'A' && ch <= 'Z' ? 10 + ch - 'A' : -1;
                if (g < 0) continue;
                float lx = x0 + c * (w + gap), by = cy - h * 0.5f;
                int xa = Mathf.Max(0, (int)(lx - stroke - 2)), xb = Mathf.Min(W - 1, (int)(lx + w + stroke + 2));
                int ya = Mathf.Max(0, (int)(by - stroke - 2)), yb = Mathf.Min(H - 1, (int)(by + h + stroke + 2));
                for (int y = ya; y <= yb; y++)
                    for (int x = xa; x <= xb; x++)
                    {
                        float best = 1e9f; var p = new Vector2(x + 0.5f, y + 0.5f);
                        foreach (var line in KitPainter.FontStrokes[g])
                            for (int k = 0; k + 3 < line.Length; k += 2)
                            {
                                var a = new Vector2(lx + line[k] * w, by + line[k + 1] * h);
                                var b = new Vector2(lx + line[k + 2] * w, by + line[k + 3] * h);
                                var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                                best = Mathf.Min(best, (p - (a + ab * t)).magnitude);
                            }
                        float al = Mathf.Clamp01(stroke + 0.5f - best);
                        if (al > 0f) px[y * W + x] = Color32.Lerp(px[y * W + x], fg, al);
                    }
            }
        }
    }

    /// Frees the stadium's generated meshes, materials and textures with it.
    public sealed class StadiumResources : MonoBehaviour
    {
        public readonly List<UnityEngine.Object> Objects = new List<UnityEngine.Object>();
        void OnDestroy() { foreach (var o in Objects) if (o) Destroy(o); }
    }
}
