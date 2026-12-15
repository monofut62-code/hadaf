using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hadaf.Localisation;
using Hadaf.Platform;
using Hadaf.Sim.Data;
using Hadaf.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.Modes
{
    /// Everything in the game that somebody else made, with the notice its licence asks for (data/credits/credits.json).
    /// The full licence texts are files in the game's folder, put there by the build.
    public sealed class CreditsScreen : MenuScreen
    {
        public sealed class Entry { public string Id, Title, Author, Licence, Url; public bool Changed; }

        static List<Entry> _all;
        public static List<Entry> All => _all ??= ((List<object>)JsonRead.Get(MiniJson.Parse(ConfigSource.Read("credits/credits.json")), "credits"))
            .Cast<Dictionary<string, object>>().Select(d => new Entry
            {
                Id = (string)d["id"], Title = (string)d["title"], Author = (string)d["author"], Licence = (string)d["licence"], Url = (string)d["url"], Changed = (bool)d["changed"],
            }).ToList();

        public static string NoticesFolder => Path.Combine(Application.streamingAssetsPath, "notices");

        public override UiControl Build(UiContext ctx, VisualElement root)
        {
            var L = ctx.Loc;
            ctx.TextKey(root, "credits.title", UiContext.Headline, ctx.Colours.Text, true).style.marginBottom = 8f;
            var intro = ctx.TextKey(root, "credits.intro", UiContext.Body, ctx.Colours.TextDim);
            intro.style.whiteSpace = WhiteSpace.Normal; intro.style.marginBottom = 16f;
            var list = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, verticalScrollerVisibility = ScrollerVisibility.Hidden };
            list.style.flexGrow = 1; list.style.flexBasis = 0;
            root.Add(list);
            UiControl first = null;
            foreach (var e in All)
            {
                var card = new UiCard(ctx, list);
                string Latin(string s) => "\u2066" + s + "\u2069";
                void Line(string text, int size, Color c, bool bold = false) { var l = ctx.Text(card, text, size, c, bold); l.style.whiteSpace = WhiteSpace.Normal; }
                Line(Latin(e.Title), UiContext.LabelSize, ctx.Colours.Text, true);
                string licence = e.Licence == "" ? L.Get("credits.licence.supplied") : Latin(e.Licence);
                Line(L.Get("credits.by") + " " + Latin(e.Author) + " · " + licence, UiContext.Body, ctx.Colours.Text);           // not Format: "CC BY 4.0" keeps its own digits
                Line(L.Get("credits." + e.Id) + (e.Changed ? " " + L.Get("credits.changed") : ""), UiContext.Body, ctx.Colours.TextDim);
                if (e.Url != "") Line(Latin(e.Url), UiContext.Body, ctx.Colours.TextDim);
                first ??= card;
            }
            ctx.TextKey(new UiCard(ctx, list), "credits.original", UiContext.Body, ctx.Colours.Text).style.whiteSpace = WhiteSpace.Normal;
            new UiHintBar(ctx, root);
            return first;
        }
    }
}
