using System;
using System.Collections.Generic;
using System.Linq;
using Hadaf.Localisation;
using Hadaf.Sim.Competition;
using Hadaf.Sim.Players;
using Hadaf.UI;
using UnityEngine.UIElements;

namespace Hadaf.Modes
{
    /// A new league: size, one or two matches between the same clubs, points for a win, the human's club, and how its
    /// matches are played.
    public sealed class LeagueSetupScreen : MenuScreen
    {
        static readonly int[] Sizes = { 4, 6, 8, 10, 12, 14, 16, 18, 20 };       // even, so nobody rests
        static readonly int[] Wins = { 3, 2 };
        readonly GameFlow _flow;
        readonly MatchRequest _set;
        public int Clubs { get; private set; } = 10;
        public bool Twice { get; private set; }
        public int WinPoints { get; private set; } = 3;
        public Club Human { get; private set; }

        public LeagueSetupScreen(GameFlow flow) { _flow = flow; Human = flow.Clubs.Home; _set = flow.Setup.With(flow.Clubs); }
        public override void StartButton() => Begin();
        void Begin()
        {
            ulong seed = (ulong)DateTime.UtcNow.Ticks;
            _flow.StartCompetition(new CompetitionRun(new League(CompetitionRun.Entry(Human.Id, Clubs, seed), Human.Id, seed, Twice, WinPoints), _set));
        }

        public override UiControl Build(UiContext ctx, VisualElement root)
        {
            var L = ctx.Loc;
            Parts.Centre(ctx.TextKey(root, "league.new", UiContext.Headline, ctx.Colours.Text, true));
            var list = UiContext.Box(root, FlexDirection.Column);
            list.style.width = 1000f; list.style.flexGrow = 1; list.style.alignSelf = Align.Center; list.style.alignItems = Align.Stretch; list.style.justifyContent = Justify.Center;
            UiOption Option(string key, IEnumerable<string> values, int index, Action<int> pick) => new UiOption(ctx, list, key, values.ToArray(), index, pick);

            var first = Option("cup.clubs", Sizes.Select(n => Parts.Number(ctx, n)), Array.IndexOf(Sizes, Clubs), i => Clubs = Sizes[i]);
            Option("league.legs", new[] { L.Get("league.legs.once"), L.Get("league.legs.twice") }, Twice ? 1 : 0, i => Twice = i == 1);
            Option("league.win", Wins.Select(n => Parts.Number(ctx, n)), Array.IndexOf(Wins, WinPoints), i => WinPoints = Wins[i]);
            var db = ClubMatch.Db.Clubs;
            Option("cup.your_club", db.Select(c => L.Get(c.NameKey)), db.IndexOf(Human), i => Human = db[i]);
            MatchSetupScreen.PlayRows(ctx, list, _set);
            var begin = new UiButton(ctx, list, "league.begin", Begin, true);
            begin.style.minHeight = 76f; begin.style.marginTop = 20f;
            new UiHintBar(ctx, root);
            return first;
        }
    }

    /// The running league: the table, and the matches of any round.
    public sealed class LeagueScreen : CompetitionScreen
    {
        League T => (League)C;
        int _round = -1;                                // the round on the matches page; -1: the one being played
        public LeagueScreen(GameFlow flow, CompetitionRun run) : base(flow, run) { }

        protected override string Keys => "league";
        protected override string[] Tabs { get; } = { "league.tab.table", "cup.tab.matches" };
        protected override int DefaultTab => 0;
        protected override MenuScreen NewSetup() => new LeagueSetupScreen(Flow);
        public override string RoundName(Localiser L, int round) => L.Format("league.round_of", ("n", round + 1), ("total", C.Rounds));

        protected override void View(UiContext ctx, VisualElement view, int tab)
        {
            // Built on both pages, so the focus does not slip to another button when the page changes.
            int shown = _round >= 0 ? _round : Math.Min(C.Round, C.Rounds - 1);
            var pick = new UiOption(ctx, view, "league.round", Enumerable.Range(1, C.Rounds).Select(n => Parts.Number(ctx, n)).ToArray(), shown, i => { _round = i; Host.Redraw(); });
            pick.style.width = 800f; pick.style.alignSelf = Align.Center;
            if (tab == 0) { pick.style.display = DisplayStyle.None; pick.SetEnabledState(false); Standings(ctx, view); }
            else Matches(ctx, view, shown);
        }

        /// One column up to ten clubs, two above that: twenty rows of large text do not fit on a screen.
        void Standings(UiContext ctx, VisualElement view)
        {
            var rows = T.Table();
            var body = UiContext.Box(view, FlexDirection.Row);
            body.style.flexGrow = 1; body.style.justifyContent = Justify.Center; body.style.alignItems = Align.Center;
            int half = rows.Count <= 10 ? rows.Count : (rows.Count + 1) / 2;
            for (int from = 0; from < rows.Count; from += half)
            {
                var box = Panel(ctx, body);
                if (half == rows.Count) box.style.width = 1100f;
                else { box.style.flexGrow = 1; box.style.flexBasis = 0; box.style.alignSelf = Align.Center; if (from == 0) box.style.marginRight = 24f; }
                Table(ctx, box, ctx.Loc.Get("league.club"), rows.Skip(from).Take(half), 1, from, true);
            }
        }

        void Matches(UiContext ctx, VisualElement view, int round)
        {
            var body = UiContext.Box(view, FlexDirection.Row);
            body.style.flexGrow = 1; body.style.justifyContent = Justify.Center; body.style.alignItems = Align.Stretch;
            var all = C.InRound(round).ToList();
            int half = (all.Count + 1) / 2;
            for (int k = 0; k < 2; k++)
            {
                var col = UiContext.Box(body, FlexDirection.Column);
                col.style.width = 700f; col.style.alignItems = Align.Stretch; col.style.justifyContent = Justify.Center;
                if (k == 0) col.style.marginRight = 48f;
                foreach (var f in all.Skip(k * half).Take(half)) Match(ctx, col, f).style.marginBottom = 16f;
            }
        }
    }
}
