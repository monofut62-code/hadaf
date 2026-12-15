using System;
using System.Linq;
using Hadaf.Sim.Events;
using Hadaf.UI;
using UnityEngine.UIElements;

namespace Hadaf.Modes
{
    /// How the next friendly is played: side, length, AI level, time of day and camera. The choices are kept in
    /// GameFlow.Setup until the game closes.
    public sealed class MatchSetupScreen : MenuScreen
    {
        public static readonly int[] HalfMinutes = { 2, 3, 4, 5, 6, 8, 10, 15, 20, 45 };
        public static readonly string[] Times = { "day", "evening", "night" };
        /// The side-on views, where the stick's directions match the screen. The other two can be reached in play (C).
        public static readonly string[] Cameras = { "broadcast", "tele", "dynamic" };

        readonly GameFlow _flow;
        readonly bool _shootout;
        public MatchSetupScreen(GameFlow flow, bool shootout = false) { _flow = flow; _shootout = shootout; }
        public override void StartButton() => _flow.StartNext(_shootout);

        public override UiControl Build(UiContext ctx, VisualElement root)
        {
            var L = ctx.Loc; var s = _flow.Setup; var m = _flow.Clubs;
            Parts.Centre(ctx.TextKey(root, "setup.title", UiContext.Headline, ctx.Colours.Text, true));
            Parts.Centre(ctx.Text(root, L.Format("menu.next_match", ("home", L.Get(m.Home.NameKey)), ("away", L.Get(m.Away.NameKey))), UiContext.LabelSize, ctx.Colours.TextDim));
            var list = UiContext.Box(root, FlexDirection.Column);
            list.style.width = 1000f; list.style.flexGrow = 1; list.style.alignSelf = Align.Center; list.style.alignItems = Align.Stretch; list.style.justifyContent = Justify.Center;
            var first = new UiOption(ctx, list, "setup.side", new[] { L.Get(m.Home.NameKey), L.Get(m.Away.NameKey) }, (int)s.Side, i => s.Side = (TeamSide)i);
            PlayRows(ctx, list, s, _shootout);
            var play = new UiButton(ctx, list, "team.play", () => _flow.StartNext(_shootout), true);
            play.style.minHeight = 76f; play.style.marginTop = 28f;
            new UiHintBar(ctx, root);
            return first;
        }

        /// Half length, difficulty, time of day and camera: the same rows for a friendly and for a competition.
        /// A shootout has neither halves nor a choice of camera.
        public static void PlayRows(UiContext ctx, VisualElement list, MatchRequest s, bool shootout = false)
        {
            var L = ctx.Loc;
            void Option(string key, string[] values, int index, Action<int> pick) => new UiOption(ctx, list, key, values, index, pick);
            if (!shootout) Option("setup.half", HalfMinutes.Select(n => L.Format("setup.minutes", ("n", n))).ToArray(), Array.IndexOf(HalfMinutes, s.HalfSeconds / 60), i => s.HalfSeconds = HalfMinutes[i] * 60);
            Option("setup.difficulty", Enumerable.Range(1, 5).Select(n => L.Get("difficulty." + n)).ToArray(), s.Difficulty - 1, i => s.Difficulty = i + 1);
            Option("setup.time", Times.Select(t => L.Get("time." + t)).ToArray(), Array.IndexOf(Times, s.Lighting), i => s.Lighting = Times[i]);
            if (!shootout) Option("setup.camera", Cameras.Select(c => L.Get("camera." + c)).ToArray(), Array.IndexOf(Cameras, s.Camera), i => s.Camera = Cameras[i]);
        }
    }
}
