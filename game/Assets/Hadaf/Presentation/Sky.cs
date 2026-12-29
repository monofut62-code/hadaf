using UnityEngine;
using UnityEngine.Rendering;

namespace Hadaf.Presentation
{
    /// M4: an original sky for each lighting preset, painted in code onto an unlit dome (no skybox asset).
    ///   day      blue gradient, scattered fair-weather clouds, sun glow
    ///   evening  warm horizon toward the low sun, pink-lit clouds, deep blue zenith
    ///   night    near-black zenith, stars, the stadium's light haze low on the horizon
    /// The dome is centred on the pitch, 500 m out (inside the cameras' 600 m far plane), from 10 degrees below the
    /// horizon to the zenith, so the stadium's open top and the gaps over the corners always show sky.
    public static class Sky
    {
        const float Radius = 500f;
        const int Seg = 64, Rings = 20, TexW = 1024, TexH = 256;
        const float MinElev = -10f;

        public static GameObject Build(Transform parent, string preset, Vector3 sunDir, Shader unlit, System.Func<Vector3, Color> air = null)
        {
            var go = new GameObject("Sky");
            go.transform.SetParent(parent, false);
            var mesh = Dome();
            var tex = Paint(preset, sunDir.normalized, air);
            var mat = new Material(unlit) { name = "Sky" };
            mat.SetTexture("_BaseMap", tex); mat.SetColor("_BaseColor", Color.white);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            var res = go.AddComponent<StadiumResources>();
            res.Objects.Add(mesh); res.Objects.Add(tex); res.Objects.Add(mat);
            return go;
        }

        /// Elevation of texture row v (0..1), degrees.
        static float Elev(float v) => MinElev + v * (90f - MinElev);

        static Mesh Dome()
        {
            var v = new Vector3[(Seg + 1) * (Rings + 1)]; var uv = new Vector2[v.Length];
            for (int r = 0; r <= Rings; r++)
                for (int s = 0; s <= Seg; s++)
                {
                    float fv = r / (float)Rings, fu = s / (float)Seg;
                    float e = Elev(fv) * Mathf.Deg2Rad, a = fu * Mathf.PI * 2f;
                    int i = r * (Seg + 1) + s;
                    v[i] = new Vector3(Mathf.Cos(e) * Mathf.Sin(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Cos(a)) * Radius;
                    uv[i] = new Vector2(fu, fv);
                }
            var t = new int[Seg * Rings * 6]; int k = 0;
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Seg; s++)
                {
                    int a = r * (Seg + 1) + s, b = a + 1, c = a + Seg + 1, d = c + 1;
                    // wound to face inward (seen from the centre)
                    t[k++] = a; t[k++] = d; t[k++] = b; t[k++] = a; t[k++] = c; t[k++] = d;
                }
            var m = new Mesh { name = "SkyDome", vertices = v, uv = uv, triangles = t };
            m.bounds = new Bounds(Vector3.zero, Vector3.one * Radius * 2f);
            return m;
        }

        static float Fbm(float x, float y, int oct)
        {
            float s = 0f, amp = 0.5f, f = 1f;
            for (int o = 0; o < oct; o++) { s += amp * Mathf.PerlinNoise(x * f + 31.7f * o, y * f + 17.3f * o); amp *= 0.5f; f *= 2.03f; }
            return s / (1f - Mathf.Pow(0.5f, oct));
        }

        static Texture2D Paint(string preset, Vector3 sun, System.Func<Vector3, Color> air)
        {
            var px = new Color[TexW * TexH];
            var rnd = new System.Random(2026);
            bool night = preset == "night", evening = preset == "evening";
            Color zenith = night ? new Color(0.010f, 0.014f, 0.035f) : evening ? new Color(0.13f, 0.17f, 0.36f) : new Color(0.22f, 0.42f, 0.78f);
            Color mid = night ? new Color(0.025f, 0.032f, 0.06f) : evening ? new Color(0.50f, 0.40f, 0.52f) : new Color(0.45f, 0.62f, 0.86f);
            Color horizon = night ? new Color(0.10f, 0.095f, 0.09f) : evening ? new Color(0.98f, 0.62f, 0.36f) : new Color(0.74f, 0.83f, 0.92f);
            for (int y = 0; y < TexH; y++)
            {
                float e = Elev((y + 0.5f) / TexH) * Mathf.Deg2Rad;
                for (int x = 0; x < TexW; x++)
                {
                    float a = (x + 0.5f) / TexW * Mathf.PI * 2f;
                    var d = new Vector3(Mathf.Cos(e) * Mathf.Sin(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Cos(a));
                    float h = Mathf.Clamp01(d.y);
                    Color c = h < 0.25f ? Color.Lerp(horizon, mid, h / 0.25f) : Color.Lerp(mid, zenith, Mathf.Pow((h - 0.25f) / 0.75f, 0.7f));
                    float toSun = Mathf.Max(0f, Vector3.Dot(d, sun));
                    if (air != null)      // worked out from what air does with light (HaibaAir.cs); here only the disc of the sun
                    {
                        c = air(d); if (!night) c += (evening ? new Color(1f, 0.78f, 0.45f) : new Color(1f, 0.97f, 0.9f)) * (Mathf.Pow(toSun, 1500f) * 3f);
                    }
                    else if (evening)
                    {
                        // the horizon glows hotter toward the sun, fading round the sky
                        float glow = Mathf.Pow(toSun, 6f) * (1f - h);
                        c = Color.Lerp(c, new Color(1f, 0.55f, 0.25f), glow * 0.8f);
                        c += new Color(1f, 0.8f, 0.5f) * Mathf.Pow(toSun, 300f) * 2.5f;   // sun disc and halo
                    }
                    else if (!night)
                        c += new Color(1f, 0.97f, 0.9f) * (Mathf.Pow(toSun, 900f) * 3f + Mathf.Pow(toSun, 40f) * 0.15f);
                    if (d.y > 0.02f && !night)
                    {
                        // clouds on a flat layer: project the view ray onto it, so they shrink and thin toward the horizon
                        float k = 1f / (d.y + 0.08f);
                        float cx = d.x * k * 1.4f, cz = d.z * k * 1.4f;
                        float n = Fbm(cx + 11f, cz + 5f, 5);
                        float cover = evening ? 0.56f : 0.58f;
                        float dens = Mathf.Clamp01((n - cover) * 4.5f) * Mathf.Clamp01(d.y * 6f);
                        if (dens > 0f)
                        {
                            float shade = Fbm(cx + 11.3f, cz + 5.2f, 3);   // lit tops vs darker bases
                            Color cloud = evening
                                ? Color.Lerp(new Color(0.42f, 0.30f, 0.36f), new Color(1f, 0.66f, 0.50f), Mathf.Clamp01(shade * 1.3f - 0.1f + Mathf.Pow(toSun, 3f) * 0.5f))
                                : Color.Lerp(new Color(0.70f, 0.73f, 0.78f), new Color(0.98f, 0.98f, 0.97f), Mathf.Clamp01(shade * 1.4f - 0.15f));
                            c = Color.Lerp(c, cloud, dens * 0.9f);
                        }
                    }
                    if (night)
                    {
                        c += new Color(0.10f, 0.09f, 0.08f) * Mathf.Pow(1f - h, 10f);          // stadium light haze
                        if (d.y > 0.12f && rnd.NextDouble() < 0.0016) c += Color.white * (0.4f + 0.6f * (float)rnd.NextDouble());
                    }
                    if (d.y < 0f && air == null) c *= 0.85f;
                    px[y * TexW + x] = c;
                }
            }
            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true) { name = "Sky_" + preset, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, anisoLevel = 2 };
            tex.SetPixels(px); tex.Apply(true, true);
            return tex;
        }
    }
}
