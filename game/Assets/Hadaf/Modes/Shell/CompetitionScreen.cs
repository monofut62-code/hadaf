using System;
using System.Collections.Generic;
using System.Linq;
using Hadaf.Localisation;
using Hadaf.Sim.Competition;
using Hadaf.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.Modes
{
    /// The running tournament or league: what happens next at the top, the views in the middle (tabs when there are
    /// several), and the actions at the bottom.
    public abstract class CompetitionScreen : MenuScreen
    {
        protected readonly GameFlow Flow;
        public readonly CompetitionRun Run;
        protected Contest C => Run.C;
        int _tab = -1;                                  // -1: the one that fits the stage of the competition

        protected CompetitionScreen(GameFlow flow, CompetitionRun run) { Flow = flow; Run = run; }

        protected abstract string[] Tabs { get; }
        protected abstract int DefaultTab { get; }
        /// Start of the strings that name it: "cup" or "league".
        protected abstract string Keys { get; }
        protected abstract MenuScreen NewSetup();
        public abstract string RoundName(Localiser L, int round);
        protected abstract void View(UiContext ctx, VisualElement view, int tab);

        public void Show(int tab) { _tab = tab; Host.Redraw(); }
        public override void StartButton() { if (C.Mine != null && !Run.Busy) Play(); }
        void Play() => Flow.StartMatch(Run.Next());
        void PlayRound() { Run.PlayRound(); Host.Redraw(); }
        void New()
        {
            void Open() { Host.Show(new MainMenuScreen(Flow)); Host.Open(NewSetup()); }
            if (C.Over) Open(); else Host.Ask(Keys + ".new.title", Keys + ".new.body", Keys + ".new", Open);
        }

        protected static string ClubName(UiContext ctx, string id) => ctx.Loc.Get(ClubMatch.Db.Find(id).NameKey);

        public override UiControl Build(UiContext ctx, VisualElement root)
        {
            var L = ctx.Loc; bool large = ctx.TextScale > 1.2f;
            // Eight matches stand above each other in a cup of 16: with large text the heading gives them room.
            if (!C.Over) Parts.Centre(ctx.Text(root, RoundName(L, C.Round), large ? UiContext.Title : UiContext.Headline, ctx.Colours.Text, true));
            string status = C.Over ? L.Format(Keys + (C.Champion == C.Human ? ".champion_you" : ".champion"), ("club", ClubName(ctx, C.Champion)))
                : Run.Busy ? L.Format("cup.playing", ("n", Run.Finished), ("total", Run.Started))
                : C.Mine != null ? L.Format("menu.next_match", ("home", ClubName(ctx, C.Mine.Home)), ("away", ClubName(ctx, C.Mine.Away)))
                : C.HumanIn ? L.Get("cup.wait") : L.Get("cup.out");
            Parts.Centre(ctx.Text(root, status, C.Over ? large ? UiContext.Title : UiContext.Headline : UiContext.LabelSize, C.Over ? ctx.Colours.Accent : ctx.Colours.TextDim, C.Over));

            int tab = _tab >= 0 ? _tab : DefaultTab;
            if (Tabs.Length > 0) new TabBar(ctx, root, Tabs, tab, Show).style.alignSelf = Align.Center;
            var view = UiContext.Box(root, FlexDirection.Column);
            view.style.flexGrow = 1; view.style.flexShrink = 1; view.style.flexBasis = 0; view.style.alignItems = Align.Stretch;
            View(ctx, view, tab);

            var row = UiContext.Box(root, FlexDirection.Row);
            row.style.justifyContent = Justify.Center; row.style.marginTop = 16f; row.style.flexShrink = 0;
            UiButton Button(string key, Action action, bool primary, bool on = true)
            {
                var b = new UiButton(ctx, row, key, action, primary);
                b.style.marginRight = 28f;
                if (!on) b.SetEnabledState(false);
                return b;
            }
            UiButton first = null;
            if (!C.Over && C.Mine != null)
            {
                first = Button("cup.play", Play, true, !Run.Busy);
                Button("cup.sim", () => Host.Ask("cup.sim.title", "cup.sim.body", "cup.sim", PlayRound), false, !Run.Busy);
            }
            else if (!C.Over) first = Button("cup.play_round", PlayRound, true, !Run.Busy);
            var fresh = Button(Keys + ".new", New, C.Over, !Run.Busy);
            var back = new UiButton(ctx, row, "menu.main", Host.Back);
            new UiHintBar(ctx, root, true, Tabs.Length > 0);
            return Run.Busy ? back : first ?? fresh;
        }

        // ---- parts of the views

        protected static VisualElement Panel(UiContext ctx, VisualElement parent)
        {
            var box = UiContext.Box(parent, FlexDirection.Column);
            var s = box.style;
            s.backgroundColor = ctx.Colours.Panel; s.alignItems = Align.Stretch; s.flexShrink = 0;
            s.paddingLeft = s.paddingRight = 16f; s.paddingTop = s.paddingBottom = 12f;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = UiContext.Radius;
            return box;
        }

        static readonly (string key, float width)[] Cells =
            { ("table.played", 50f), ("table.won", 44f), ("table.drawn", 44f), ("table.lost", 44f), ("table.difference", 62f), ("table.points", 66f) };

        /// A table, or a part of one: `from` is the place of its first row. The first `marked` places of the whole
        /// table carry a bar at the reading start.
        protected void Table(UiContext ctx, VisualElement box, string title, IEnumerable<TableRow> rows, int marked, int from = 0, bool places = false)
        {
            void Row(int place, string name, Color ink, bool bold, bool mark, string[] cells, Color cellInk, float gap)
            {
                var row = UiContext.Box(box, FlexDirection.Row, gap);
                var bar = UiContext.Box(row, FlexDirection.Row);
                bar.style.width = 6f; bar.style.alignSelf = Align.Stretch; bar.style.marginRight = 12f; bar.style.flexShrink = 0;
                if (mark) bar.style.backgroundColor = ctx.Colours.Accent;
                if (places)
                {
                    var p = ctx.Text(row, place < 0 ? "" : Parts.Number(ctx, place + 1), UiContext.Body, ctx.Colours.TextDim);
                    p.style.width = 38f * ctx.TextScale; p.style.flexShrink = 0;
                }
                var n = ctx.Text(row, name, UiContext.Body, ink, bold);
                n.style.flexGrow = 1; n.style.flexShrink = 1; n.style.flexBasis = 0; n.style.whiteSpace = WhiteSpace.Normal;
                for (int i = 0; i < Cells.Length; i++)
                {
                    var c = ctx.Text(row, cells[i], UiContext.Body, cellInk, i == Cells.Length - 1);
                    c.style.width = Cells[i].width * ctx.TextScale; c.style.flexShrink = 0; c.style.unityTextAlign = TextAnchor.MiddleCenter;
                }
            }
            Row(-1, title, ctx.Colours.Text, true, false, Cells.Select(c => ctx.Loc.Get(c.key)).ToArray(), ctx.Colours.TextDim, 10f);
            int at = from;
            foreach (var r in rows)
            {
                bool me = r.Club == C.Human;
                // The sign stays before the number in both directions.
                string diff = "⁦" + (r.Difference > 0 ? "+" : r.Difference < 0 ? "-" : "") + Digits.Apply(Math.Abs(r.Difference).ToString(), ctx.Loc.Numerals) + "⁩";
                Row(at, ClubName(ctx, r.Club), me ? ctx.Colours.Accent : ctx.Colours.Text, me, at < marked,
                    new[] { r.Played, r.Won, r.Drawn, r.Lost }.Select(n => Parts.Number(ctx, n)).Append(diff).Append(Parts.Number(ctx, r.Points)).ToArray(), ctx.Colours.Text, 4f);
                at++;
            }
        }

        /// Two lines, a club and its goals on each; penalties in brackets. Null: the clubs are not known yet.
        protected VisualElement Match(UiContext ctx, VisualElement parent, Fixture f)
        {
            var box = Panel(ctx, parent);
            box.style.paddingTop = box.style.paddingBottom = ctx.TextScale > 1.2f ? 0f : 4f;
            for (int side = 0; side < 2; side++)
            {
                var row = UiContext.Box(box, FlexDirection.Row);
                string id = f == null ? null : side == 0 ? f.Home : f.Away;
                bool won = f != null && f.Winner == id, lost = f != null && f.Winner != null && !won, me = id == C.Human && id != null;
                var ink = me ? ctx.Colours.Accent : id == null || lost ? ctx.Colours.TextDim : ctx.Colours.Text;
                var n = ctx.Text(row, id == null ? "–" : ClubName(ctx, id), UiContext.Body, ink, won);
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
