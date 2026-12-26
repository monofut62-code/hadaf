using System;
using System.IO;

namespace Hadaf.Street
{
    /// The neighbours' throats and hands, made in code (original work, no samples): singing, rhythmic clapping, whistling, a groan; and the ball on plaster, a shoulder on a shoulder.
    /// Plain arrays, mono, so that they can be made off the main thread. Fixed seeds: always the same.
    public static class StreetVoices
    {
        public const int Rate = 24000; const int Table = 512;

        /// One turn of a voice on "o": harmonics of f0 under the mouth's three resonances.
        static float[] Vowel(float f0, float mouth, float open)
        {
            var t = new float[Table + 1]; float[] at = { (400f + 160f * open) * mouth, (780f + 260f * open) * mouth, 2550f * mouth }, wide = { 90f, 120f, 220f }, loud = { 1f, 0.55f, 0.10f };
            for (int h = 1; h <= 40 && h * f0 < 5200f; h++)
            {
                float f = h * f0, a = 0f; for (int k = 0; k < 3; k++) { float d = (f - at[k]) / wide[k]; a += loud[k] / (1f + d * d); } a = (a + 0.02f) / (float)Math.Pow(h, 0.55); float turn = h * h * 0.37f;
                for (int i = 0; i <= Table; i++) t[i] += a * (float)Math.Sin(2 * Math.PI * h * i / Table + turn);
            }
            return t;
        }

        /// Many voices on one tune: (semitones over the bottom note, beats). Loops: what rings past the end is laid over the beginning.
        public static float[] Sing((float note, float beats)[] tune, float perMinute, int people, float bottom, int seed)
        {
            float beat = 60f / perMinute, all = 0f; foreach (var n in tune) all += n.beats * beat; int len = (int)(all * Rate); var d = new float[len]; var r = new Random(seed); float R() => (float)r.NextDouble();
            for (int p = 0; p < people; p++)
            {
                bool child = R() < 0.18f; float up = child ? 2f : 1f, off = (float)Math.Pow(2, (R() + R() - 1f) * 0.42f / 12f), late = 0.015f + 0.075f * R(), loud = 0.5f + 0.5f * R(), shake = 4.6f + 1.4f * R(), mouth = child ? 1.22f : 0.92f + 0.16f * R(), breath = 0f, start = 0f, f = 0f; double turn = R();
                foreach (var (note, beats) in tune)
                {
                    float goal = bottom * up * off * (float)Math.Pow(2, note / 12f), hold = beats * beat * (0.86f + 0.10f * R()); var t = Vowel(goal, mouth, 0.3f + 0.5f * R()); if (f <= 0f) f = goal * 0.94f; int from = (int)((start + late + 0.02f * (R() - 0.5f)) * Rate), n = (int)((hold + 0.10f) * Rate);
                    for (int i = 0; i < n; i++)
                    {
                        float s = i / (float)Rate; f += (goal - f) * (1f / (0.035f * Rate)); turn += f * (1f + 0.007f * (float)Math.Sin(6.283f * shake * s)) / Rate; turn -= (int)turn; float x = (float)turn * Table; int k = Math.Min((int)x, Table - 1); float v = t[k] + (t[k + 1] - t[k]) * (x - k);
                        breath += 0.30f * ((float)r.NextDouble() * 2f - 1f - breath); float env = Math.Min(1f, s / 0.05f) * Math.Min(1f, (n - i) / (0.10f * Rate)) * (0.8f + 0.2f * (float)Math.Exp(-s * 3f)); d[(from + i + len) % len] += loud * env * (v + 0.25f * breath);
                    }
                    start += beats * beat;
                }
            }
            return Peak(Yard(d, true), 0.8f);
        }

        /// Hands together on the given beats, never quite together.
        public static float[] Clap(float[] on, float beats, float perMinute, int people, int seed)
        {
            float beat = 60f / perMinute; int len = (int)(beats * beat * Rate); var d = new float[len]; var r = new Random(seed); float R() => (float)r.NextDouble();
            for (int p = 0; p < people; p++)
            {
                float early = (R() + R() - 1f) * 0.030f, tone = 750f + 1500f * R(), loud = 0.4f + 0.6f * R(), q = 0.86f + 0.07f * R(); float c = 2f * q * (float)Math.Cos(6.283f * tone / Rate);
                foreach (float b in on)
                {
                    int at = (int)((b * beat + early + (R() - 0.5f) * 0.016f) * Rate); float y1 = 0f, y2 = 0f;
                    for (int i = 0; i < 1100; i++) { float x = i < 190 ? ((float)r.NextDouble() * 2f - 1f) * (float)Math.Exp(-i / 60f) : 0f, y = x + c * y1 - q * q * y2; y2 = y1; y1 = y; d[((at + i) % len + len) % len] += y * loud; }
                }
            }
            return Peak(Yard(d, true), 0.8f);
        }

        /// Fingers in the mouth: displeasure.
        public static float[] Whistles(float seconds, int people, int seed)
        {
            int len = (int)(seconds * Rate); var d = new float[len]; var r = new Random(seed); float R() => (float)r.NextDouble();
            for (int p = 0; p < people; p++)
            {
                float t0 = R() * (seconds - 1.3f), hold = 0.5f + 0.7f * R(), low = 1700f + 900f * R(), rise = 500f + 900f * R(), loud = 0.25f + 0.75f * R() * R(), bend = R(); double turn = 0; int from = (int)(t0 * Rate), n = (int)(hold * Rate);
                for (int i = 0; i < n && from + i < len; i++) { float u = i / (float)n, f = low + rise * (float)Math.Sin(Math.PI * Math.Min(1f, u * (0.7f + bend))) + 25f * (float)Math.Sin(i * 0.0021f); turn += 6.2831853 * f / Rate; float env = Math.Min(1f, u * 14f) * Math.Min(1f, (1f - u) * 8f); d[from + i] += loud * env * ((float)Math.Sin(turn) + 0.10f * ((float)r.NextDouble() * 2f - 1f)); }
            }
            return Peak(Yard(d, false), 0.6f);
        }

        /// "Ohhh": it swells, sinks and dies away.
        public static float[] Groan(int people, int seed)
        {
            int len = (int)(2.4f * Rate); var d = new float[len]; var r = new Random(seed); float R() => (float)r.NextDouble();
            for (int p = 0; p < people; p++)
            {
                float f0 = (R() < 0.2f ? 260f : 135f) * (0.85f + 0.35f * R()), late = 0.22f * R() * R(), hold = 1.1f + 0.8f * R(), loud = 0.4f + 0.6f * R(), breath = 0f; var a = Vowel(f0, 0.95f + 0.1f * R(), 1f); var b = Vowel(f0 * 0.75f, 0.95f, 0f); double turn = R(); int from = (int)(late * Rate), n = (int)(hold * Rate);
                for (int i = 0; i < n && from + i < len; i++) { float u = i / (float)n; turn += f0 * (1.06f - 0.36f * u * u) / Rate; turn -= (int)turn; float x = (float)turn * Table; int k = Math.Min((int)x, Table - 1); float m = x - k, v = (a[k] + (a[k + 1] - a[k]) * m) * (1f - u) + (b[k] + (b[k + 1] - b[k]) * m) * u; breath += 0.25f * ((float)r.NextDouble() * 2f - 1f - breath); d[from + i] += loud * Math.Min(1f, u * 9f) * (1f - u) * (v + 0.35f * breath); }
            }
            return Peak(Yard(d, false), 0.8f);
        }

        /// A yard full of people talking: scraps of vowels, each at its own height and place in the loop, over a soft bed of breath. `heat` 0 a quiet talk, 1 shouting across each other.
        public static float[] Murmur(float seconds, int people, float heat, int seed)
        {
            int len = (int)(seconds * Rate); var d = new float[len]; var r = new Random(seed); float R() => (float)r.NextDouble();
            for (int p = 0; p < people; p++)
            {
                float own = (R() < 0.22f ? 235f : 118f) * (0.85f + 0.4f * R()) * (1f + 0.35f * heat), mouth = 0.9f + 0.3f * R(), loud = 0.25f + 0.75f * R() * R(); var a = Vowel(own, mouth, R()); var b = Vowel(own, mouth * (0.8f + 0.5f * R()), R()); int at = (int)(R() * len), end = at + len; double turn = R(); float breath = 0f;
                while (at < end)
                {   // a phrase of a few syllables, then he listens
                    int words = 2 + r.Next(7); float tune = 0.9f + 0.25f * R();
                    for (int w = 0; w < words && at < end; w++) { int n = (int)((0.09f + 0.14f * R() + 0.10f * heat * R()) * Rate); float f = own * tune * (0.92f + 0.2f * R()), mix = R(); tune *= 0.985f; for (int i = 0; i < n; i++) { float u = i / (float)n; turn += f / Rate; turn -= (int)turn; float x = (float)turn * Table; int k = Math.Min((int)x, Table - 1); float m = x - k, v = (a[k] + (a[k + 1] - a[k]) * m) * (1f - mix) + (b[k] + (b[k + 1] - b[k]) * m) * mix; breath += 0.35f * ((float)r.NextDouble() * 2f - 1f - breath); d[(at + i) % len] += loud * (float)Math.Sin(Math.PI * u) * (v + (0.35f + 0.3f * heat) * breath); } at += (int)(n * (0.95f + 0.15f * R())); }
                    at += (int)((0.25f + 1.5f * R() * (1.2f - heat)) * Rate);
                }
            }
            return Peak(Yard(d, true), 0.56f - 0.16f * heat);
        }

        /// A goal: everyone at once, "eeeh" that opens to "aaah" and thins out, with whistles and hands in it. `ours`: longer and fuller.
        public static float[] Roar(float seconds, int people, float up, int seed)
        {
            int len = (int)(seconds * Rate); var d = new float[len]; var r = new Random(seed); float R() => (float)r.NextDouble();
            for (int p = 0; p < people; p++)
            {
                float f0 = (R() < 0.25f ? 330f : 190f) * up * (0.82f + 0.42f * R()), loud = 0.35f + 0.65f * R(), breath = 0f, at0 = 0.30f * R() * R(); var a = Vowel(f0, 1.05f + 0.25f * R(), 1f); double turn = R();
                while (at0 < seconds - 0.5f)
                {
                    float hold = (0.7f + 1.5f * R()) * (1f - 0.4f * at0 / seconds); int from = (int)(at0 * Rate), n = (int)(hold * Rate); float shake = 5f + 3f * R(), fall = (float)Math.Pow(1f - at0 / seconds, 1.3);
                    for (int i = 0; i < n && from + i < len; i++) { float u = i / (float)n; turn += f0 * (1f + 0.10f * (float)Math.Sin(Math.PI * Math.Min(1f, u * 1.6f)) + 0.012f * (float)Math.Sin(6.283f * shake * i / Rate)) / Rate; turn -= (int)turn; float x = (float)turn * Table; int k = Math.Min((int)x, Table - 1); float v = a[k] + (a[k + 1] - a[k]) * (x - k); breath += 0.5f * ((float)r.NextDouble() * 2f - 1f - breath); d[from + i] += fall * loud * Math.Min(1f, u * 12f) * Math.Min(1f, (1f - u) * 5f) * (v + 0.55f * breath); }
                    at0 += hold * (0.8f + 0.6f * R()) + 0.1f;
                }
            }
            var w = Whistles(seconds, people / 4, seed + 1); var c = Clap(new[] { 0f, 0.31f, 0.57f, 0.9f, 1.18f, 1.52f, 1.79f, 2.1f, 2.43f, 2.7f, 3.02f, 3.4f }, seconds, 60f, people / 2, seed + 2); Peak(d, 0.75f); for (int i = 0; i < len; i++) { float t = i / (float)len; d[i] += (0.20f * w[i] + 0.16f * c[i % c.Length] * Math.Min(1f, t * 6f)) * (1f - t); }
            d = Peak(Yard(d, false), 1.7f); for (int i = 0; i < len; i++) d[i] = (float)Math.Tanh(d[i]); return Peak(d, 0.9f);
        }

        /// "Ooh!": short, caught in the throat.
        public static float[] Ooh(int people, int seed)
        {
            int len = (int)(1.5f * Rate); var d = new float[len]; var r = new Random(seed); float R() => (float)r.NextDouble();
            for (int p = 0; p < people; p++)
            {
                float f0 = (R() < 0.25f ? 300f : 165f) * (0.85f + 0.35f * R()), late = 0.10f * R(), hold = 0.55f + 0.65f * R(), loud = 0.4f + 0.6f * R(), breath = 0f; var a = Vowel(f0, 0.88f, 0.1f); double turn = R(); int from = (int)(late * Rate), n = (int)(hold * Rate);
                for (int i = 0; i < n && from + i < len; i++) { float u = i / (float)n; turn += f0 * (0.92f + 0.22f * (float)Math.Exp(-Math.Pow((u - 0.18f) / 0.16f, 2)) - 0.12f * u) / Rate; turn -= (int)turn; float x = (float)turn * Table; int k = Math.Min((int)x, Table - 1); breath += 0.3f * ((float)r.NextDouble() * 2f - 1f - breath); d[from + i] += loud * Math.Min(1f, u * 16f) * (1f - u) * (a[k] + (a[k + 1] - a[k]) * (x - k) + 0.3f * breath); }
            }
            return Peak(Yard(d, false), 0.85f);
        }

        /// Two darboukas, a bendir and iron castanets, by hand and never quite together: a maqsum that turns round itself, four bars of it.
        public static float[] Drums(float perMinute, int seed)
        {
            const int Bars = 4; float beat = 60f / perMinute; int len = (int)(Bars * 4 * beat * Rate); var d = new float[len]; var r = new Random(seed); float R() => (float)r.NextDouble();
            void Hit(float at, float f, float drop, float ring, float noise, float bright, float loud)
            {
                int from = (int)((at * beat + 0.006f * (R() - 0.5f)) * Rate), n = (int)(ring * 6f * Rate); float turn = 0f, turn2 = 0f, lp = 0f, hp = 0f; f *= 0.98f + 0.04f * R(); loud *= 0.85f + 0.3f * R();
                for (int i = 0; i < n; i++) { float t = i / (float)Rate; turn += 6.2831853f * f * (1f + drop * (float)Math.Exp(-t / 0.012f)) / Rate; turn2 += 6.2831853f * f * 1.59f / Rate; float x = (float)r.NextDouble() * 2f - 1f; lp += bright * (x - lp); hp += 0.08f * (lp - hp); d[((from + i) % len + len) % len] += loud * (float)((Math.Sin(turn) + 0.35 * Math.Sin(turn2) * Math.Exp(-t / (ring * 0.5))) * Math.Exp(-t / ring) + noise * (lp - hp) * Math.Exp(-t / (ring * 0.35))) * Math.Min(1f, t / 0.0008f); }
            }
            void Dum(float at, float v) => Hit(at, 92f, 0.7f, 0.11f, 0.25f, 0.25f, v); void Tak(float at, float v) => Hit(at, 410f, 0.25f, 0.030f, 1.5f, 0.8f, 0.55f * v); void Ka(float at, float v) => Hit(at, 360f, 0.2f, 0.018f, 1.1f, 0.6f, 0.35f * v); void Skin(float at, float v) => Hit(at, 64f, 0.4f, 0.20f, 0.5f, 0.12f, 0.8f * v); void Iron(float at, float v) => Hit(at, 2350f, 0f, 0.016f, 1.2f, 0.95f, 0.16f * v);
            for (int b = 0; b < Bars; b++)
            {
                float o = b * 4f; Dum(o, 1f); Tak(o + 0.5f, 1f); Tak(o + 1.5f, 1f); Dum(o + 2f, 0.95f); Tak(o + 3f, 1f); Ka(o + 1f, 0.8f); Ka(o + 2.5f, 0.8f); Ka(o + 3.5f, 0.8f); Skin(o, 1f); Skin(o + 2f, 0.8f); for (int k = 0; k < 16; k++) if (k % 4 != 1) Iron(o + k * 0.25f, k % 4 == 0 ? 1f : 0.6f);
                if (b == Bars - 1) for (int k = 0; k < 6; k++) Tak(o + 2.5f + k * 0.25f, 0.55f + 0.09f * k); else if (b == 1) { Ka(o + 3.25f, 0.7f); Ka(o + 3.75f, 0.9f); }
            }
            return Peak(Yard(d, true), 0.85f);
        }

        /// A ball against plaster over brick: a knock, the wall's short answer, and the yard's.
        public static float[] Wall(int seed)
        {
            int len = (int)(0.55f * Rate); var d = new float[len]; var r = new Random(seed); float lp = 0f, turn = 0f;
            for (int i = 0; i < len; i++) { float t = i / (float)Rate; turn += 6.2831853f * (70f + 95f * (float)Math.Exp(-t / 0.018f)) / Rate; lp += 0.42f * ((float)r.NextDouble() * 2f - 1f - lp); d[i] = (float)(Math.Sin(turn) * Math.Exp(-t / 0.055) + 0.5 * Math.Sin(t * 6.283 * 415) * Math.Exp(-t / 0.018) + 0.9 * lp * Math.Exp(-t / 0.012)); }
            return Peak(Yard(d, false), 0.9f);
        }

        /// Two bodies: no more than a dull thump and the rub of shirts.
        public static float[] Body(int seed)
        {
            int len = (int)(0.22f * Rate); var d = new float[len]; var r = new Random(seed); float a = 0f, b = 0f, turn = 0f;
            for (int i = 0; i < len; i++) { float t = i / (float)Rate; turn += 6.2831853f * (62f + 50f * (float)Math.Exp(-t / 0.02f)) / Rate; a += 0.16f * ((float)r.NextDouble() * 2f - 1f - a); b += 0.02f * (a - b); d[i] = (float)(Math.Sin(turn) * Math.Exp(-t / 0.035) + 1.3 * (a - b) * Math.Exp(-t / 0.045) * Math.Min(1, t / 0.004)); }
            return Peak(d, 0.8f);
        }

        /// Between the walls of the roofs: a few answers, each duller than the last.
        static float[] Yard(float[] d, bool loop)
        {
            int n = d.Length; var o = (float[])d.Clone(); int[] at = { 743, 1327, 1951, 2903, 4211 }; float[] by = { 0.34f, 0.27f, 0.21f, 0.15f, 0.10f };
            for (int k = 0; k < at.Length; k++) { float lp = 0f, dull = 0.55f - 0.08f * k; for (int i = 0; i < n; i++) { int j = i - at[k]; if (j < 0) { if (!loop) continue; j += n; } lp += dull * (d[j] - lp); o[i] += by[k] * lp; } }
            return o;
        }

        static float[] Peak(float[] d, float to) { float m = 1e-6f; foreach (float x in d) m = Math.Max(m, Math.Abs(x)); for (int i = 0; i < d.Length; i++) d[i] *= to / m; return d; }

        public sealed class Set { public float[] Ours, Theirs, Clap, Whistles, Groan, Wall, Body, Bed, Dense, Drums, CheerUs, CheerThem, Ooh; }
        public static Set Make()
        {
            var s = new Set(); System.Threading.Tasks.Parallel.Invoke(new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 3 },
                () => s.Ours = Sing(new[] { (0f, 1.5f), (0f, 0.5f), (3f, 1f), (5f, 1f), (3f, 1.5f), (0f, 0.5f), (-2f, 2f), (0f, 1.5f), (0f, 0.5f), (3f, 1f), (7f, 1f), (5f, 1f), (3f, 1f), (0f, 2f) }, 112f, 26, 131f, 5),
                () => s.Theirs = Sing(new[] { (7f, 1f), (7f, 1f), (5f, 1f), (3f, 1f), (5f, 2f), (0f, 2f), (7f, 1f), (7f, 1f), (5f, 1f), (3f, 1f), (2f, 2f), (0f, 2f) }, 120f, 24, 117f, 9),
                () => { s.Clap = Clap(new[] { 0f, 1f, 2f, 2.5f, 3f, 4f, 4.5f, 5f, 5.5f, 6f, 7f }, 8f, 124f, 34, 3); s.Whistles = Whistles(3.2f, 13, 21); s.Groan = Groan(30, 13); s.Wall = Wall(2); s.Body = Body(4); s.Drums = Drums(124f, 6); s.Ooh = Ooh(34, 17); },
                () => s.Bed = Murmur(11f, 34, 0.15f, 31), () => s.Dense = Murmur(9f, 60, 0.9f, 33), () => s.CheerUs = Roar(5.5f, 58, 1f, 41), () => s.CheerThem = Roar(4.2f, 40, 0.93f, 43)); return s;
        }

        /// -sounds DIR: the sounds as files, to be heard and looked at.
        public static void Save(string dir)
        {
            Directory.CreateDirectory(dir); var clock = System.Diagnostics.Stopwatch.StartNew(); var s = Make(); File.WriteAllText(Path.Combine(dir, "made.txt"), $"{clock.ElapsedMilliseconds} ms"); foreach (var f in typeof(Set).GetFields()) { var d = (float[])f.GetValue(s); using var w = new BinaryWriter(File.Create(Path.Combine(dir, f.Name + ".wav"))); w.Write(0x46464952); w.Write(36 + d.Length * 2); w.Write(0x45564157); w.Write(0x20746d66); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); w.Write(0x61746164); w.Write(d.Length * 2); foreach (float x in d) w.Write((short)(Math.Max(-1f, Math.Min(1f, x)) * 32000f)); }
        }
    }
}
