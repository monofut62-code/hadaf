using System;
using UnityEngine;

namespace Hadaf.Audio
{
    /// The match's short sounds, synthesised in code (original work, no samples): the referee's pea whistle,
    /// ball strikes, the ball on the woodwork, the net and the ball bouncing. Built once at load, deterministic (fixed seeds).
    public static class SfxSynth
    {
        const int Rate = 48000;

        /// A pea whistle: a ~3 kHz tone warbled by the pea (fast frequency and amplitude flutter) with breath noise.
        /// `seconds` is the blow; `blasts` short blows in a row (full time is three).
        public static AudioClip Whistle(string name, float seconds, int blasts = 1, float gap = 0.18f, int seed = 1)
        {
            var rnd = new System.Random(seed);
            int blow = (int)(seconds * Rate), step = blow + (int)(gap * Rate);
            var d = new float[step * (blasts - 1) + blow + Rate / 10];
            for (int k = 0; k < blasts; k++)
            {
                float f0 = 2950f + 60f * k, pea = 34f + 5f * (float)rnd.NextDouble(), phase = 0f;
                // A real blast swells for a moment, then the last blast of a series is held longest.
                int n = k == blasts - 1 && blasts > 1 ? (int)(blow * 1.6f) : blow;
                if (step * k + n >= d.Length) n = d.Length - step * k - 1;
                float noiseLp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate, u = i / (float)n;
                    float flutter = Mathf.Sin(2f * Mathf.PI * pea * t);
                    float f = f0 * (1f + 0.035f * flutter) + 40f * Mathf.Sin(2f * Mathf.PI * 5f * t);
                    phase += 2f * Mathf.PI * f / Rate;
                    float tone = Mathf.Sin(phase) + 0.28f * Mathf.Sin(2f * phase) + 0.08f * Mathf.Sin(3f * phase);
                    float am = 0.72f + 0.28f * (0.5f + 0.5f * flutter);
                    noiseLp += 0.35f * ((float)rnd.NextDouble() * 2f - 1f - noiseLp);
                    float env = Mathf.Clamp01(t / 0.018f) * Mathf.Clamp01((1f - u) / 0.08f);
                    d[step * k + i] += env * (0.55f * tone * am + 0.12f * noiseLp);
                }
            }
            return Make(name, Normalise(d, 0.7f));
        }

        /// A ball strike: a low thump (pitch falling fast) and the leather's slap. `hard` 0..1 from soft pass to full shot;
        /// a header is softer and higher.
        public static AudioClip Kick(string name, float hard, bool head, int seed)
        {
            var rnd = new System.Random(seed);
            int n = (int)(0.22f * Rate);
            var d = new float[n];
            float f0 = head ? 170f : 120f + 40f * hard, f1 = head ? 110f : 55f, phase = 0f, lp = 0f, hp = 0f, prev = 0f;
            float slapDecay = head ? 0.010f : 0.006f, bodyDecay = head ? 0.045f : 0.06f + 0.03f * hard;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float f = f1 + (f0 - f1) * Mathf.Exp(-t / 0.025f);
                phase += 2f * Mathf.PI * f / Rate;
                float body = Mathf.Sin(phase) * Mathf.Exp(-t / bodyDecay);
                float w = (float)rnd.NextDouble() * 2f - 1f;
                lp += (head ? 0.25f : 0.45f) * (w - lp);              // slap: band-limited noise burst
                hp = lp - prev; prev = lp;
                float slap = (0.6f * lp + 0.8f * hp) * Mathf.Exp(-t / slapDecay);
                d[i] = (head ? 0.55f : 0.9f) * body + (0.35f + 0.5f * hard) * slap;
            }
            return Make(name, Normalise(d, 0.35f + 0.6f * hard));
        }

        /// The ball on the woodwork: an impact and the metal frame ringing (inharmonic partials of a tube).
        public static AudioClip Post(string name)
        {
            var rnd = new System.Random(7);
            int n = (int)(1.6f * Rate);
            var d = new float[n];
            float[] fr = { 412f, 1063f, 1987f, 3175f, 4590f }, amp = { 1f, 0.7f, 0.45f, 0.3f, 0.18f }, dec = { 0.9f, 0.6f, 0.4f, 0.25f, 0.15f };
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, s = 0f;
                for (int p = 0; p < fr.Length; p++) s += amp[p] * Mathf.Sin(2f * Mathf.PI * fr[p] * t * (1f + 0.002f * p)) * Mathf.Exp(-t / dec[p]);
                lp += 0.5f * ((float)rnd.NextDouble() * 2f - 1f - lp);
                d[i] = 0.5f * s * Mathf.Clamp01(t / 0.002f) + 1.2f * lp * Mathf.Exp(-t / 0.008f);
            }
            return Make(name, Normalise(d, 0.8f));
        }

        /// The ball into the net: a soft thud and the mesh rustling (filtered noise in quick ripples).
        public static AudioClip Net(string name)
        {
            var rnd = new System.Random(11);
            int n = (int)(0.9f * Rate);
            var d = new float[n];
            float lp = 0f, lp2 = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp += 0.30f * ((float)rnd.NextDouble() * 2f - 1f - lp);
                lp2 += 0.5f * (lp - lp2);
                float ripple = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * (18f - 8f * t) * t);
                float rustle = (lp - lp2) * 2.2f * ripple * Mathf.Exp(-t / 0.22f) * Mathf.Clamp01(t / 0.01f);
                phase += 2f * Mathf.PI * (90f - 30f * t) / Rate;
                d[i] = rustle + 0.5f * Mathf.Sin(phase) * Mathf.Exp(-t / 0.05f);
            }
            return Make(name, Normalise(d, 0.75f));
        }

        /// The ball landing on the grass: a dull low bump.
        public static AudioClip Bounce(string name)
        {
            var rnd = new System.Random(5);
            int n = (int)(0.12f * Rate);
            var d = new float[n];
            float phase = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                phase += 2f * Mathf.PI * (95f - 40f * t / 0.12f) / Rate;
                lp += 0.12f * ((float)rnd.NextDouble() * 2f - 1f - lp);
                d[i] = (Mathf.Sin(phase) + 0.8f * lp) * Mathf.Exp(-t / 0.03f);
            }
            return Make(name, Normalise(d, 0.4f));
        }

        static float[] Normalise(float[] d, float peak)
        {
            float m = 1e-6f;
            for (int i = 0; i < d.Length; i++) m = Math.Max(m, Math.Abs(d[i]));
            for (int i = 0; i < d.Length; i++) d[i] *= peak / m;
            return d;
        }

        static AudioClip Make(string name, float[] d)
        {
            var c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        /// The raw samples (for the offline level check): mono, 48 kHz.
        public static float[] Samples(AudioClip c) { var d = new float[c.samples * c.channels]; c.GetData(d, 0); return d; }
    }
}
