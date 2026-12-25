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
