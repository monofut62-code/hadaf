using System.Collections.Generic;
using System.Linq;
using Hadaf.Localisation;
using Hadaf.Sim.Competition;
using Hadaf.Sim.Diagnostics;
using Hadaf.Sim.Events;
using Hadaf.Sim.Players;
using Hadaf.Sim.Training;
using Hadaf.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.Modes
{
    /// Parts shared by the screens below.
    static class Parts
    {
        /// Faint pitch markings behind the title and loading screens: our own line art, no image needed.
        public static void Backdrop(UiContext ctx, VisualElement root)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute; e.style.left = e.style.right = e.style.top = e.style.bottom = 0f;
            e.generateVisualContent += m =>
            {
                float w = e.layout.width, h = e.layout.height;
                if (w < 1f) return;
                var p = m.painter2D; var c = new Vector2(w * 0.5f, h * 0.5f); float r = h * 0.3f;
                p.strokeColor = ctx.Colours.PanelFocus; p.lineWidth = 4f;
                p.BeginPath(); p.Arc(c, r, 0f, 360f); p.Stroke();
                // The halfway line stops at the circle: the text stands inside it.
                p.BeginPath(); p.MoveTo(new Vector2(c.x, 0f)); p.LineTo(new Vector2(c.x, c.y - r)); p.Stroke();
                p.BeginPath(); p.MoveTo(new Vector2(c.x, c.y + r)); p.LineTo(new Vector2(c.x, h)); p.Stroke();
                // Penalty areas and arcs at both ends, to the pitch's own proportions (metres to pixels by the circle: 9.15 m).
                float u = r / 9.15f;
                for (int s = -1; s <= 1; s += 2)
                {
                    float gx = s < 0 ? 0f : w, d = -s;
                    p.BeginPath(); p.MoveTo(new Vector2(gx, c.y - 20.16f * u * 0.6f)); p.LineTo(new Vector2(gx + d * 5.5f * u, c.y - 20.16f * u * 0.6f));
                    p.LineTo(new Vector2(gx + d * 5.5f * u, c.y + 20.16f * u * 0.6f)); p.LineTo(new Vector2(gx, c.y + 20.16f * u * 0.6f)); p.Stroke();
                }
            };
            root.Add(e);
        }

        /// The kick-off spot, circle and halfway line in the upper part of the Kick-Off tile, clear of its text.
        public static void KickOffArt(UiContext ctx, VisualElement tile)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute; e.style.left = e.style.right = e.style.top = e.style.bottom = 0f;
            e.generateVisualContent += m =>
            {
                float w = e.layout.width, h = e.layout.height;
                if (w < 1f) return;
                var p = m.painter2D; var c = new Vector2(w * 0.5f, h * 0.4f); float r = h * 0.24f;
                var ink = ctx.Colours.Bg; ink.a = 0.22f;
                p.strokeColor = ink; p.fillColor = ink; p.lineWidth = 6f;
                p.BeginPath(); p.Arc(c, r, 0f, 360f); p.Stroke();
                p.BeginPath(); p.MoveTo(new Vector2(40f, c.y)); p.LineTo(new Vector2(c.x - 22f, c.y)); p.Stroke();
                p.BeginPath(); p.MoveTo(new Vector2(c.x + 22f, c.y)); p.LineTo(new Vector2(w - 40f, c.y)); p.Stroke();
                p.BeginPath(); p.Arc(c, 14f, 0f, 360f); p.Fill();
            };
            tile.Insert(0, e);
        }

        public static void Centre(Label l) { l.style.unityTextAlign = TextAnchor.MiddleCenter; l.style.whiteSpace = WhiteSpace.Normal; }

        /// "Home 2–1 Away" across the screen, home at the reading start.
        public static void Scoreline(UiContext ctx, VisualElement parent, MatchTeams teams, MatchReport r, int size, MatchScore score = default, bool shootoutOnly = false)
        {
            var row = UiContext.Box(parent, FlexDirection.Row);
            row.style.justifyContent = Justify.Center;
            Label Name(string key, TextAnchor a)
            {
                var l = ctx.TextKey(row, key, size, ctx.Colours.Text, true);
                l.style.flexGrow = 1; l.style.flexBasis = 0; l.style.unityTextAlign = a; l.style.whiteSpace = WhiteSpace.Normal;
                return l;
            }
            Name(teams.HomeClubKey, TextAnchor.MiddleRight);
            // Two labels, not one text: in Arabic the home score must stay beside the home club (B-012).
            Label Goals(int n)
            {
                var l = ctx.Text(row, Number(ctx, n), ctx.TextScale > 1.2f ? size + 8 : size + 24, ctx.Colours.Accent, true);
                l.style.marginLeft = l.style.marginRight = 20f; l.style.unityTextAlign = TextAnchor.MiddleCenter;
                return l;
            }
            // Penalties stand in brackets on the inner side of each score.
            void Kicks(int n) { if (score.Shootout) ctx.Text(row, "\u2066(" + Digits.Apply(n.ToString(), ctx.Loc.Numerals) + ")\u2069", size, ctx.Colours.Text); }
            if (shootoutOnly) { Goals(score.HomePenalties); ctx.Text(row, "–", size, ctx.Colours.TextDim); Goals(score.AwayPenalties); Name(teams.AwayClubKey, TextAnchor.MiddleLeft); return; }
            Goals(r.Home.Goals).style.marginLeft = 40f;
            Kicks(score.HomePenalties);
            var dash = ctx.Text(row, "–", size, ctx.Colours.TextDim);
            if (score.Shootout) dash.style.marginLeft = dash.style.marginRight = 16f;
            Kicks(score.AwayPenalties);
            Goals(r.Away.Goals).style.marginRight = 40f;
            Name(teams.AwayClubKey, TextAnchor.MiddleLeft);
        }

        /// Every kick of a shootout, a column for each team in the order they were taken, five to a row.
        public static void Kicks(UiContext ctx, VisualElement parent, PenaltyShootout pk)
        {
            var row = UiContext.Box(parent, FlexDirection.Row);
            row.style.marginTop = 48f; row.style.alignItems = Align.FlexStart; row.style.justifyContent = Justify.Center;
            foreach (var side in new[] { TeamSide.Home, TeamSide.Away })
            {
                var col = UiContext.Box(row, FlexDirection.Column);
                if (side == TeamSide.Home) col.style.marginRight = 140f;
                var kicks = pk.Of(side).ToList();
                for (int from = 0; from == 0 || from < kicks.Count; from += 5)
                {
                    var r = new KickRow(ctx.Colours.Accent, ctx.Colours.Warn, ctx.Colours.TextDim);
                    r.style.marginBottom = 10f;
                    r.Set(kicks, from, false);
                    col.Add(r);
                }
            }
        }

        public static string Number(UiContext ctx, int n) => Bidi.Isolate(Digits.Apply(n.ToString(System.Globalization.CultureInfo.InvariantCulture), ctx.Loc.Numerals));

        /// The scorers of each team under its name, in order.
        public static void Scorers(UiContext ctx, VisualElement parent, MatchTeams teams, MatchReport r, float gap)
        {
            var row = UiContext.Box(parent, FlexDirection.Row, gap);
            row.style.alignItems = Align.FlexStart;
            foreach (var side in new[] { TeamSide.Home, TeamSide.Away })
            {
                // One entry for each scorer, with all of that player's minutes.
                var names = new List<string>();
                foreach (var g in r.Goals.Where(x => x.Side == side).GroupBy(x => (x.ScorerId, x.OwnGoal)))
                {
                    string name = g.Key.ScorerId >= 0 ? ctx.Loc.Get(teams.Players[g.Key.ScorerId].NameKey) : "";
                    string minutes = string.Join(ctx.Loc.Get("ui.list_separator"), g.Select(x => ctx.Loc.Format("stats.minute", ("n", x.Minute))));
                    names.Add(g.Key.OwnGoal ? ctx.Loc.Format("stats.own_goal", ("name", name), ("minutes", minutes)) : Bidi.Isolate(name) + "\u00a0" + Bidi.Isolate(minutes));
                }
                var l = ctx.Text(row, string.Join("  ·  ", names), UiContext.Body, ctx.Colours.TextDim);
                l.style.flexGrow = 1; l.style.flexBasis = 0; l.style.whiteSpace = WhiteSpace.Normal;
                l.style.unityTextAlign = side == TeamSide.Home ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                if (side == TeamSide.Home) l.style.marginRight = 90f; else l.style.marginLeft = 90f;
            }
        }

        /// Mirrored comparison bars: each grows from the middle towards its own team's side.
        public static void Stats(UiContext ctx, VisualElement parent, MatchReport r)
        {
            var h = r.Home; var a = r.Away;
            // Twelve rows must fit under a long scorer list: with large text the figures take the size of the names.
            int size = ctx.TextScale > 1.2f ? UiContext.Body : UiContext.LabelSize;
            void Row(string key, int hv, int av, bool percent = false)
            {
                var row = UiContext.Box(parent, FlexDirection.Row);
                row.style.flexGrow = 1; row.style.flexShrink = 1; row.style.minHeight = 34f; row.style.maxHeight = 56f;
                string Val(int v) => percent ? ctx.Loc.Format("ui.percent", ("n", v)) : Number(ctx, v);
                void Value(int v, int other, TextAnchor align)
                {
                    var l = ctx.Text(row, Val(v), size, v >= other ? ctx.Colours.Text : ctx.Colours.TextDim, true);
                    l.style.width = 84f * ctx.TextScale; l.style.unityTextAlign = align;
                }
                void Bar(int v, bool home)
                {
                    var track = UiContext.Box(row, FlexDirection.Row);
                    track.style.flexGrow = 1; track.style.flexBasis = 0; track.style.height = 10f; track.style.backgroundColor = ctx.Colours.Panel;
                    track.style.justifyContent = home ? Justify.FlexEnd : Justify.FlexStart;
                    var fill = UiContext.Box(track, FlexDirection.Row);
                    fill.style.height = 10f; fill.style.width = new Length(hv + av == 0 ? 0f : 100f * v / (hv + av), LengthUnit.Percent);
                    fill.style.backgroundColor = home ? ctx.Colours.Accent : ctx.Colours.Warn;
                }
                Value(hv, av, TextAnchor.MiddleLeft);
                Bar(hv, true);
                var name = ctx.TextKey(row, key, UiContext.Body, ctx.Colours.TextDim);
                name.style.width = 230f * ctx.TextScale; name.style.unityTextAlign = TextAnchor.MiddleCenter; name.style.flexShrink = 0;
                Bar(av, false);
                Value(av, hv, TextAnchor.MiddleRight);
            }
            Row("stats.possession", r.HomePossession, 100 - r.HomePossession, true);
            Row("stats.shots", h.Shots, a.Shots);
            Row("stats.on_target", h.OnTarget, a.OnTarget);
            Row("stats.saves", h.Saves, a.Saves);
            Row("stats.passes", h.Passes, a.Passes);
            Row("stats.pass_accuracy", h.PassAccuracy, a.PassAccuracy, true);
            Row("stats.tackles", h.TacklesWon, a.TacklesWon);
            Row("stats.corners", h.Corners, a.Corners);
            Row("stats.fouls", h.Fouls, a.Fouls);
            Row("stats.offsides", h.Offsides, a.Offsides);
            Row("stats.yellows", h.Yellows, a.Yellows);
            Row("stats.reds", h.Reds, a.Reds);
        }
    }

    public sealed class TitleScreen : MenuScreen
    {
        public override UiControl Build(UiContext ctx, VisualElement root)
        {
            Parts.Backdrop(ctx, root);
            var box = UiContext.Box(root, FlexDirection.Column);
            box.style.flexGrow = 1; box.style.justifyContent = Justify.Center;
            Parts.Centre(ctx.TextKey(box, "app.title", 150, ctx.Colours.Accent, true));
            var press = ctx.TextKey(box, "title.press", UiContext.Title, ctx.Colours.Text);
            press.style.marginTop = 24f; Parts.Centre(press);
            // A click anywhere counts as a press too.
            var click = new VisualElement();
            click.style.position = Position.Absolute; click.style.left = click.style.right = click.style.top = click.style.bottom = 0f;
            click.RegisterCallback<PointerDownEvent>(_ => GameFlow.Instance.ToMainMenu());
            root.Add(click);
            return null;
        }
        public override void Cancel() { }
        public override void StartButton() => GameFlow.Instance.ToMainMenu();
        public override void AnyButton() => GameFlow.Instance.ToMainMenu();
    }

    public sealed class MainMenuScreen : MenuScreen
    {
        readonly GameFlow _flow;
        readonly System.Collections.Generic.List<(string key, string what)> _notices = GameSaves.TakeNotices();
        public MainMenuScreen(GameFlow flow) { _flow = flow; }

        public override void Cancel() => Host.Ask("menu.quit.title", _flow.InCompetition ? "cup.quit.body" : "menu.quit.body", "menu.quit", _flow.QuitGame);

        public override UiControl Build(UiContext ctx, VisualElement root)
        {
            var L = ctx.Loc;
            var top = UiContext.Box(root, FlexDirection.Row, 24f);
            top.style.justifyContent = Justify.SpaceBetween;
            ctx.TextKey(top, "app.title", UiContext.Display, ctx.Colours.Accent, true);
            var end = UiContext.Box(top, FlexDirection.Row);
            new UiButton(ctx, end, "credits.title", () => Host.Open(new CreditsScreen())).style.marginRight = 20f;
            new UiButton(ctx, end, "settings.language.toggle", Host.ToggleLocale);

            foreach (var n in _notices)
            {
                var l = ctx.Text(root, GameSaves.Text(L, n), UiContext.LabelSize, ctx.Colours.Warn);
                l.style.whiteSpace = WhiteSpace.Normal; l.style.marginBottom = 18f;
            }
            var body = UiContext.Box(root, FlexDirection.Row);
            body.style.flexGrow = 1; body.style.alignItems = Align.Stretch;
            var play = new UiTile(ctx, body, "menu.kickoff", L.Format("menu.next_match", ("home", L.Get(_flow.Clubs.Home.NameKey)), ("away", L.Get(_flow.Clubs.Away.NameKey))),
                                  () => Host.Open(new TeamSelectScreen(_flow)), true);
            play.style.flexGrow = ctx.TextScale > 1.2f ? 0.85f : 1.1f; play.style.flexBasis = 0; play.style.marginRight = 28f;
            Parts.KickOffArt(ctx, play);

            var grid = UiContext.Box(body, FlexDirection.Column);
            grid.style.flexGrow = 1; grid.style.flexBasis = 0; grid.style.alignItems = Align.Stretch;
            VisualElement Row(bool last = false)
            {
                var r = UiContext.Box(grid, FlexDirection.Row, last ? 0f : 28f);
                r.style.flexGrow = 1; r.style.flexBasis = 0; r.style.alignItems = Align.Stretch;
                return r;
            }
            void Tile(VisualElement row, string key, string sub, System.Action action, bool first)
            {
                var t = new UiTile(ctx, row, key, sub, action);
                t.style.flexGrow = 1; t.style.flexBasis = 0;
                if (first) t.style.marginRight = 28f;
            }
            string Stage(CompetitionRun run, string none) => run == null || run.C.Over ? L.Get(none) : _flow.ScreenOf(run).RoundName(L, run.C.Round);
            System.Action To(CompetitionRun run, System.Func<MenuScreen> setup) => () => Host.Open(run == null ? setup() : _flow.ScreenOf(run));
            var r1 = Row(); Tile(r1, "menu.tournament", Stage(_flow.Cup, "menu.tournament.sub"), To(_flow.Cup, () => new TournamentSetupScreen(_flow)), true);
            Tile(r1, "menu.league", Stage(_flow.League, "menu.league.sub"), To(_flow.League, () => new LeagueSetupScreen(_flow)), false);
            var r2 = Row(); Tile(r2, "menu.penalties", L.Get("menu.penalties.sub"), () => Host.Open(new TeamSelectScreen(_flow, true)), true); Tile(r2, "menu.training", L.Get("menu.training.sub"), () => Host.Open(new TrainingScreen(_flow)), false);
            var r3 = Row(true); Tile(r3, "menu.settings", L.Get("menu.settings.sub"), () => Host.Open(new SettingsScreen(false)), true); Tile(r3, "menu.quit", null, Cancel, false);

            var last = _flow.LastResult;
            if (last != null)
            {
                var strip = UiContext.Box(root, FlexDirection.Row);
                strip.style.marginTop = 28f; strip.style.paddingLeft = strip.style.paddingRight = 28f; strip.style.paddingTop = strip.style.paddingBottom = 12f;
                strip.style.backgroundColor = ctx.Colours.Panel;
                ctx.TextKey(strip, "menu.last_match", UiContext.LabelSize, ctx.Colours.TextDim).style.marginRight = 28f;
                ctx.TextKey(strip, last.Teams.HomeClubKey, UiContext.LabelSize, ctx.Colours.Text, true);
                var (hg, ag) = last.Request.Shootout ? (last.Score.HomePenalties, last.Score.AwayPenalties) : (last.Report.Home.Goals, last.Report.Away.Goals);
                ctx.Text(strip, Parts.Number(ctx, hg), UiContext.LabelSize, ctx.Colours.Accent, true).style.marginLeft = 16f;
                var dash = ctx.Text(strip, "–", UiContext.LabelSize, ctx.Colours.TextDim); dash.style.marginLeft = dash.style.marginRight = 8f;
                ctx.Text(strip, Parts.Number(ctx, ag), UiContext.LabelSize, ctx.Colours.Accent, true).style.marginRight = 16f;
                ctx.TextKey(strip, last.Teams.AwayClubKey, UiContext.LabelSize, ctx.Colours.Text, true);
            }
            new UiHintBar(ctx, root);
            return play;
        }
    }

    public sealed class LoadingScreen : MenuScreen
    {
        readonly MatchTeams _teams; readonly DrillKind? _drill;
        public LoadingScreen(MatchRequest rq) { _teams = rq.LoadTeams(); _drill = rq.Drill; }
        public override void Cancel() { }
        public override UiControl Build(UiContext ctx, VisualElement root)
        {
            Parts.Backdrop(ctx, root);
            var box = UiContext.Box(root, FlexDirection.Column);
            box.style.flexGrow = 1; box.style.justifyContent = Justify.Center; box.style.alignItems = Align.Stretch;
            foreach (var key in _drill.HasValue ? new[] { "menu.training", TrainingText.Name(_drill.Value) } : new[] { _teams.HomeClubKey, _teams.AwayClubKey })
            {
                var l = ctx.TextKey(box, key, UiContext.Display, ctx.Colours.Text, true);
                Parts.Centre(l); l.style.marginBottom = 24f;
            }
            var wait = ctx.TextKey(box, "loading.title", UiContext.LabelSize, ctx.Colours.TextDim);
            Parts.Centre(wait); wait.style.marginTop = 24f;
            return null;
        }
    }

    public sealed class PauseScreen : MenuScreen
    {
        readonly GameFlow _flow; readonly MatchTeams _teams; readonly MatchReport _report;
        public PauseScreen(GameFlow flow, MatchTeams teams, MatchReport report) { _flow = flow; _teams = teams; _report = report; }
        public override bool OverMatch => true;
        public override void Cancel() => _flow.ResumeMatch();
        public override void StartButton() => _flow.ResumeMatch();

        public override UiControl Build(UiContext ctx, VisualElement root)
        {
            ctx.TextKey(root, "pause.title", UiContext.Headline, ctx.Colours.Text, true).style.marginBottom = 24f;
            var body = UiContext.Box(root, FlexDirection.Row);
            body.style.flexGrow = 1; body.style.alignItems = Align.Stretch;
            var menu = UiContext.Box(body, FlexDirection.Column);
            menu.style.width = 480f; menu.style.marginRight = 72f; menu.style.alignItems = Align.Stretch; menu.style.flexShrink = 0;
            UiButton Item(string key, System.Action a, bool primary = false)
            {
                var b = new UiButton(ctx, menu, key, a, primary);
                b.style.minHeight = 76f; b.style.marginBottom = 20f;
                return b;
            }
            var resume = Item("pause.resume", _flow.ResumeMatch, true);
            var drill = _flow.Match ? _flow.Match.Drill : null;          // nothing is lost by leaving a drill: it does not ask
            if (drill != null) Item("training.restart", _flow.Restart);
            else Item("pause.restart", () => Host.Ask("pause.restart.title", "pause.restart.body", "pause.restart", _flow.Restart));
            Item("menu.settings", () => Host.Open(new SettingsScreen(true)));
            Item("settings.language.toggle", Host.ToggleLocale);
            bool cup = GameFlow.Request?.Fixture != null;
            if (drill != null) Item("training.leave", _flow.QuitToMenu);
            else Item("pause.leave", () => Host.Ask("pause.leave.title", cup ? "cup.leave.body" : "pause.leave.body", "pause.leave", _flow.QuitToMenu));

            var side = UiContext.Box(body, FlexDirection.Column);
            side.style.flexGrow = 1; side.style.flexBasis = 0; side.style.alignItems = Align.Stretch;
            if (drill != null)
            {
                side.style.justifyContent = Justify.Center;
                Parts.Centre(ctx.TextKey(side, TrainingText.Name(drill.Kind), UiContext.Title, ctx.Colours.Text, true));
                Parts.Centre(ctx.Text(side, ctx.Loc.Format("training.points", ("n", drill.Score)), UiContext.Headline, ctx.Colours.Accent, true));
                var medals = new MedalRow(ctx, side, drill.Kind, drill.Score, 44f); medals.style.alignSelf = Align.Center; medals.style.marginTop = 20f;
                var how = ctx.Text(side, TrainingText.How(ctx.Loc, drill.Kind), UiContext.LabelSize, ctx.Colours.TextDim); Parts.Centre(how); how.style.marginTop = 36f;
                new UiHintBar(ctx, root);
                return resume;
            }
            var pk = _flow.Match ? _flow.Match.Sim.Penalties : null;
            var score = pk == null ? default : new MatchScore { HomePenalties = pk.Goals(TeamSide.Home), AwayPenalties = pk.Goals(TeamSide.Away) };
            if (pk != null) Parts.Centre(ctx.TextKey(side, "hud.shootout", UiContext.LabelSize, ctx.Colours.TextDim));
            bool only = GameFlow.Request != null && GameFlow.Request.Shootout;
            Parts.Scoreline(ctx, side, _teams, _report, UiContext.Title, score, only);
            if (only) Parts.Kicks(ctx, side, pk);
            else { Parts.Scorers(ctx, side, _teams, _report, 16f); Parts.Stats(ctx, side, _report); }
            new UiHintBar(ctx, root);
            return resume;
        }
    }

    public sealed class ResultsScreen : MenuScreen
    {
        readonly GameFlow _flow; readonly MatchResult _res;
        public ResultsScreen(GameFlow flow, MatchResult res) { _flow = flow; _res = res; }
        public override bool OverMatch => true;
        public override void Cancel() => _flow.QuitToMenu();

        public override UiControl Build(UiContext ctx, VisualElement root)
        {
            var s = _res.Score; var L = ctx.Loc;
            string how = L.Get(s.ExtraTime ? "result.extra_time" : "hud.full_time");
            if (s.Shootout) how = (_res.Request.Shootout ? "" : how + "  ·  ") + L.Format("result.on_penalties", ("club", L.Get(s.HomePenalties > s.AwayPenalties ? _res.Teams.HomeClubKey : _res.Teams.AwayClubKey)));
            Parts.Centre(ctx.Text(root, how, UiContext.Title, ctx.Colours.TextDim));
            bool only = _res.Request.Shootout;
            Parts.Scoreline(ctx, root, _res.Teams, _res.Report, UiContext.Headline, s, only);
            if (!only) Parts.Scorers(ctx, root, _res.Teams, _res.Report, 20f);
            var stats = UiContext.Box(root, FlexDirection.Column);
            stats.style.flexGrow = 1; stats.style.alignItems = Align.Stretch; stats.style.marginLeft = stats.style.marginRight = 220f;
            if (only) Parts.Kicks(ctx, stats, _res.Penalties); else Parts.Stats(ctx, stats, _res.Report);
            var row = UiContext.Box(root, FlexDirection.Row);
            row.style.justifyContent = Justify.Center; row.style.marginTop = 20f;
            bool cup = _res.Request.Fixture != null;                  // its result stands: no second try
            if (!cup) new UiButton(ctx, row, "result.again", _flow.Restart).style.marginRight = 28f;
            var menu = new UiButton(ctx, row, cup ? "result.continue" : "menu.main", _flow.QuitToMenu, true);
            new UiHintBar(ctx, root);
            return menu;
        }
    }
}
