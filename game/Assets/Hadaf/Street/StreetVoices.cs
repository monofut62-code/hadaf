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
                        float s = i / (float)Rate; f += (goal - f) * (1f / (0.035f * Rate)); turn += f * (1f + 0.007f * (float)Math.Sin(6.283f * shake * s)) / Rate; turn -= (int)turn; float x = (float)turn * Table; int k = (int)x; float v = t[k] + (t[k + 1] - t[k]) * (x - k);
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
                for (int i = 0; i < n && from + i < len; i++) { float u = i / (float)n; turn += f0 * (1.06f - 0.36f * u * u) / Rate; turn -= (int)turn; float x = (float)turn * Table; int k = (int)x; float m = x - k, v = (a[k] + (a[k + 1] - a[k]) * m) * (1f - u) + (b[k] + (b[k + 1] - b[k]) * m) * u; breath += 0.25f * ((float)r.NextDouble() * 2f - 1f - breath); d[from + i] += loud * Math.Min(1f, u * 9f) * (1f - u) * (v + 0.35f * breath); }
            }
            return Peak(Yard(d, false), 0.8f);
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

        public sealed class Set { public float[] Ours, Theirs, Clap, Whistles, Groan, Wall, Body; }
        public static Set Make() => new Set
        {
            Ours = Sing(new[] { (0f, 1.5f), (0f, 0.5f), (3f, 1f), (5f, 1f), (3f, 1.5f), (0f, 0.5f), (-2f, 2f), (0f, 1.5f), (0f, 0.5f), (3f, 1f), (7f, 1f), (5f, 1f), (3f, 1f), (0f, 2f) }, 112f, 26, 131f, 5),
            Theirs = Sing(new[] { (7f, 1f), (7f, 1f), (5f, 1f), (3f, 1f), (5f, 2f), (0f, 2f), (7f, 1f), (7f, 1f), (5f, 1f), (3f, 1f), (2f, 2f), (0f, 2f) }, 120f, 24, 117f, 9),
            Clap = Clap(new[] { 0f, 1f, 2f, 2.5f, 3f, 4f, 4.5f, 5f, 5.5f, 6f, 7f }, 8f, 124f, 34, 3), Whistles = Whistles(3.2f, 13, 21), Groan = Groan(30, 13), Wall = Wall(2), Body = Body(4),
        };

        /// -sounds DIR: the sounds as files, to be heard and looked at.
        public static void Save(string dir)
        {
            Directory.CreateDirectory(dir); var s = Make(); foreach (var f in typeof(Set).GetFields()) { var d = (float[])f.GetValue(s); using var w = new BinaryWriter(File.Create(Path.Combine(dir, f.Name + ".wav"))); w.Write(0x46464952); w.Write(36 + d.Length * 2); w.Write(0x45564157); w.Write(0x20746d66); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); w.Write(0x61746164); w.Write(d.Length * 2); foreach (float x in d) w.Write((short)(Math.Max(-1f, Math.Min(1f, x)) * 32000f)); }
        }
    }
}
