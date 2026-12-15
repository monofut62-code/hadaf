using System;
using System.Collections.Generic;
using System.Linq;
using Hadaf.Localisation;
using Hadaf.Sim.Competition;
using Hadaf.Sim.Players;
using Hadaf.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.Modes
{
    /// A new tournament: format, size, the human's club, and how its matches are played.
    public sealed class TournamentSetupScreen : MenuScreen
    {
        static readonly int[][] Sizes = { new[] { 4, 8, 16 }, new[] { 8, 16 } };       // by TournamentFormat
        readonly GameFlow _flow;
        public TournamentFormat Format { get; private set; }
        public int Clubs { get; private set; } = 8;
        public Club Human { get; private set; }
        readonly MatchRequest _set;

        public TournamentSetupScreen(GameFlow flow) { _flow = flow; Human = flow.Clubs.Home; _set = flow.Setup.With(flow.Clubs); }
        public override void StartButton() => Draw();
        void Draw()
        {
            ulong seed = (ulong)DateTime.UtcNow.Ticks;
            _flow.StartCompetition(new CompetitionRun(new Tournament(Format, CompetitionRun.Entry(Human.Id, Clubs, seed), Human.Id, seed), _set));
        }

        public override UiControl Build(UiContext ctx, VisualElement root)
        {
            var L = ctx.Loc;
            Parts.Centre(ctx.TextKey(root, "cup.new", UiContext.Headline, ctx.Colours.Text, true));
            var list = UiContext.Box(root, FlexDirection.Column);
            list.style.width = 1000f; list.style.flexGrow = 1; list.style.alignSelf = Align.Center; list.style.alignItems = Align.Stretch; list.style.justifyContent = Justify.Center;
            UiOption Option(string key, IEnumerable<string> values, int index, Action<int> pick) => new UiOption(ctx, list, key, values.ToArray(), index, pick);

            var first = Option("cup.format", new[] { L.Get("cup.format.cup"), L.Get("cup.format.groups") }, (int)Format, i =>
            {
                Format = (TournamentFormat)i;
                if (!Sizes[i].Contains(Clubs)) Clubs = 8;
                Host.Redraw();                                                          // the sizes on offer follow the format
            });
            var sizes = Sizes[(int)Format];
            Option("cup.clubs", sizes.Select(n => Parts.Number(ctx, n)), Array.IndexOf(sizes, Clubs), i => Clubs = sizes[i]);
            var db = ClubMatch.Db.Clubs;
            Option("cup.your_club", db.Select(c => L.Get(c.NameKey)), db.IndexOf(Human), i => Human = db[i]);
            MatchSetupScreen.PlayRows(ctx, list, _set);
            var draw = new UiButton(ctx, list, "cup.draw", Draw, true);
            draw.style.minHeight = 76f; draw.style.marginTop = 20f;
            new UiHintBar(ctx, root);
            return first;
        }
    }

    /// The running tournament: group tables, matches by round and the bracket, and what happens next.
    public sealed class TournamentScreen : CompetitionScreen
    {
        Tournament T => (Tournament)C;
        public TournamentScreen(GameFlow flow, CompetitionRun run) : base(flow, run) { Tabs = T.Groups > 0 ? new[] { "cup.tab.tables", "cup.tab.matches", "cup.tab.bracket" } : new string[0]; }

        protected override string Keys => "cup";
        protected override string[] Tabs { get; }
        protected override int DefaultTab => T.Round < T.GroupRounds ? 0 : 2;
        protected override MenuScreen NewSetup() => new TournamentSetupScreen(Flow);

        /// "Group stage, round 2", "Quarter-finals" and so on.
        public override string RoundName(Localiser L, int round) =>
            round < T.GroupRounds ? L.Format("cup.round.group", ("n", round + 1)) : T.ClubsIn(round) > 8 ? L.Format("cup.round.of", ("n", T.ClubsIn(round))) : L.Get("cup.round." + T.ClubsIn(round));

        protected override void View(UiContext ctx, VisualElement view, int tab)
        {
            if (T.Groups > 0 && tab == 0) Tables(ctx, view);
            else if (T.Groups > 0 && tab == 1) Columns(ctx, view, 0, T.GroupRounds);
            else Columns(ctx, view, T.GroupRounds, T.Rounds);
        }

        // ---- group tables, two across

        void Tables(UiContext ctx, VisualElement view)
        {
            view.style.justifyContent = Justify.Center;
            for (int g = 0; g < T.Groups; g += 2)
            {
                var pair = UiContext.Box(view, FlexDirection.Row, g + 2 < T.Groups ? 24f : 0f);
                pair.style.alignItems = Align.Stretch;
                for (int k = g; k < g + 2; k++)
                {
                    var box = Panel(ctx, pair);
                    box.style.flexGrow = 1; box.style.flexBasis = 0;
                    if (k == g) box.style.marginRight = 24f;
                    Table(ctx, box, ctx.Loc.Get("cup.group." + (k + 1)), T.Table(k), 2);
                }
            }
        }

        // ---- rounds side by side: the group matches, or the bracket with its lines

        void Columns(UiContext ctx, VisualElement view, int from, int to)
        {
            bool bracket = from >= T.GroupRounds;
            var heads = UiContext.Box(view, FlexDirection.Row, 8f);
            var body = UiContext.Box(view, FlexDirection.Row);
            body.style.flexGrow = 1; body.style.flexShrink = 1; body.style.flexBasis = 0; body.style.alignItems = Align.Stretch;
            var boxes = new List<VisualElement>[to - from];
            for (int r = from; r < to; r++)
            {
                float gap = r < to - 1 ? 48f : 0f;
                var h = ctx.Text(heads, RoundName(ctx.Loc, r), UiContext.LabelSize, r == T.Round ? ctx.Colours.Text : ctx.Colours.TextDim, r == T.Round);
                h.style.flexGrow = 1; h.style.flexBasis = 0; h.style.marginRight = gap; Parts.Centre(h);
                var col = UiContext.Box(body, FlexDirection.Column);
                col.style.flexGrow = 1; col.style.flexBasis = 0; col.style.marginRight = gap; col.style.alignItems = Align.Stretch; col.style.justifyContent = Justify.SpaceAround;
                var known = T.InRound(r).ToList();
                int count = bracket ? T.ClubsIn(r) / 2 : known.Count;
                boxes[r - from] = new List<VisualElement>();
                for (int i = 0; i < count; i++) boxes[r - from].Add(Match(ctx, col, i < known.Count ? known[i] : null));
            }
            if (!bracket) return;
            body.generateVisualContent += m =>
            {
                var p = m.painter2D; p.strokeColor = ctx.Colours.TextDim; p.lineWidth = 2f;
                for (int r = 1; r < boxes.Length; r++)
                    for (int i = 0; i < boxes[r].Count; i++)
                        for (int k = 0; k < 2; k++)
                        {
                            Rect a = body.WorldToLocal(boxes[r - 1][2 * i + k].worldBound), b = body.WorldToLocal(boxes[r][i].worldBound);
                            bool right = b.center.x > a.center.x;                          // left in Arabic
                            float x0 = right ? a.xMax : a.xMin, x1 = right ? b.xMin : b.xMax, mid = (x0 + x1) * 0.5f;
                            p.BeginPath(); p.MoveTo(new Vector2(x0, a.center.y)); p.LineTo(new Vector2(mid, a.center.y));
                            p.LineTo(new Vector2(mid, b.center.y)); p.LineTo(new Vector2(x1, b.center.y)); p.Stroke();
                        }
            };
        }
    }
}
