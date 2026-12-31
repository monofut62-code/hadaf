using Hadaf.Animation;
using Hadaf.Sim.Street;
using UnityEngine;

namespace Hadaf.Street
{
    /// What a goal does to people: the scorer's six pieces, his side's joy, the others' gloom. Poses by angle (BodyPose), made for this game.
    public static class StreetParty
    {
        public const int Mates = StreetMatch.Parties, Sad = 20;

        static float Ease(float t, float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));
        static float Wave(float t, float hz, float at = 0f) => Mathf.Sin((t * hz + at) * 2f * Mathf.PI);

        /// The pose `kind` at `t` seconds. True when the legs belong to it too, false when he may go on walking under it.
        public static bool Show(BodyPose p, int kind, float t, int who)
        {
            p.Clear();
            switch (kind)
            {
                case 0:     // down on his knees, sliding, chest and arms open; then the fists
                {
                    float up = Ease(t, 0.95f, 1.2f), pump = up * Mathf.Abs(Wave(t, 1.6f)); p.Toe = 1f; p.Legs2(14f - 6f * up, 14f, 104f); p.Turn = new Vector3(Mathf.Lerp(-16f, 2f, up), 0f, 3f * Wave(t, 0.8f)); p.Bend = new Vector3(Mathf.Lerp(-16f, 6f, up), 0f, 0f);
                    p.Arms2(Mathf.Lerp(-12f, 35f, up), Mathf.Lerp(104f, 42f, up), Mathf.Lerp(14f, 105f + 20f * pump, up), Mathf.Lerp(0f, -14f, up)); return true;
                }
                case 1:     // arms folded, chin up, not a word
                {
                    float nod = Ease(t, 1.1f, 1.25f) * (1f - Ease(t, 1.3f, 1.5f)); p.Legs2(1f, 11f, 3f); p.Turn = new Vector3(-3f, 0f, 0f); p.Bend = new Vector3(-7f + 8f * nod, 6f * Wave(t, 0.25f), 0f);
                    p.Hand(0, 34f, 14f, 104f, 66f); p.Hand(1, 24f, 16f, 112f, 62f); return true;
                }
                case 2:     // up, round once, and down with everything open
                {
                    float crouch = Ease(t, 0f, 0.16f) * (1f - Ease(t, 0.18f, 0.28f)), fly = Mathf.InverseLerp(0.22f, 0.78f, t), land = Ease(t, 0.74f, 0.84f), give = land * (1f - Ease(t, 0.86f, 1.15f)); p.Lift = 2.1f * fly * (1f - fly);
                    p.Turn = new Vector3(0f, 360f * Mathf.SmoothStep(0f, 1f, fly), 0f); p.Toe = 4f * fly * (1f - fly); float air = p.Toe;
                    p.Legs2(48f * crouch + 24f * give + 12f * air, 4f + 15f * land, 88f * crouch + 44f * give + 30f * air); p.Bend = new Vector3(26f * crouch - 9f * land, 0f, 0f);
                    p.Arms2(Mathf.Lerp(-45f * crouch + 150f * air, -26f, land), Mathf.Lerp(18f, 36f, land), Mathf.Lerp(30f, 6f, land), 0f); return true;
                }
                case 3:     // a somersault backward, then a fist to the sky
                {
                    float crouch = Ease(t, 0f, 0.2f) * (1f - Ease(t, 0.24f, 0.32f)), fly = Mathf.InverseLerp(0.26f, 0.92f, t), arc = 4f * fly * (1f - fly), tuck = Ease(fly, 0.12f, 0.4f) * (1f - Ease(fly, 0.62f, 0.9f)), give = Ease(t, 0.88f, 0.97f) * (1f - Ease(t, 1f, 1.25f)), after = Ease(t, 1.12f, 1.3f);
                    p.Turn = new Vector3(-360f * Mathf.SmoothStep(0f, 1f, fly), 0f, 0f); p.Toe = arc; p.Hips = Mathf.Clamp01(Mathf.Min(fly, 1f - fly) * 9f); p.HipsAt = 0.93f + 0.75f * arc;
                    p.Legs2(52f * crouch + 112f * tuck + 34f * give, 5f + 7f * after, 92f * crouch + 122f * tuck + 58f * give); p.Bend = new Vector3(24f * crouch + 30f * tuck + 12f * give, 0f, 0f);
                    p.Arms2(-40f * crouch + 160f * Ease(t, 0.2f, 0.32f) * (1f - tuck) * (1f - Ease(fly, 0.6f, 1f)) + 60f * tuck, 16f + 30f * give, 20f + 60f * tuck, 0f); if (after > 0f) { p.Hand(1, 168f * after, 12f, 8f, 0f); p.Hand(0, 6f, 22f, 60f, 20f); }
                    return true;
                }
                case 4:     // the dance of the quarter: shoulders shaking, arms out, from one foot to the other
                {
                    float beat = Wave(t, 1.25f), l = Mathf.Max(0f, beat), r = Mathf.Max(0f, -beat); p.Turn = new Vector3(0f, 14f * beat, 5f * beat); p.Bend = new Vector3(3f, 9f * Wave(t, 5f), -7f * beat);
                    p.Leg(0, 10f + 34f * l, 9f, 16f + 62f * l); p.Leg(1, 10f + 34f * r, 9f, 16f + 62f * r); p.Hand(0, 0f, 92f + 14f * beat, 62f + 22f * beat, -92f); p.Hand(1, 0f, 92f - 14f * beat, 62f - 22f * beat, -92f); return true;
                }
                case 5:     // I cannot hear you
                {
                    float beg = Ease(t, 0.9f, 1.1f); p.Legs2(4f, 13f, 9f); p.Turn = new Vector3(2f, 4f, 0f); p.Bend = new Vector3(6f, -6f, -11f - 3f * Wave(t, 0.9f));
                    p.Hand(1, -8f, 121f, 128f, -86f); p.Hand(0, Mathf.Lerp(-10f, 30f, beg), Mathf.Lerp(34f, 62f, beg), Mathf.Lerp(88f, 40f + 22f * Wave(t, 2f), beg), Mathf.Lerp(52f, -60f, beg)); return true;
                }
                case Mates: { float hop = Mathf.Abs(Wave(t, 0.95f, who * 0.13f)); p.Lift = 0.30f * hop; p.Toe = hop; p.Legs2(6f + 14f * (1f - hop), 7f, 10f + 28f * (1f - hop)); p.Bend = new Vector3(-6f, 0f, 0f); p.Arms2(8f, 152f + 10f * hop, 22f - 16f * hop, 0f); return true; }
                case Mates + 1: { float clap = 0.5f + 0.5f * Wave(t, 2.1f, who * 0.2f); p.Legs2(5f, 8f, 9f + 5f * clap); p.Bend = new Vector3(-4f, 5f * Wave(t, 0.5f), 0f); p.Arms2(Mathf.Lerp(50f, 38f, clap), Mathf.Lerp(32f, 46f, clap), 90f, Mathf.Lerp(25f, -6f, clap)); return true; }
                case Mates + 2: { float pump = 0.5f + 0.5f * Wave(t, 1.5f, who * 0.2f); p.Legs2(12f + 10f * pump, 12f, 22f + 16f * pump); p.Bend = new Vector3(6f + 7f * pump, 0f, 0f); p.Arms2(Mathf.Lerp(58f, 24f, pump), 34f, Mathf.Lerp(126f, 98f, pump), -12f); return true; }
                // The run to the corner: wings, one finger up, or arms thrown open.
                case 10: { float bank = 14f * Wave(t, 0.75f); p.Bend = new Vector3(2f, 0f, bank); p.Hand(0, 2f, 88f + bank, 4f, 0f); p.Hand(1, 2f, 88f - bank, 4f, 0f); return false; }
                case 11: p.Hand(1, 166f, 8f, 6f + 6f * Wave(t, 2f), 0f); p.Hand(0, 20f * Wave(t, 2.6f), 24f, 80f, 16f); return false;
                case 12: p.Arms2(24f, 118f + 8f * Wave(t, 1.6f), 20f, 0f); return false;
                // The others: hands on the head, hands on the hips, bent double.
                case Sad: p.Bend = new Vector3(8f, 6f * Wave(t, 0.2f, who), 0f); p.Arms2(50f, 106f, 143f, -80f); return false;
                case Sad + 1: p.Bend = new Vector3(13f, 0f, 3f * Wave(t, 0.2f, who)); p.Arms2(-22f, 44f, 84f, 58f); return false;
                default: p.Legs2(62f, 9f, 46f); p.Turn = new Vector3(42f, 0f, 0f); p.Bend = new Vector3(24f, 0f, 0f); p.Arms2(52f, 8f, 12f, 6f); return true;
            }
        }

        /// The two dodges that are all feet. u: how far through it, 0 to 1. Across: the far foot pushes it, the near one opens and lands. Back: the sole on the ball, drawn in under him.
        public static void Trick(BodyPose p, bool back, bool right, float u)
        {
            p.Clear(); float e = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI); int near = right ? 1 : 0;
            if (back) { p.Leg(near, Mathf.Lerp(44f, -10f, Ease(u, 0.1f, 1f)), 5f, Mathf.Lerp(16f, 34f, u)); p.Leg(1 - near, Mathf.Lerp(8f, 26f, u), 9f, 34f + 30f * e); p.Bend = new Vector3(14f + 12f * e, 0f, 0f); p.Toe = 0.35f; return; }
            p.Leg(near, 10f, 10f + 42f * e, 26f + 26f * e); p.Leg(1 - near, 20f + 14f * e, Mathf.Lerp(34f, -14f, u), 36f + 10f * e); p.Bend = new Vector3(16f, 0f, (right ? 1f : -1f) * 10f * e);
        }

        /// Who does what in this tick of the match; -1: nothing.
        public static int Of(StreetMatch m, StreetPlayer p, out float t)
        {
            t = (m.Tick - p.ActTick) / (float)StreetMatch.Hz; if (p.Act == StreetAct.Celebrate) return p.Kind; if (p.Act != StreetAct.None) return -1; bool slow = p.Vel.Length < 1f;
            if (m.Phase == StreetPhase.Over)
            {
                if (m.PhaseTicks < 12 + p.Id * 3) return -1; t = (m.PhaseTicks - 12 - p.Id * 3) / (float)StreetMatch.Hz; if (!slow || m.Winner > 1) return -1;
                return p.Side == m.Winner ? new[] { Mates, 4, Mates + 1, Mates + 2, 1 }[p.Id % 5] : Sad + p.Id % 3;
            }
            if (m.Phase != StreetPhase.Goal || m.PhaseTicks < 10) return -1; t = (m.PhaseTicks - 10) / (float)StreetMatch.Hz; int side = m.Scorer < 0 ? -1 : m.Players[m.Scorer].Side;
            if (p.Id == m.Scorer) return 10 + m.Party % 3; if (p.Side == side) return p.Keeper ? slow ? Mates : -1 : 12;
            if (m.PhaseTicks < 26 + p.Id * 2) return -1; t = (m.PhaseTicks - 26 - p.Id * 2) / (float)StreetMatch.Hz; int sad = Sad + (p.Id + m.Party) % 3; return sad == Sad + 2 && !slow ? Sad + 1 : sad;
        }
    }
}
