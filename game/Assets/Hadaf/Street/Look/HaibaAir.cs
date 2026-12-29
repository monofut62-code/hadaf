using UnityEngine;

namespace Hadaf.Street
{
    /// The colour of the sky, worked out from what air does with sunlight (Rayleigh scattering on its molecules, Mie scattering on dust and damp, ozone): blue scatters most, so the
    /// sky is blue where light comes through little air and the sun is red where it comes through much. A small table for the hour, read by Sky.Build for every point of the dome.
    public sealed class HaibaAir
    {
        const float Ground = 6360f, Top = 6420f; const int Up = 40, Round = 48, Steps = 14, ToSun = 6;
        static readonly Vector3 Molecules = new Vector3(5.8e-3f, 13.5e-3f, 33.1e-3f), Ozone = new Vector3(0.65e-3f, 1.88e-3f, 0.085e-3f); readonly float _violet;
        readonly Vector3 _sun; readonly float _bright, _haze; readonly Vector3 _dust; readonly Color[] _table = new Color[Up * Round];
        /// The mean colour a little above the horizon: what far houses fade into.
        public Color Horizon { get; private set; }
        /// The colour of the sun's own light after all that air, 1 at most.
        public Color Sun { get; private set; }

        /// sun: towards it (or the moon). haze: 1 clear, 4 a dusty evening. bright: how long the picture is exposed. dusk: dust that holds back more blue, and more ozone, for the violet of a low sun.
        public HaibaAir(Vector3 sun, float haze, float bright, bool dusk = false)
        {
            _sun = sun.normalized; _haze = haze; _bright = bright; _violet = dusk ? 3f : 1f; _dust = (dusk ? new Vector3(0.5f, 1.6f, 2.4f) : new Vector3(0.75f, 1.1f, 1.6f)) * (4.4e-3f * haze); var flat = new Vector3(_sun.x, 0f, _sun.z).normalized; var side = Vector3.Cross(Vector3.up, flat); var mean = Color.black;
            for (int y = 0; y < Up; y++) for (int x = 0; x < Round; x++)
                {
                    float v = y / (Up - 1f), e = Mathf.Max(0.004f, v * v * Mathf.PI * 0.5f), a = x / (Round - 1f) * Mathf.PI; var c = Walk(Mathf.Cos(e) * (Mathf.Cos(a) * flat + Mathf.Sin(a) * side) + Mathf.Sin(e) * Vector3.up); _table[y * Round + x] = c; if (y == 9) mean += c / Round;
                }
            mean.a = 1f; Horizon = mean; var t = Exp(-Thick(0f, Mathf.Max(0.01f, _sun.y))); float most = Mathf.Max(t.x, t.y, t.z); Sun = new Color(t.x / most, t.y / most, t.z / most);
        }

        /// In the colours of the picture. The table is finer near the horizon, where they change fast; both halves of the sky, left and right of the sun, are alike.
        public Color At(Vector3 d)
        {
            float v = Mathf.Sqrt(Mathf.Asin(Mathf.Clamp01(d.y)) / (Mathf.PI * 0.5f)) * (Up - 1), a = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Atan2(_sun.x, _sun.z) * Mathf.Rad2Deg)) / 180f * (Round - 1);
            int y = Mathf.Min(Up - 2, (int)v), x = Mathf.Min(Round - 2, (int)a), i = y * Round + x; var c = Color.Lerp(Color.Lerp(_table[i], _table[i + 1], a - x), Color.Lerp(_table[i + Round], _table[i + Round + 1], a - x), v - y);
            // At the horizon and below it is the sea in its haze: one even colour, not the thin dark line of the longest way through the air.
            return Color.Lerp(c, Horizon, 0.85f * Mathf.SmoothStep(1f, 0f, d.y / 0.05f));
        }

        static Vector3 Exp(Vector3 v) => new Vector3(Mathf.Exp(v.x), Mathf.Exp(v.y), Mathf.Exp(v.z));
        static Vector3 Mul(Vector3 a, Vector3 b) => Vector3.Scale(a, b);
        static float Out(float r, float mu) => -r * mu + Mathf.Sqrt(Mathf.Max(0f, r * r * (mu * mu - 1f) + Top * Top));
        /// How much is taken away over one kilometre at this height.
        Vector3 Taken(float h, out float air, out float dust) { air = Mathf.Exp(-h / 8f); dust = Mathf.Exp(-h / 1.2f); return Molecules * air + _dust * dust + Ozone * (_violet * Mathf.Max(0f, 1f - Mathf.Abs(h - 25f) / 15f)); }

        /// What stands between a point at height h and the sun, whose height there has the sine mu.
        Vector3 Thick(float h, float mu)
        {
            float r = Ground + h, far = Out(r, mu), last = 0f; var sum = Vector3.zero;
            for (int j = 1; j <= ToSun; j++) { float q = j / (float)ToSun; q *= q; float u = far * (last + q) * 0.5f, du = far * (q - last); last = q; sum += Taken(Mathf.Max(0f, Mathf.Sqrt(r * r + u * u + 2f * r * u * mu) - Ground), out _, out _) * du; }
            return sum;
        }

        Color Walk(Vector3 way)
        {
            const float G = 0.76f; float mu = way.y, c = Vector3.Dot(way, _sun), rayleigh = 3f / (16f * Mathf.PI) * (1f + c * c), mie = (1f - G * G) / (4f * Mathf.PI * Mathf.Pow(1f + G * G - 2f * G * c, 1.5f)), far = Out(Ground, mu), last = 0f; Vector3 before = Vector3.zero, light = Vector3.zero;
            for (int k = 1; k <= Steps; k++)
            {
                float f = k / (float)Steps; f *= f; float t = far * (last + f) * 0.5f, ds = far * (f - last); last = f; float r = Mathf.Sqrt(Ground * Ground + t * t + 2f * Ground * t * mu), h = r - Ground; var gone = Taken(h, out float air, out float dust) * ds; var here = before + gone * 0.5f; before += gone;
                var toSun = Thick(h, (Ground * _sun.y + t * c) / r); Vector3 molecules = Molecules * air; var specks = Vector3.one * (4e-3f * _haze * dust);
                // Once scattered; and a share for light that has been scattered more than once, which comes from everywhere.
                light += (Mul(Exp(-(here + toSun)), molecules * rayleigh + specks * mie) + Mul(Exp(-(here + toSun * 0.35f)), molecules + specks) * (0.35f / (4f * Mathf.PI))) * ds;
            }
            light *= 20f * _bright; var p = new Vector3(Mathf.Sqrt(1f - Mathf.Exp(-light.x)), Mathf.Sqrt(1f - Mathf.Exp(-light.y)), Mathf.Sqrt(1f - Mathf.Exp(-light.z))); float grey = p.x * 0.3f + p.y * 0.59f + p.z * 0.11f; p = Vector3.one * grey + (p - Vector3.one * grey) * 1.45f;
            return new Color(Mathf.Clamp01(p.x), Mathf.Clamp01(p.y), Mathf.Clamp01(p.z));
        }
    }
}
