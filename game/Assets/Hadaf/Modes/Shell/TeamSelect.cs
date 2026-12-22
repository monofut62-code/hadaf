using System;
using System.Collections.Generic;
using System.Linq;
using Hadaf.Localisation;
using Hadaf.Presentation;
using Hadaf.Sim.Events;
using Hadaf.Sim.Players;
using Hadaf.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.Modes
{
    /// The two clubs of the next match with their kits and levels. The choices are one column in the middle, so up and
    /// down reach every one of them while left and right change the value.
    public sealed class TeamSelectScreen : MenuScreen
    {
        static readonly string[] KitNames = { "kit.home", "kit.away", "kit.third" };
        readonly GameFlow _flow;
        readonly bool _shootout;                    // for the Penalty Shootout mode
        public TeamSelectScreen(GameFlow flow, bool shootout = false) { _flow = flow; _shootout = shootout; }

        public override void StartButton() => _flow.StartNext(_shootout);

        public override UiControl Build(UiContext ctx, VisualElement root)
        {
            var m = _flow.Clubs; var L = ctx.Loc; var human = _flow.Setup.Side;
            Parts.Centre(ctx.TextKey(root, _shootout ? "menu.penalties" : "team.title", UiContext.Headline, ctx.Colours.Text, true));
            var body = UiContext.Box(root, FlexDirection.Row);
            body.style.flexGrow = 1; body.style.flexShrink = 1; body.style.alignItems = Align.Stretch; body.style.marginTop = 20f;

            Side(ctx, body, m.Home, m.Home.Kits[m.HomeKit], ctx.Colours.Accent);
            var list = UiContext.Box(body, FlexDirection.Column);
            list.style.width = 780f; list.style.flexShrink = 0; list.style.alignItems = Align.Stretch; list.style.justifyContent = Justify.Center;
            list.style.marginLeft = list.style.marginRight = 48f;
            Side(ctx, body, m.Away, m.Away.Kits[m.AwayKit], ctx.Colours.Warn);

            void Option(string key, List<string> names, int index, Action<int> pick) =>
                new UiOption(ctx, list, key, names.Select(n => L.Get(n)).ToArray(), index, i => { pick(i); Host.Redraw(); });
            void ClubRow(string key, Club club, Club other, Action<Club> pick)
            {
                var clubs = ClubMatch.Db.Clubs.Where(c => c != other).ToList();      // a club does not play itself
                Option(key, clubs.Select(c => c.NameKey).ToList(), clubs.IndexOf(club), i => pick(clubs[i]));
            }
            ClubRow(human == TeamSide.Home ? "team.home_you" : "team.home", m.Home, m.Away, m.SetHome);
            Option("team.home_kit", KitNames.ToList(), m.HomeKit, m.SetHomeKit);
            ClubRow(human == TeamSide.Away ? "team.away_you" : "team.away", m.Away, m.Home, m.SetAway);
            var kits = m.AwayKits();
            Option("team.away_kit", kits.Select(k => KitNames[k]).ToList(), kits.IndexOf(m.AwayKit), i => m.SetAwayKit(kits[i]));
            var note = ctx.TextKey(list, "team.kit_note", UiContext.Body, ctx.Colours.TextDim);
            note.style.whiteSpace = WhiteSpace.Normal; note.style.marginBottom = 28f;
            note.style.visibility = kits.Count < 3 ? Visibility.Visible : Visibility.Hidden;       // keeps its place: the rows do not jump
            var setup = new UiButton(ctx, list, "setup.title", () => Host.Open(new MatchSetupScreen(_flow, _shootout)));
            setup.style.marginBottom = 20f;
            var play = new UiButton(ctx, list, "team.play", () => _flow.StartNext(_shootout), true);
            play.style.minHeight = 76f;
            new UiHintBar(ctx, root);
            return play;
        }

        static void Side(UiContext ctx, VisualElement parent, Club club, ClubKit kit, Color bar)
        {
            var box = UiContext.Box(parent, FlexDirection.Column);
            box.style.flexGrow = 1; box.style.flexBasis = 0; box.style.alignItems = Align.Stretch;
            Parts.Centre(ctx.TextKey(box, club.NameKey, UiContext.Title, ctx.Colours.Text, true));
            box.Add(new KitPicture(ctx, kit));
            var r = club.Ratings();
            void Level(string key, int v)
            {
                var row = UiContext.Box(box, FlexDirection.Row, 8f);
                row.style.flexShrink = 0;
                var name = ctx.TextKey(row, key, UiContext.Body, ctx.Colours.TextDim);
                name.style.width = 118f * ctx.TextScale; name.style.flexShrink = 0;
                var track = UiContext.Box(row, FlexDirection.Row);
                track.style.flexGrow = 1; track.style.height = 10f; track.style.backgroundColor = ctx.Colours.Panel;
                var fill = UiContext.Box(track, FlexDirection.Row);
                fill.style.height = 10f; fill.style.width = new Length(v, LengthUnit.Percent); fill.style.backgroundColor = bar;
                var n = ctx.Text(row, Parts.Number(ctx, v), UiContext.LabelSize, ctx.Colours.Text, true);
                n.style.width = 52f * ctx.TextScale; n.style.flexShrink = 0; n.style.unityTextAlign = TextAnchor.MiddleRight;
            }
            Level("team.overall", r.Overall);
            Level("team.attack", r.Attack);
            Level("team.midfield", r.Midfield);
            Level("team.defence", r.Defence);
            var line = UiContext.Box(box, FlexDirection.Row);
            line.style.justifyContent = Justify.SpaceBetween; line.style.flexShrink = 0;
            ctx.TextKey(line, "team.formation", UiContext.Body, ctx.Colours.TextDim);
            ctx.Text(line, Bidi.Isolate(Digits.Apply(club.Formation, ctx.Loc.Numerals)), UiContext.LabelSize, ctx.Colours.Text, true);
        }
    }

    /// A kit seen from the front, drawn with shapes: shirt with its pattern, shorts and socks. Never mirrored.
    public sealed class KitPicture : VisualElement
    {
        // Centimetres from the middle of the collar line; y grows downwards. The figure is 110 wide and 142 high.
        const float Width = 110f, Height = 142f, Half = 27f, Hem = 66f;

        public KitPicture(UiContext ctx, ClubKit kit)
        {
            pickingMode = PickingMode.Ignore;
            style.flexGrow = 1; style.flexShrink = 1; style.flexBasis = 0; style.minHeight = 200f;
            style.marginTop = style.marginBottom = 16f;
            Color C(KitColour c) => new Color32(c.R, c.G, c.B, 255);
            generateVisualContent += mgc =>
            {
                float w = layout.width, h = layout.height;
                if (w < 1f || h < 1f) return;
                float s = Mathf.Min(w / Width, h / Height);
                var o = new Vector2(w * 0.5f, (h - Height * s) * 0.5f);
                var p = mgc.painter2D;
                void Shape(Color fill, bool outline, params float[] xy)
                {
                    p.BeginPath();
                    for (int i = 0; i < xy.Length; i += 2)
                    {
                        var v = o + s * new Vector2(xy[i], xy[i + 1]);
                        if (i == 0) p.MoveTo(v); else p.LineTo(v);
                    }
                    p.ClosePath();
                    p.fillColor = fill; p.Fill();
                    if (outline) { p.strokeColor = ctx.Colours.TextDim; p.lineWidth = 2f; p.lineJoin = LineJoin.Round; p.Stroke(); }
                }
                void Both(Action<float> side) { side(-1f); side(1f); }

                Both(d => { Shape(C(kit.Socks), true, d * 6, 108, d * 19, 108, d * 18, 142, d * 8, 142); Shape(C(kit.Trim), false, d * 6, 108, d * 19, 108, d * 18.8f, 113, d * 6.2f, 113); });
                Shape(C(kit.Shorts), true, -25, 62, 25, 62, 29, 98, 3, 98, 0, 82, -3, 98, -29, 98);
                Both(d =>
                {
                    Shape(C(kit.Shirt), true, d * (Half - 3), 3, d * 49, 24, d * 39, 36, d * Half, 26);
                    Shape(C(kit.Trim), false, d * 49, 24, d * 39, 36, d * 36.8f, 33.8f, d * 46.5f, 21.8f);
                });
                // The torso: rows of thin slices with the pattern the match bakes (MatchView), so both always agree.
                float Edge(float y) => y < 4f ? Mathf.Lerp(10f, Half - 3f, y / 4f) : y < 26f ? Mathf.Lerp(Half - 3f, Half, (y - 4f) / 22f) : Half;
                Shape(C(kit.Shirt), false, -10, 0, 10, 0, Half - 3, 4, Half, 26, Half, Hem, -Half, Hem, -Half, 26, -Half + 3, 4);
                if (kit.Pattern != KitPattern.Plain)
                    for (float y = 0f; y < Hem; y += 1f)
                    {
                        float e = Edge(y), from = float.NaN;
                        for (float x = -Half; x <= Half + 0.5f; x += 0.5f)          // one grid for all rows, so straight edges stay straight
                        {
                            bool on = Mathf.Abs(x) <= e && KitPainter.Pattern(kit.Pattern, x / 100f, 1f - y / Hem) > 0.5f;
                            if (on && float.IsNaN(from)) from = x;
                            if (on || float.IsNaN(from)) continue;
                            Shape(C(kit.Second), false, from, y, x, y, x, Mathf.Min(Hem, y + 1.2f), from, Mathf.Min(Hem, y + 1.2f));
                            from = float.NaN;
                        }
                    }
                Both(d => Shape(C(kit.Trim), false, d * Half, 30, d * Half, Hem, d * (Half - 3), Hem, d * (Half - 2), 30));
                Shape(C(kit.Trim), false, -10, 0, -6, 6, 0, 8, 6, 6, 10, 0, 7, 0, 4, 3.5f, 0, 5, -4, 3.5f, -7, 0);
                Shape(ctx.Colours.Bg, false, -7, -0.5f, 7, -0.5f, 4, 3.5f, 0, 5, -4, 3.5f);
                // Outline of the torso over everything.
                p.BeginPath();
                float[] t = { -10, 0, -Half + 3, 4, -Half, 26, -Half, Hem, Half, Hem, Half, 26, Half - 3, 4, 10, 0 };
                for (int i = 0; i < t.Length; i += 2) { var v = o + s * new Vector2(t[i], t[i + 1]); if (i == 0) p.MoveTo(v); else p.LineTo(v); }
                p.strokeColor = ctx.Colours.TextDim; p.lineWidth = 2f; p.Stroke();
            };
        }
    }
}
