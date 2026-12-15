using System;
using System.Collections.Generic;
using System.Linq;
using Hadaf.InputBridge;
using Hadaf.Localisation;
using Hadaf.Sim.Training;
using Hadaf.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.Modes
{
    /// Names and counts shared by the training screens and the match HUD.
    public static class TrainingText
    {
        public static readonly DrillKind[] Kinds = (DrillKind[])Enum.GetValues(typeof(DrillKind));
        public static string Name(DrillKind k) => "training." + k.ToString().ToLowerInvariant();
        /// How it is played, with the keys as they are set now.
        public static string How(Localiser loc, DrillKind k) => Digits.Apply(loc.Format(Name(k) + (k == DrillKind.Shooting && InputBinds.ShotToggle ? ".how.press" : ".how"), InputBinds.Names()), loc.Numerals);
        public static string Call(DrillCall c) => "training.call." + c.ToString().ToLowerInvariant();
        public static string MedalKey(Medal m) => "training.medal." + m.ToString().ToLowerInvariant();
        public static Color MedalColour(Medal m) => m == Medal.Gold ? new Color(0.95f, 0.76f, 0.2f) : m == Medal.Silver ? new Color(0.78f, 0.82f, 0.87f) : new Color(0.82f, 0.52f, 0.28f);
    }

    /// Bronze, silver and gold with the points each needs; the ones reached are filled, the others only outlined.
    public sealed class MedalRow : VisualElement
    {
        public MedalRow(UiContext ctx, VisualElement parent, DrillKind kind, int score, float size)
        {
            style.flexDirection = FlexDirection.Row; style.alignItems = Align.Center; pickingMode = PickingMode.Ignore;
            var need = TrainingDrill.Thresholds(kind);
            for (int i = 0; i < 3; i++)
            {
                bool won = score >= need[i]; var colour = TrainingText.MedalColour((Medal)(i + 1));
                var disc = new VisualElement { pickingMode = PickingMode.Ignore };
                disc.style.width = disc.style.height = size; disc.style.flexShrink = 0;
                disc.generateVisualContent += m =>
                {
                    var p = m.painter2D; var c = new Vector2(size * 0.5f, size * 0.5f); float r = size * 0.5f - 2f;
                    p.lineWidth = 3f; p.strokeColor = p.fillColor = colour;
                    p.BeginPath(); p.Arc(c, r - 1f, 0f, 360f); if (won) p.Fill(); else p.Stroke();
                    if (!won) return;
                    p.lineWidth = Mathf.Max(3f, size * 0.09f); p.strokeColor = ctx.Colours.Bg; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
                    p.BeginPath(); p.MoveTo(c + new Vector2(-0.4f, 0.02f) * r); p.LineTo(c + new Vector2(-0.1f, 0.32f) * r); p.LineTo(c + new Vector2(0.42f, -0.3f) * r); p.Stroke();
                };
                Add(disc);
                var n = ctx.Text(this, Parts.Number(ctx, need[i]), size > 40f ? UiContext.Title : UiContext.Body, won ? ctx.Colours.Text : ctx.Colours.TextDim, won);
                n.style.marginLeft = size * 0.3f; if (i < 2) n.style.marginRight = size * 0.8f;
            }
            parent.Add(this);
        }
    }

    /// The drills, each with what it asks for, its medals and the best score at the chosen level.
    public sealed class TrainingScreen : MenuScreen
    {
        readonly GameFlow _flow;
        public TrainingScreen(GameFlow flow) { _flow = flow; }

        public override UiControl Build(UiContext ctx, VisualElement root)
        {
            var L = ctx.Loc; var s = _flow.Setup;
            Parts.Centre(ctx.TextKey(root, "menu.training", UiContext.Headline, ctx.Colours.Text, true));
            Parts.Centre(ctx.Text(root, L.Format("training.club", ("club", L.Get(_flow.Clubs.Home.NameKey))), UiContext.LabelSize, ctx.Colours.TextDim));
            UiControl first = null;
            for (int r = 0; r < 2; r++)
            {
                var row = UiContext.Box(root, FlexDirection.Row);
                row.style.flexGrow = 1; row.style.flexBasis = 0; row.style.alignItems = Align.Stretch; row.style.marginTop = 24f;
                for (int c = 0; c < 2; c++)
                {
                    var k = TrainingText.Kinds[r * 2 + c];
                    int best = _flow.BestAt(k, s.Difficulty);
                    var tile = new UiTile(ctx, row, TrainingText.Name(k), L.Get(TrainingText.Name(k) + ".sub"), () => _flow.StartDrill(k));
                    tile.style.flexGrow = 1; tile.style.flexBasis = 0;
                    if (c == 0) tile.style.marginRight = 44f;
                    if (k == _flow.LastDrillKind) first = tile;
                    var foot = UiContext.Box(tile, FlexDirection.Row);
                    foot.style.justifyContent = Justify.SpaceBetween; foot.style.alignItems = Align.Center; foot.style.marginTop = 16f;
                    new MedalRow(ctx, foot, k, Math.Max(0, best), 26f);
                    ctx.Text(foot, best < 0 ? L.Get("training.not_played") : L.Format("training.best", ("n", best)), UiContext.Body, best < 0 ? ctx.Colours.TextDim : ctx.Colours.Accent, best >= 0);
                }
            }
            var list = UiContext.Box(root, FlexDirection.Column);
            list.style.marginTop = 24f; list.style.alignItems = Align.Stretch;
            new UiOption(ctx, list, "setup.difficulty", Enumerable.Range(1, 5).Select(n => L.Get("difficulty." + n)).ToArray(), s.Difficulty - 1, i => { s.Difficulty = i + 1; Host.Redraw(); });
            new UiHintBar(ctx, root);
            return first;
        }
    }

    /// After a drill: the medal, the points, what they came from and the best so far.
    public sealed class TrainingResultScreen : MenuScreen
    {
        readonly GameFlow _flow; readonly TrainingDrill _d; readonly bool _newBest; readonly int _best;
        public TrainingResultScreen(GameFlow flow, TrainingDrill d, bool newBest, int best) { _flow = flow; _d = d; _newBest = newBest; _best = best; }
        public override bool OverMatch => true;
        public override void Cancel() => _flow.QuitToMenu();

        public override UiControl Build(UiContext ctx, VisualElement root)
        {
            var L = ctx.Loc; var medal = _d.Medal;
            Parts.Centre(ctx.TextKey(root, TrainingText.Name(_d.Kind), UiContext.Title, ctx.Colours.TextDim));
            Parts.Centre(ctx.TextKey(root, TrainingText.MedalKey(medal), UiContext.Headline, medal == Medal.None ? ctx.Colours.Text : TrainingText.MedalColour(medal), true));
            Parts.Centre(ctx.Text(root, L.Format("training.points", ("n", _d.Score)), UiContext.Display, ctx.Colours.Accent, true));
            Parts.Centre(_newBest ? ctx.TextKey(root, "training.new_best", UiContext.LabelSize, ctx.Colours.Accent, true)
                                  : ctx.Text(root, L.Format("training.best", ("n", _best)), UiContext.LabelSize, ctx.Colours.TextDim));
            var medals = new MedalRow(ctx, root, _d.Kind, _d.Score, 52f);
            medals.style.alignSelf = Align.Center; medals.style.marginTop = 20f;
            var list = UiContext.Box(root, FlexDirection.Column);
            list.style.flexGrow = 1; list.style.flexShrink = 1; list.style.width = 760f; list.style.alignSelf = Align.Center; list.style.alignItems = Align.Stretch; list.style.justifyContent = Justify.Center;
            foreach (DrillCall c in Enum.GetValues(typeof(DrillCall)))
            {
                int n = _d.Count[(int)c];
                if (n == 0 || c == DrillCall.TimeUp && _d.Timed) continue;
                var row = UiContext.Box(list, FlexDirection.Row);
                row.style.marginBottom = 8f;
                var name = ctx.TextKey(row, TrainingText.Call(c), UiContext.LabelSize, ctx.Colours.Text); name.style.flexGrow = 1;
                void Cell(string t, Color colour, float width) { var l = ctx.Text(row, t, UiContext.LabelSize, colour, true); l.style.width = width * ctx.TextScale; l.style.unityTextAlign = TextAnchor.MiddleRight; }
                Cell("\u2066×" + Digits.Apply(n.ToString(), L.Numerals) + "\u2069", ctx.Colours.TextDim, 90f);
                int points = c == DrillCall.Course ? _d.CourseBonus : n * TrainingDrill.Worth(c);
                Cell("\u2066+" + Digits.Apply(points.ToString(), L.Numerals) + "\u2069", points > 0 ? ctx.Colours.Accent : ctx.Colours.TextDim, 90f);
            }
            var buttons = UiContext.Box(root, FlexDirection.Row);
            buttons.style.justifyContent = Justify.Center; buttons.style.marginTop = 20f;
            var again = new UiButton(ctx, buttons, "result.again", _flow.Restart, true); again.style.marginRight = 28f;
            new UiButton(ctx, buttons, "training.others", _flow.QuitToMenu);
            new UiHintBar(ctx, root);
            return again;
        }
    }
}
