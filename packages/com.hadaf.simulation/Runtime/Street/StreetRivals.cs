namespace Hadaf.Sim.Street
{
    /// The five neighbourhoods of the story, weakest first, each with its own way of playing. A level below 3 is the quick match's: easy, normal, hard;
    /// from 10 on it is a chapter of the story.
    public static class StreetRivals
    {
        public const int Count = 5, Story = 10;

        public static StreetSkill Of(int level) => level >= Story ? Chapter(level - Story) : level == 0 ? StreetSkill.Easy : level == 1 ? StreetSkill.Normal : StreetSkill.Hard;

        /// Where the shared haiba stands at the start: the last two have a name that is feared.
        public static float Start(int chapter) => chapter == 3 ? -0.15f : chapter == 4 ? -0.3f : 0f;
        /// A bold word before the match: that much more of it is ours at the start. It is seen, not felt: 400 matches each way, and up to 0.8, were won as often with it as without.
        public const float Word = 0.2f;
        public static float Start(int chapter, bool bold) => Start(chapter) + (bold ? Word : 0f);

        /// Which of the five (0 the keeper) is the one people come to see, and what he is good at. Side 1 of a match of the story.
        public static readonly int[] Star = { 3, 4, 1, 0, 4 };
        static readonly StreetGift[] Gift =
        {
            new StreetGift { Shot = 3f, Sweet = 0.25f },          // the Sea: hits it harder than anyone
            new StreetGift { Dodge = 0.30f, Pace = 0.02f },       // the Market: never goes straight
            new StreetGift { Tackle = 0.9f, Pace = 0.02f },       // the Mountain: nobody gets by
            new StreetGift { Reach = 0.14f },                     // the Citadel: arms as wide as the goal
            new StreetGift { Pace = 0.03f, Shot = 1f, Sweet = 0.15f, Dodge = 0.1f },   // the Light: Mansour, who could do it all
        };

        /// Gives side 1 the level's way of playing and its star his gift.
        public static void Dress(StreetMatch m, int code)
        {
            int level = code & 63, guest = level >= Story ? level - Story : (code >> 8 & 7) - 1; m.Ai[1] = Of(level); if ((code & Men) != 0) StreetMen.Dress(m, code >> 12 & 4095 | (code >> 25 & 31) << 12); if (guest >= 0) m.Players[StreetMatch.PerSide + Star[guest]].Gift = Gift[guest];
        }
        /// The level with a line-up of ours in it (StreetMen); without one ours are all alike, as in matches kept before there were line-ups.
        const int Men = 1 << 24; public static int With(int code, int line) => code & 4095 | (line & 4095) << 12 | Men | (line >> 12) << 25;
        /// The match that grows, as one number with its level: played against a neighbourhood, 0 to 4, and its star. Tune before the match is made, Dress after.
        public static int Growing(int level, int guest) => level | 64 | guest + 1 << 8;
        public static StreetTuning Tune(StreetTuning t, int code) { t.Grow = (code & 64) != 0; return t; }

        static StreetSkill Chapter(int i)
        {
            switch (i)
            {
                case 0: { var s = Between(StreetSkill.Easy, StreetSkill.Normal, 0f); s.Range = 12.5f; return s; }                                 // the Sea: shoots from anywhere
                case 1: { var s = Between(StreetSkill.Easy, StreetSkill.Normal, 0.6f); s.Dodge = 0.34f; s.Settle = 32; return s; }                 // the Market: tricks, keeps it too long
                case 2: { var s = Between(StreetSkill.Normal, StreetSkill.Hard, 0f); s.Press = 0.95f; s.Tackle = 0.0085f; return s; }              // the Mountain: hard on the man
                case 3: { var s = Between(StreetSkill.Normal, StreetSkill.Hard, 0.5f); s.Out = 5f; s.Late = 1; return s; }                         // the Citadel: a wall of a keeper
                default: { var s = Between(StreetSkill.Normal, StreetSkill.Hard, 1f); s.First = 0.4f; return s; }                                  // the Light: plays it first time
            }
        }

        static StreetSkill Between(StreetSkill a, StreetSkill b, float t)
        {
            float F(float x, float y) => x + (y - x) * t; int I(int x, int y) => (int)(x + (y - x) * t + 0.5f);
            return new StreetSkill
            {
                Think = I(a.Think, b.Think), React = I(a.React, b.React), Settle = I(a.Settle, b.Settle), Late = I(a.Late, b.Late), Tackle = F(a.Tackle, b.Tackle), Dodge = F(a.Dodge, b.Dodge), Aim = F(a.Aim, b.Aim),
                Press = F(a.Press, b.Press), Range = F(a.Range, b.Range), Pace = F(a.Pace, b.Pace), First = F(a.First, b.First), Sweet = F(a.Sweet, b.Sweet), Out = F(a.Out, b.Out), Wise = t >= 0.5f ? b.Wise : a.Wise
            };
        }
    }
}
