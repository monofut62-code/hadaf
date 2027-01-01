using Hadaf.Sim.Street;
using UnityEngine;

namespace Hadaf.Street
{
    /// Who plays for whom: thirty-four invented men, five to a neighbourhood and four more on our bench, keeper first. Ten heads and ten heads of hair were modelled; each man is one of each, reshaped and
    /// painted over by the numbers written here (StreetFace moves the points, HaibaPlayer.shader does the painting).
    public static class StreetSquad
    {
        /// How a man carries himself, from his name: the same in every match (CharacterAnimator.Manner).
        public static Vector4 Manner(string name)
        {
            uint h = 2166136261; foreach (char c in name) h = (h ^ c) * 16777619; float One() { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return (h & 0xFFFF) / 32767.5f - 1f; } return new Vector4(One(), One(), One(), One());
        }

        public sealed class Man
        {
            /// Which of the ten heads and heads of hair he starts from; his height and breadth against the model's.
            public int Head, Hair; public float Tall, Wide;
            public Color Skin, HairColour, Iris;
            /// Brows and beard: darker than hair that sun or bleach has made light.
            public Color Roots => Color.Lerp(HairColour, new Color(0.24f, 0.15f, 0.085f), Mathf.InverseLerp(0.35f, 0.62f, HairColour.g) * 0.85f + (HairColour.r > 0.5f ? 0.15f : 0f));
            /// Head breadth, jaw, length of the lower face, chin, nose breadth, nose length, nose bridge, lips, cheekbones, cheeks, brow ridge, eye size, eye slant, ears: all -1 to 1.
            public float[] Shape;
            /// Beard: along the jaw, over the lip, on the chin, how full. Marks: age, freckles, scar, thicker brows.
            public Vector4 Beard, Marks;
            /// Made from pictures (tools/faces/bake.py): the skin and hair wrapped round his head, and the points that pull the head into his shape. Null: painted by the numbers above. Shaven: his hair is so short that it is only painted on the head.
            public Texture2D Photo; public bool Shaven; public Vector3[] At, Pull;

            /// The same man with a face from pictures. The model he is pulled out of is always head 9.
            public Man With(Texture2D photo, string points)
            {
                var c = System.Globalization.CultureInfo.InvariantCulture; var rows = points.Split(new[] { '\n' }, System.StringSplitOptions.RemoveEmptyEntries); float[] N(string s) => System.Array.ConvertAll(s.Trim().Split(' '), x => float.Parse(x, c));
                var m = (Man)MemberwiseClone(); var first = N(rows[0]); int n = rows.Length - 1; m.Photo = photo; m.Shaven = first[4] > 0.5f; m.Head = 9; m.Skin = new Color(first[1], first[2], first[3]); m.At = new Vector3[n]; m.Pull = new Vector3[n];
                for (int i = 0; i < n; i++) { var r = N(rows[i + 1]); m.At[i] = new Vector3(r[0], r[1], r[2]); m.Pull[i] = new Vector3(r[3], r[4], r[5]); } return m;
            }
            /// Where a point of the head goes in him: by the pictures (each point pulls by its distance; the last four rows are the even part), or by the numbers.
            public Vector3 Shaped(Vector3 p)
            {
                if (At == null) return StreetSquad.Shaped(p, Shape); int n = At.Length - 4; var d = Pull[n] + Pull[n + 1] * p.x + Pull[n + 2] * p.y + Pull[n + 3] * p.z; for (int i = 0; i < n; i++) d += Pull[i] * (p - At[i]).magnitude; return p + d;
            }
        }

        /// The skins and hair the ten were painted with (street_paint.py), sRGB.
        static readonly Color[] Skins = { C(0.86f, 0.66f, 0.53f), C(0.78f, 0.57f, 0.43f), C(0.69f, 0.48f, 0.35f), C(0.55f, 0.36f, 0.25f), C(0.38f, 0.24f, 0.17f) }, Hairs = { C(0.085f, 0.070f, 0.064f), C(0.20f, 0.125f, 0.08f), C(0.11f, 0.075f, 0.055f), C(0.47f, 0.33f, 0.18f) };
        static readonly int[] SkinOf = { 1, 3, 1, 4, 2, 2, 1, 3, 0, 2 }, HairOf = { 2, 0, 0, 0, 0, 0, 1, 0, 3, 0 };
        public static Color SkinWas(int head) => Skins[SkinOf[head]]; public static Color HairWas(int hair) => Hairs[HairOf[hair]];
        /// How the sides are cut, by kind of hair: bare skin below the first height on the head, all there above the second, and how dark the scalp is.
        public static Vector4 Sides(int hair) => hair == 1 || hair == 5 ? new Vector4(1.640f, 1.700f, 0.95f, 0.45f) : hair == 2 || hair == 4 ? new Vector4(1.650f, 1.735f, 1f, 0f) : hair == 0 || hair == 9 ? new Vector4(1.625f, 1.705f, 1f, 0f) : new Vector4(1.560f, 1.640f, 1f, 0f);
        static Color C(float r, float g, float b) => new Color(r, g, b);

        // Skins between the painted ones, hair and eyes.
        static readonly Color Pale = C(0.82f, 0.64f, 0.53f), Fair = C(0.79f, 0.59f, 0.46f), Olive = C(0.74f, 0.54f, 0.40f), Tan = C(0.70f, 0.49f, 0.35f), Brown = C(0.60f, 0.40f, 0.27f), Deep = C(0.47f, 0.30f, 0.20f), Dark = C(0.36f, 0.23f, 0.165f);
        static readonly Color Black = C(0.075f, 0.062f, 0.058f), Coal = C(0.13f, 0.095f, 0.075f), Chestnut = C(0.27f, 0.155f, 0.09f), Red = C(0.46f, 0.19f, 0.08f), Blond = C(0.58f, 0.42f, 0.23f), Bleached = C(0.80f, 0.68f, 0.44f), Grey = C(0.42f, 0.41f, 0.40f);
        static readonly Color Hazel = C(0.34f, 0.24f, 0.10f), Umber = C(0.20f, 0.11f, 0.06f), Green = C(0.26f, 0.36f, 0.20f), Blue = C(0.26f, 0.42f, 0.54f), Steel = C(0.40f, 0.45f, 0.48f);

        static Man M(int head, int hair, float tall, float wide, Color skin, Color colour, Color iris, Vector4 beard, Vector4 marks, params float[] shape) => new Man { Head = head, Hair = hair, Tall = tall, Wide = wide, Skin = skin, HairColour = colour, Iris = iris, Beard = beard, Marks = marks, Shape = shape };
        static Vector4 V(float a = 0f, float b = 0f, float c = 0f, float d = 0f) => new Vector4(a, b, c, d);

        // Hair: 0 crop, 1 shaved, 2 curls on top, 3 afro, 4 quiff, 5 shaved, 6 a knot, 7 curls, 8 long under a band, 9 crop.
        static readonly Man[][] Teams =
        {
            new[] {   // ours
                M(0, 0, 1.04f, 1.03f, Olive, Coal, Umber, V(0.6f, 0.6f, 0.7f, 0.5f), V(0.35f, 0, 0, 0.4f),           0.2f, 0.6f, 0.1f, 0.3f, 0.1f, 0.3f, 0.4f, -0.2f, 0.1f, 0, 0.6f, -0.2f, 0, 0.2f),
                M(1, 1, 1.03f, 1.05f, Deep, Black, Umber, V(0, 0, 0.9f, 0.8f), V(0.1f, 0, 1f, 0),                     0.1f, 0.5f, -0.1f, 0.2f, 0.7f, -0.1f, -0.2f, 0.6f, 0.3f, 0, 0.4f, 0, 0, -0.1f),
                M(3, 2, 0.96f, 0.98f, Tan, Black, Hazel, V(), V(0, 0.2f, 0, 0),                                       -0.4f, -0.6f, -0.4f, -0.4f, -0.1f, -0.3f, -0.4f, 0.3f, -0.2f, 0.5f, -0.6f, 0.7f, 0.2f, 0.6f),
                M(3, 3, 0.99f, 0.98f, Dark, Black, Umber, V(0, 0.5f, 0, 0.4f), V(),                                   -0.2f, -0.2f, 0.4f, 0, 0.6f, 0.1f, -0.3f, 0.7f, 0.6f, -0.5f, 0, 0.1f, 0.3f, 0),
                M(4, 4, 1.00f, 1.00f, Olive, Black, Green, V(0.35f, 0.3f, 0.5f, 0.35f), V(0, 0, 0, 0.3f),             -0.1f, 0.1f, 0.1f, 0.2f, -0.3f, 0.1f, 0.2f, 0, 0.6f, -0.5f, 0.2f, 0.2f, 0.3f, -0.2f),
                // the four who wait on the bench
                M(5, 0, 1.03f, 1.07f, Tan, Coal, Umber, V(0.7f, 0.5f, 0.8f, 0.7f), V(0.3f, 0, 0, 0.5f),               0.4f, 0.7f, 0, 0.4f, 0.4f, 0.2f, 0.4f, -0.1f, 0.1f, 0.3f, 0.7f, -0.4f, -0.2f, 0.2f),
                M(9, 7, 0.95f, 0.96f, Fair, Chestnut, Green, V(), V(0, 0.6f, 0, 0),                                   -0.4f, -0.5f, -0.2f, -0.1f, -0.2f, 0.2f, 0, 0.2f, 0.3f, 0.1f, -0.4f, 0.5f, 0.3f, 0.4f),
                M(7, 5, 1.01f, 0.95f, Dark, Black, Umber, V(0, 0.3f, 0.5f, 0.5f), V(0.1f, 0, 0, 0),                   -0.3f, 0, 0.3f, 0.2f, 0.5f, 0, -0.2f, 0.5f, 0.7f, -0.7f, 0.1f, 0, 0.2f, 0),
                M(2, 9, 1.02f, 1.02f, Olive, Black, Hazel, V(0.2f, 0.9f, 0.3f, 0.6f), V(0.2f, 0, 0.6f, 0.4f),         0, 0.3f, 0.2f, 0.1f, 0.1f, 0.6f, 0.6f, -0.1f, 0.4f, -0.3f, 0.3f, -0.1f, 0, 0.1f),
            },
            new[] {   // the Sea: sun, salt and bleached hair
                M(9, 1, 1.05f, 1.06f, Tan, Bleached, Hazel, V(0, 0.9f, 0, 0.8f), V(0.5f, 0, 0, 0.3f),                 0.3f, 0.3f, 0.1f, 0.1f, 0.3f, 0.5f, 0.3f, -0.1f, 0, 0.4f, 0.4f, -0.3f, -0.2f, 0.5f),
                M(8, 8, 1.01f, 1.00f, Fair, Blond, Blue, V(0.3f, 0.2f, 0.4f, 0.4f), V(0.1f, 0.8f, 0, 0),              -0.2f, 0, 0.4f, 0.3f, -0.4f, 0.2f, -0.2f, -0.3f, 0.3f, -0.3f, 0.1f, 0.1f, -0.2f, 0),
                M(3, 7, 0.95f, 0.96f, Brown, Chestnut, Umber, V(), V(0, 0.3f, 0, 0),                                  -0.3f, -0.6f, -0.5f, -0.5f, 0.2f, -0.4f, -0.5f, 0.5f, -0.1f, 0.7f, -0.7f, 0.8f, 0, 0.7f),
                M(2, 2, 1.06f, 1.08f, Tan, Bleached, Green, V(0.8f, 0.7f, 1f, 0.8f), V(0.2f, 0, 0, 0.5f),             0.3f, 0.9f, 0.3f, 0.6f, 0.2f, 0.4f, 0.8f, 0, 0.3f, -0.2f, 0.9f, -0.3f, -0.1f, 0),      // the star: a cannon
                M(9, 4, 0.99f, 0.97f, Olive, Coal, Hazel, V(0, 0.25f, 0.3f, 0.3f), V(0, 0.4f, 0, 0),                  -0.5f, -0.3f, 0.2f, 0, -0.2f, 0.7f, 0.9f, -0.2f, 0.1f, -0.4f, 0, 0, 0.4f, 0.3f),
            },
            new[] {   // the Market: sharp haircuts and thin moustaches
                M(7, 2, 0.99f, 1.04f, Brown, Black, Umber, V(0.5f, 0.6f, 0.6f, 0.6f), V(0.3f, 0, 0, 0.2f),            0.4f, 0.4f, -0.4f, -0.3f, 0.6f, 0, 0, 0.3f, 0, 1f, 0.1f, -0.2f, 0, 0.3f),
                M(9, 0, 0.97f, 0.99f, Tan, Black, Umber, V(0, 1f, 0, 0.9f), V(0.5f, 0, 0, 0.6f),                      0, -0.1f, 0.1f, -0.2f, 0.3f, 0.8f, 0.9f, -0.3f, 0, 0.3f, 0.5f, -0.4f, -0.4f, 0.5f),
                M(4, 9, 1.02f, 0.96f, Olive, Chestnut, Hazel, V(0.3f, 0.3f, 0.3f, 0.35f), V(),                        -0.6f, -0.2f, 0.7f, 0.2f, -0.4f, 0.5f, 0.3f, 0, 0.4f, -0.8f, 0, 0, 0.2f, 0.2f),
                M(3, 7, 0.96f, 0.95f, Deep, Black, Umber, V(0, 0.2f, 0.6f, 0.6f), V(0, 0, 0, 0),                      -0.2f, -0.4f, -0.1f, 0.1f, 0.4f, -0.2f, -0.4f, 0.8f, 0.5f, 0, -0.4f, 0.5f, 0.5f, 0),
                M(9, 4, 0.94f, 0.95f, Tan, Red, Green, V(0, 0.55f, 0.5f, 0.5f), V(0, 0.5f, 1f, 0.2f),                 -0.4f, -0.5f, -0.1f, 0.5f, -0.3f, 0.2f, -0.1f, 0.1f, 0.8f, -0.5f, -0.2f, 0.4f, 0.8f, 0),      // the star: a trickster
            },
            new[] {   // the Mountain: broad, bearded, scarred
                M(5, 5, 1.06f, 1.08f, Olive, Black, Umber, V(1f, 0.9f, 1f, 0.9f), V(0.7f, 0, 0, 0.6f),                0.5f, 0.8f, 0, 0.3f, 0.5f, 0.3f, 0.5f, -0.3f, 0, 0.5f, 0.8f, -0.5f, -0.3f, 0.3f),
                M(5, 6, 1.08f, 1.12f, Fair, Red, Steel, V(1f, 1f, 1f, 1f), V(0.5f, 0.4f, 1f, 0.6f),                   0.6f, 1f, 0.3f, 0.8f, 0.3f, 0.3f, 0.6f, -0.4f, 0.3f, 0, 1f, -0.6f, -0.2f, 0),              // the star: a wall
                M(6, 0, 1.01f, 1.05f, Fair, Chestnut, Hazel, V(0.8f, 0.6f, 0.8f, 0.7f), V(0.2f, 0, 0, 0.3f),          0.1f, 0.5f, 0.2f, 0, -0.1f, 0.6f, 0.7f, 0, 0.5f, -0.4f, 0.5f, -0.1f, -0.4f, 0.2f),
                M(1, 1, 1.02f, 1.07f, Brown, Black, Umber, V(0.6f, 0, 0.8f, 0.7f), V(0.4f, 0, 0, 0.4f),               0.4f, 0.7f, -0.3f, 0.1f, 0.8f, -0.2f, 0, 0.4f, 0.1f, 0.6f, 0.6f, -0.3f, 0, 0.6f),
                M(6, 9, 0.99f, 1.02f, Olive, Coal, Green, V(0.7f, 0.7f, 0.5f, 0.6f), V(0.1f, 0, 0, 0.5f),             -0.1f, 0.3f, 0.5f, 0.4f, 0, 0.1f, -0.2f, 0.2f, 0.7f, -0.7f, 0.7f, 0, 0.1f, 0),
            },
            new[] {   // the Citadel: older, colder, grey at the temples
                M(0, 1, 1.15f, 1.12f, Pale, Grey, Steel, V(0.3f, 0.3f, 0.3f, 0.5f), V(0.9f, 0, 1f, 0.2f),             0.3f, 1f, 0.8f, 0.7f, 0.2f, 0.5f, 0.7f, -0.7f, 0.6f, -0.6f, 1f, -0.7f, -0.3f, 0.4f),       // the star: the keeper nobody has beaten
                M(5, 0, 1.04f, 1.04f, Tan, Grey, Umber, V(0.9f, 0.8f, 1f, 0.8f), V(0.8f, 0, 0, 0.3f),                 0.1f, 0.5f, 0.1f, 0.1f, 0.4f, 0.6f, 0.4f, -0.2f, 0, 0.2f, 0.7f, -0.4f, -0.5f, 0.5f),
                M(3, 5, 1.02f, 1.02f, Dark, Black, Umber, V(0.2f, 0.4f, 0.9f, 0.7f), V(0.5f, 0, 0, 0),                0.2f, 0.4f, 0.2f, 0, 0.8f, 0.1f, 0, 0.6f, 0.4f, -0.2f, 0.6f, -0.2f, 0, 0.1f),
                M(9, 9, 1.00f, 1.00f, Pale, Blond, Blue, V(0, 0, 0, 0), V(0.4f, 0, 0, 0),                             -0.3f, 0.2f, 0.5f, 0.6f, -0.6f, 0.4f, -0.1f, -0.7f, 0.5f, -0.8f, 0.4f, -0.1f, -0.1f, 0),
                M(6, 4, 1.03f, 1.01f, Olive, Coal, Hazel, V(0.2f, 1f, 0.4f, 0.7f), V(0.6f, 0, 0, 0.4f),               0, 0.2f, 0.1f, -0.1f, 0, 0.9f, 1f, -0.4f, 0.2f, -0.1f, 0.5f, -0.3f, -0.4f, 0.4f),
            },
            new[] {   // the Light: the best of everywhere, and Mansour
                M(7, 5, 1.05f, 1.02f, Deep, Black, Hazel, V(0.4f, 0.5f, 0.6f, 0.6f), V(0.2f, 0, 0, 0.2f),             0.1f, 0.3f, 0, 0.2f, 0.3f, 0, 0, 0.5f, 0.6f, -0.3f, 0.3f, 0.1f, 0.2f, 0),
                M(6, 6, 1.02f, 1.02f, Olive, Black, Umber, V(0.7f, 0.6f, 0.7f, 0.6f), V(0.2f, 0, 0, 0.3f),            0, 0.4f, 0.2f, 0.3f, 0, 0.2f, 0.3f, 0, 0.4f, -0.3f, 0.4f, 0, 0, 0),
                M(3, 3, 0.97f, 0.97f, Dark, Coal, Umber, V(), V(),                                                    -0.4f, -0.5f, -0.2f, -0.2f, 0.4f, -0.2f, -0.4f, 0.6f, 0.4f, 0.2f, -0.5f, 0.7f, 0.4f, 0.3f),
                M(8, 7, 0.98f, 0.98f, Pale, Red, Green, V(0.2f, 0.2f, 0.4f, 0.4f), V(0, 1f, 0, 0),                    -0.2f, -0.2f, 0.1f, 0, -0.3f, 0.3f, -0.3f, 0.1f, 0.2f, 0, -0.1f, 0.3f, -0.1f, 0.5f),
                M(4, 0, 1.03f, 1.02f, Brown, Grey, Hazel, V(0.8f, 0.8f, 0.9f, 0.75f), V(0.85f, 0, 0, 0.3f),           0, 0.5f, 0.2f, 0.3f, 0.2f, 0.3f, 0.4f, 0, 0.6f, -0.4f, 0.5f, -0.1f, 0, 0.1f),               // the star: Mansour, twenty years on
            },
        };

        /// Whom we meet outside the story: one from each of them, in the red.
        static readonly (int, int)[] Any = { (5, 0), (3, 2), (1, 2), (2, 1), (4, 4) };
        /// Which man of which team a player 0-4 is, by the line-up (StreetMen): one of ours, or a star who has joined.
        static (int, int) Ours(int player, int line) => player == 0 ? (line & StreetMen.Keeper) != 0 ? Star(3) : (0, 0) : Who(StreetMen.At(line, player - 1));
        static (int, int) Star(int c) => (c + 1, StreetRivals.Star[c]);
        static (int, int) Who(int man) => man < StreetMen.Bench ? (0, 1 + man) : Star(StreetMen.From(man));
        /// The name of one of those we may choose from (StreetMen), or of a neighbourhood's star.
        public static string NameOf(int man) { var (t, n) = Who(man); return $"street.man.{t}.{n}"; }
        public static string NameOfStar(int c) { var (t, n) = Star(c); return $"street.man.{t}.{n}"; }
        /// Player 0-9 of a match against a chapter (-1: outside the story).
        public static Man Of(int player, int chapter, int line) => player < 5 ? Teams[Ours(player, line).Item1][Ours(player, line).Item2] : chapter < 0 ? Teams[Any[player - 5].Item1][Any[player - 5].Item2] : Teams[chapter + 1][player - 5];
        /// The key of his name in the tables of words.
        public static string Name(int player, int chapter, int line) { var (t, n) = player < 5 ? Ours(player, line) : chapter < 0 ? Any[player - 5] : (chapter + 1, player - 5); return $"street.man.{t}.{n}"; }

        // ------------------------------------------------------------------ the shape of a head
        static float Sq(float a) => a * a;
        static float Bump(float x, float y, float cx, float cy, float r) => Mathf.Exp(-(Sq(x - cx) + Sq(y - cy)) / (r * r));
        static float Ease(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        /// Where a point of the head (metres, x across, y up, z forward) goes in him. The neck stays.
        public static Vector3 Shaped(Vector3 p, float[] a)
        {
            float x = Mathf.Abs(p.x), s = Mathf.Sign(p.x), y = p.y, z = p.z, front = Mathf.InverseLerp(0.030f, 0.062f, z), up = Ease(1.565f, 1.605f, y); var d = Vector3.zero; var q = new Vector2(x - 0.0318f, y - 1.6985f);
            float eye = Mathf.Exp(-q.sqrMagnitude / (0.0165f * 0.0165f)) * front; d.x += q.x * 0.17f * a[11] * eye; d.y += (q.y * 0.26f * a[11] + q.x * 0.12f * a[12]) * eye;
            d.x += x * 0.045f * a[0] * Ease(1.60f, 1.66f, y);
            d.x += x * 0.115f * a[1] * Ease(1.555f, 1.598f, y) * Ease(1.668f, 1.615f, y) * Ease(-0.02f, 0.02f, z);
            d.y += -0.0085f * a[2] * Ease(1.690f, 1.628f, y) * up * Ease(-0.02f, 0.04f, z);
            float chin = Bump(x, y, 0f, 1.600f, 0.021f) * front; d.z += 0.0085f * a[3] * chin; d.y -= 0.0025f * a[3] * chin;
            float wing = Bump(x, y, 0.014f, 1.667f, 0.014f) * front; d.x += 0.0052f * a[4] * wing * Mathf.Min(1f, x / 0.008f);
            float tip = Bump(x, y, 0f, 1.670f, 0.013f) * front; d.z += 0.0068f * a[5] * tip; d.y -= 0.0022f * a[5] * tip;
            d.z += 0.0052f * a[6] * Mathf.Exp(-Sq(x / 0.008f) - Sq((y - 1.689f) / 0.011f)) * front;
            float lip = Mathf.Exp(-Sq(x / 0.022f) - Sq((y - 1.6322f) / 0.011f)) * front; d.z += 0.0034f * a[7] * lip; d.y += (y - 1.6322f) * 0.30f * a[7] * lip;
            float bone = Bump(x, y, 0.056f, 1.675f, 0.018f) * Mathf.InverseLerp(0f, 0.045f, z); d.x += 0.0045f * a[8] * bone; d.z += 0.0030f * a[8] * bone;
            float cheek = Bump(x, y, 0.050f, 1.643f, 0.021f) * Mathf.InverseLerp(0f, 0.045f, z); d.x += 0.0055f * a[9] * cheek; d.z += 0.0040f * a[9] * cheek;
            d.z += 0.0044f * a[10] * Mathf.Exp(-Sq((y - 1.7165f) / 0.0085f)) * Mathf.InverseLerp(0.064f, 0.045f, x) * front;
            float ear = Ease(0.076f, 0.084f, x) * Ease(1.640f, 1.658f, y) * Ease(1.730f, 1.712f, y) * Ease(0.03f, 0.01f, z); d.x += 0.0070f * a[13] * ear; d.y += (y - 1.685f) * 0.13f * a[13] * ear;
            return new Vector3(p.x + d.x * s, y + d.y, z + d.z);
        }

        /// The normal of the reshaped surface: across what two short steps along the old one have become.
        public static Vector3 Turned(Vector3 p, Vector3 n, Man a)
        {
            const float E = 0.0012f; Vector3 u = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, v = Vector3.Cross(n, u), at = a.Shaped(p);
            Vector3 m = Vector3.Cross((a.Shaped(p + u * E) - at) / E, (a.Shaped(p + v * E) - at) / E).normalized; return Vector3.Dot(m, n) < 0f ? -m : m;
        }
    }
}
