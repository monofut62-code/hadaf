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
        void Draw() => _flow.StartTournament(new TournamentRun(Format, Clubs, Human.Id, _set, (ulong)DateTime.UtcNow.Ticks));

        public override UiControl Build(UiContext ctx, VisualElement root)
        {
            var L = ctx.Loc;
            Parts.Centre(ctx.TextKey(root, "cup.setup.title", UiContext.Headline, ctx.Colours.Text, true));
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
    public sealed class TournamentScreen : MenuScreen
    {
        readonly GameFlow _flow;
        readonly TournamentRun _run;
        Tournament T => _run.T;
        int _tab = -1;                                  // -1: the one that fits the stage of the tournament
        public TournamentScreen(GameFlow flow, TournamentRun run) { _flow = flow; _run = run; }

        public void Show(int tab) { _tab = tab; Host.Redraw(); }
        public override void StartButton() { if (T.Mine != null && !_run.Busy) Play(); }
        void Play() => _flow.StartMatch(_run.Next());
        void PlayRound() { _run.PlayOthers(); Host.Redraw(); }
        void New()
        {
            void Open() { Host.Show(new MainMenuScreen(_flow)); Host.Open(new TournamentSetupScreen(_flow)); }
            if (T.Over) Open(); else Host.Ask("cup.new.title", "cup.new.body", "cup.new", Open);
        }

        /// "Group stage, round 2", "Quarter-finals" and so on.
        public static string RoundName(Localiser L, Tournament t, int round) =>
            round < t.GroupRounds ? L.Format("cup.round.group", ("n", round + 1)) : t.ClubsIn(round) > 8 ? L.Format("cup.round.of", ("n", t.ClubsIn(round))) : L.Get("cup.round." + t.ClubsIn(round));

        public override UiControl Build(UiContext ctx, VisualElement root)
        {
            var L = ctx.Loc; int round = Math.Min(T.Round, T.Rounds - 1);
            string Name(string id) => L.Get(ClubMatch.Db.Find(id).NameKey);
            // Eight matches stand above each other in a cup of 16: with large text the heading gives them room.
            if (!T.Over) Parts.Centre(ctx.Text(root, RoundName(L, T, round), ctx.TextScale > 1.2f ? UiContext.Title : UiContext.Headline, ctx.Colours.Text, true));
            string status = T.Over ? L.Format(T.Champion == T.Human ? "cup.champion_you" : "cup.champion", ("club", Name(T.Champion)))
                : _run.Busy ? L.Format("cup.playing", ("n", _run.Finished), ("total", _run.Started))
                : T.Mine != null ? L.Format("menu.next_match", ("home", Name(T.Mine.Home)), ("away", Name(T.Mine.Away)))
                : T.HumanIn ? L.Get("cup.wait") : L.Get("cup.out");
            Parts.Centre(ctx.Text(root, status, T.Over ? ctx.TextScale > 1.2f ? UiContext.Title : UiContext.Headline : UiContext.LabelSize, T.Over ? ctx.Colours.Accent : ctx.Colours.TextDim, T.Over));

            int tab = _tab >= 0 ? _tab : T.Round < T.GroupRounds ? 0 : 2;
            if (T.Groups > 0) new TabBar(ctx, root, new[] { "cup.tab.tables", "cup.tab.matches", "cup.tab.bracket" }, tab, Show).style.alignSelf = Align.Center;
            else tab = 2;
            var view = UiContext.Box(root, FlexDirection.Column);
            view.style.flexGrow = 1; view.style.flexShrink = 1; view.style.flexBasis = 0; view.style.alignItems = Align.Stretch;
            if (tab == 0) Tables(ctx, view);
            else Columns(ctx, view, tab == 1 ? 0 : T.GroupRounds, tab == 1 ? T.GroupRounds : T.Rounds);

            var row = UiContext.Box(root, FlexDirection.Row);
            row.style.justifyContent = Justify.Center; row.style.marginTop = 16f; row.style.flexShrink = 0;
            UiButton first = null;
            if (!T.Over)
            {
                first = T.Mine != null ? new UiButton(ctx, row, "cup.play", Play, true) : new UiButton(ctx, row, "cup.play_round", PlayRound, true);
                first.style.marginRight = 28f;
                if (_run.Busy) first.SetEnabledState(false);
            }
            var fresh = new UiButton(ctx, row, "cup.new", New, T.Over);
            fresh.style.marginRight = 28f;
            if (_run.Busy) fresh.SetEnabledState(false);
            var back = new UiButton(ctx, row, "menu.main", Host.Back);
            new UiHintBar(ctx, root, true, T.Groups > 0);
            return _run.Busy ? back : first ?? fresh;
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
                    GroupTable(ctx, box, k);
                }
            }
        }

        static readonly (string key, float width)[] Cells =
            { ("table.played", 50f), ("table.won", 44f), ("table.drawn", 44f), ("table.lost", 44f), ("table.difference", 62f), ("table.points", 66f) };

        void GroupTable(UiContext ctx, VisualElement box, int g)
        {
            VisualElement Row(string name, Color ink, bool bold, Color? mark, string[] cells, Color cellInk)
            {
                var row = UiContext.Box(box, FlexDirection.Row, 4f);
                var bar = UiContext.Box(row, FlexDirection.Row);                        // the two that go through
                bar.style.width = 6f; bar.style.alignSelf = Align.Stretch; bar.style.marginRight = 12f; bar.style.flexShrink = 0;
                if (mark.HasValue) bar.style.backgroundColor = mark.Value;
                var n = ctx.Text(row, name, UiContext.Body, ink, bold);
                n.style.flexGrow = 1; n.style.flexShrink = 1; n.style.flexBasis = 0; n.style.whiteSpace = WhiteSpace.Normal;
                for (int i = 0; i < Cells.Length; i++)
                {
                    var c = ctx.Text(row, cells[i], UiContext.Body, cellInk, i == Cells.Length - 1);
                    c.style.width = Cells[i].width * ctx.TextScale; c.style.flexShrink = 0; c.style.unityTextAlign = TextAnchor.MiddleCenter;
                }
                return row;
            }
            Row(ctx.Loc.Get("cup.group." + (g + 1)), ctx.Colours.Text, true, null, Cells.Select(c => ctx.Loc.Get(c.key)).ToArray(), ctx.Colours.TextDim).style.marginBottom = 10f;
            int place = 0;
            foreach (var r in T.Table(g))
            {
                bool me = r.Club == T.Human;
                // The sign stays before the number in both directions.
                string diff = "⁦" + (r.Difference > 0 ? "+" : r.Difference < 0 ? "-" : "") + Digits.Apply(Math.Abs(r.Difference).ToString(), ctx.Loc.Numerals) + "⁩";
                Row(ctx.Loc.Get(ClubMatch.Db.Find(r.Club).NameKey), me ? ctx.Colours.Accent : ctx.Colours.Text, me, place++ < 2 ? ctx.Colours.Accent : (Color?)null,
                    new[] { r.Played, r.Won, r.Drawn, r.Lost }.Select(n => Parts.Number(ctx, n)).Append(diff).Append(Parts.Number(ctx, r.Points)).ToArray(), ctx.Colours.Text);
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
                var h = ctx.Text(heads, RoundName(ctx.Loc, T, r), UiContext.LabelSize, r == T.Round ? ctx.Colours.Text : ctx.Colours.TextDim, r == T.Round);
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

        static VisualElement Panel(UiContext ctx, VisualElement parent)
        {
            var box = UiContext.Box(parent, FlexDirection.Column);
            var s = box.style;
            s.backgroundColor = ctx.Colours.Panel; s.alignItems = Align.Stretch; s.flexShrink = 0;
            s.paddingLeft = s.paddingRight = 16f; s.paddingTop = s.paddingBottom = 12f;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = UiContext.Radius;
            return box;
        }

        /// Two lines, a club and its goals on each; penalties in brackets. Null: the clubs are not known yet.
        VisualElement Match(UiContext ctx, VisualElement parent, Fixture f)
        {
            var box = Panel(ctx, parent);
            box.style.paddingTop = box.style.paddingBottom = ctx.TextScale > 1.2f ? 0f : 4f;
            for (int side = 0; side < 2; side++)
            {
                var row = UiContext.Box(box, FlexDirection.Row);
                string id = f == null ? null : side == 0 ? f.Home : f.Away;
                bool won = f != null && f.Winner == id, lost = f != null && f.Winner != null && !won, me = id == T.Human && id != null;
                var ink = me ? ctx.Colours.Accent : id == null || lost ? ctx.Colours.TextDim : ctx.Colours.Text;
                var n = ctx.Text(row, id == null ? "–" : ctx.Loc.Get(ClubMatch.Db.Find(id).NameKey), UiContext.Body, ink, won);
                n.style.flexGrow = 1; n.style.flexShrink = 1; n.style.flexBasis = 0;
                if (f == null || !f.Played) continue;
                var s = f.Score;
                if (s.Shootout)
                    ctx.Text(row, "⁦(" + Digits.Apply((side == 0 ? s.HomePenalties : s.AwayPenalties).ToString(), ctx.Loc.Numerals) + ")⁩", UiContext.Body, ctx.Colours.TextDim).style.marginRight = 10f;
                ctx.Text(row, Parts.Number(ctx, side == 0 ? s.Home : s.Away), UiContext.Body, ink, true);
            }
            return box;
        }
    }
}
