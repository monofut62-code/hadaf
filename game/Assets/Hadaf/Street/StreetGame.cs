using System.Collections.Generic;
using System.IO;
using Hadaf.Localisation;
using Hadaf.Platform;
using Hadaf.Presentation;
using Hadaf.Sim.Street;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadaf.Street
{
    /// Runs the rooftop match: input, a fixed 60 Hz simulation, camera, and the moments (slow motion, lights) round it.
    ///   -demo            both sides played by the AI            -seed N    -level 0..2    -seconds N (match length)
    ///   -haiba X         the meter starts at X (-1..1), to check the lit moments
    ///   -shots DIR       starts at once and saves pictures at every event worth seeing and every few seconds, then a report; quits at the end
    ///   -ui DIR          saves a picture of every panel, then quits          -light 0..2      sunset, night, midday
    ///   -chapter 1..5    a match of the story, with -shots or -demo
    ///   -crowd 1..5      the camera stands before the neighbours, left to right
    ///   -won 0..5        so many names on the wall, for pictures
    ///   -padtest FILE    a made-up USB pad goes through menus, play and choosing buttons (StreetPadTest)
    ///   -again FILE      plays a kept match again as fast as it can, writes every tick beside it (FILE.csv), quits
    ///   -teach N         the lines of the first match, N seconds each (StreetLesson)
    ///   -film            with -shots: strips of close pictures round the kicks, saves and tackles, one tick per frame
    public sealed class StreetGame : MonoBehaviour
    {
        public StreetView View; public StreetHud Hud; public StreetSound Sound; public Camera Cam;
        enum Screen { Title, Play, Pause, Result, Controls, Replay, Story, Talk, Settings, Credits, Two, Team, Cup, Day, Scene, Ask }
        Screen _screen; StreetMatch _m; int _seen, _level = 1; double _acc; float _speed = 1f, _slow, _punch, _shake, _lit, _zoom, _resultWait; Vector3 _focus; bool _demo;
        StreetFilm _film; string _shots; float _nextShot; int _shotNo; readonly List<float> _frames = new List<float>(); Color _sky, _eq, _gr; float _sun;

        void Awake()
        {
            string sounds = CommandLine.Current.Get("sounds", null); if (!string.IsNullOrEmpty(sounds)) { StreetVoices.Save(sounds); Application.Quit(); return; }
            string again = CommandLine.Current.Get("again", null); if (!string.IsNullOrEmpty(again)) { StreetAgain.Run(again); Application.Quit(); }
            _hands = new StreetControls(); _seats = new[] { new Seat { C = _hands } }; LookSettings.DefaultQuality = "high"; Cam.gameObject.AddComponent<LookSettings>(); QualitySettings.vSyncCount = CommandLine.Current.Has("free") ? 0 : 1;
            // Everything that casts a shadow is within 48 m: two sharp cascades instead of four over 120 m.
            var a = CommandLine.Current; _demo = a.Has("demo"); _level = Mathf.Clamp((int)a.Get("level", PlayerPrefs.GetInt("street.level", 1)), 0, 2); _shots = a.Get("shots", null); _drill = a.Has("keeper"); _walk = a.Has("walk"); if (string.IsNullOrEmpty(_shots)) _shots = null; else Directory.CreateDirectory(_shots);
            if (QualitySettings.renderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp) { urp.shadowDistance = 48f; urp.shadowCascadeCount = 2; urp.msaaSampleCount = 2; }
            _minutes = PlayerPrefs.GetInt("street.minutes", 1); _full = a.Get("graphics", PlayerPrefs.GetInt("street.graphics", 1)) > 0; _light = Mathf.Clamp((int)a.Get("light", PlayerPrefs.GetInt("street.light", 0)), 0, 2); _ui = a.Get("ui", null); if (string.IsNullOrEmpty(_ui)) _ui = null; else Directory.CreateDirectory(_ui); Hud.Press = _hands.Name; _maps = a.Has("maps"); _look = new StreetLook(View.Bake, Cam); _chapter = Mathf.Clamp((int)a.Get("chapter", 0) - 1, -1, StreetRivals.Count - 1); NewMatch(_shots == null && !_demo && !_drill && _chapter < 0 && _guest < 0 && !a.Has("bench")); Light(); Graphics(); _story.Paint(Hud.GetComponent<UnityEngine.UIElements.UIDocument>(), Hud.Bold, View.Glass, _m.T);
            View.Roof.Crowd.Eye = Cam; View.Roof.Crowd.Under = _look.Under;
            _pace.Eye = Cam; _pace.Occlusion = View.Occlusion; _pace.Full((int)a.Get("size", 0)); _pace.On = !a.Has("free") && !a.Has("bench") && !a.Has("film") && !a.Has("nopace");
            _screen = _shots != null || a.Has("bench") ? Screen.Play : Screen.Title;
            if (_shots != null && a.Has("film")) { Time.captureDeltaTime = 1f / StreetMatch.Hz; QualitySettings.vSyncCount = 0; _film = gameObject.AddComponent<StreetFilm>(); _film.Dir = _shots; }
            if (a.Has("padtest")) { var t = gameObject.AddComponent<StreetPadTest>(); t.Game = this; t.Report = a.Get("padtest", "padtest.txt"); }
            if (a.Has("bench") && QualitySettings.renderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset pipe) { var b = gameObject.AddComponent<StreetBench>(); b.Look = _look; b.Eye = Cam; b.People = View.Roof.Crowd; b.Sun = View.Roof.Sun; b.Pipe = pipe; b.Occlusion = View.Occlusion; }
            StreetReport.Begin(gameObject, !_demo && _shots == null && _ui == null && !a.Has("padtest") && !a.Has("bench")); _lesson = new StreetLesson(!_demo && _shots == null && _ui == null && !a.Has("padtest") && !a.Has("bench")); Debug.Log("HADAF_STREET ready");
        }

        StreetLesson _lesson;
        readonly StreetPace _pace = new StreetPace(); StreetLook _look; bool _maps, _full = true;
        /// All of it, or without the second picture, the haze and the occlusion, for a computer that cannot keep up.
        void Graphics() { _look.All(_full, View.Occlusion); _pace.Look = _look; _pace.Smooth(_full); }
        float _clockAt; void Mark(string what) { if (_turns != "time") return; float now = Time.realtimeSinceStartup; if (what != null) Debug.Log($"HADAF_BENCH part {what} {(now - _clockAt) * 1000f:0} ms"); _clockAt = Time.realtimeSinceStartup; }
        void Light() { Mark(null); int h = _chapter >= 0 ? StreetStory.HourOf(_chapter) : _day != null ? _day.Light : _light; View.Roof.Light(h); Mark("sky"); _look.Light(h, View.Roof.Floods.ToArray()); Mark("look"); _sun = View.Roof.Sun.intensity; _sky = RenderSettings.ambientSkyColor; _eq = RenderSettings.ambientEquatorColor; _gr = RenderSettings.ambientGroundColor; }

        /// Whose ground and men it is: the chapter's, or in the match that grows a neighbourhood's, another each time (-1: our own roof).
        int Place => _chapter >= 0 ? _chapter : _guest; int _guest = (int)CommandLine.Current.Get("grow", 0f) - 1, _last = -1;
        void Grow() { if (_last < 0) _last = Random.Range(0, StreetRivals.Count); _guest = _last = (_last + 1) % StreetRivals.Count; NewMatch(); Go(); }

        /// show: nobody plays it, it is what is seen behind the first pages.
        void NewMatch(bool show = false)
        {
            Keep(); _show = show;
            var a = CommandLine.Current; var t = new StreetTuning(); t.MatchSeconds = (int)a.Get("seconds", _day != null ? _day.Seconds : _minutes == 0 ? 120 : 180); t.StartHaiba = a.Get("haiba", _chapter >= 0 ? StreetRivals.Start(_chapter, _bold) : _day != null ? _day.Haiba : 0f); int level = _chapter >= 0 ? StreetRivals.Story + _chapter : _two == 3 || _inCup || _day != null ? StreetRivals.Growing(_inCup ? StreetCup.Level(_level, StreetPrizes.Cup.Round) : _level, _guest) & ~64 : _two > 0 ? (_two == 2 ? 64 : 0) : _guest >= 0 ? StreetRivals.Growing(_level, _guest) : _level; StreetRivals.Tune(t, level); _four = StreetMen.Against(Line, Place); if (!Versus) level = StreetRivals.With(level, _four);
            ulong seed = a.Get("seed", _day != null ? _day.Seed : (ulong)System.DateTime.Now.Ticks & 0xFFFFFF); _m = new StreetMatch(seed, t, !_demo && !show, !_demo && !show && _two > 0, _two == 3); _seed = seed; _level0 = level; _seen = 0; _acc = 0; _slow = 0f; _resultWait = 0f;
            _past = new StreetMatch(seed, t, !_demo, !_demo && _two > 0, _two == 3); if (!Versus) { StreetRivals.Dress(_m, level); StreetRivals.Dress(_past, level); } else { StreetMen.Dress(_m, _four, true); StreetMen.Dress(_past, _four, true); } _dayEnd = -1f; if (_day != null) { _day.Begin(_m); _day.Begin(_past); } _tape.Clear(); _seenPast = 0; View.Hot = false; Mark(null); View.Against(Place); Mark("men"); View.Ours(_four); View.Leather(StreetPrizes.Paint[StreetPrizes.Ball]); View.Cup(null); View.Bind(_m); Mark(null); View.Roof.Quarter(Place); Mark("quarter"); StreetFans.Even = Versus; View.Roof.Crowd.Gather(Versus ? 0.5f : StreetFans.Now / 100f); Mark("crowd"); _focus = Vector3.zero;
            Hud.Versus = Versus; Hud.Rival(StreetStory.Name(Place), StreetStory.SignOf(Place)); View.Paint(0, _two > 0 ? StreetView.Us : (Color?)null); View.Paint(1, Second); View.Kit(StreetStory.ShirtOf(Place)); HaibaCrowd.Dress(StreetStory.ShirtOf(Place) is Color worn ? worn.gamma : StreetView.Them);   // ShirtOf is linear
        }

        // ------------------------------------------------------------------ the story
        float _stop = CommandLine.Current.Get("stop", 0f); readonly float _crowd = CommandLine.Current.Get("crowd", 0f); readonly StreetStory _story = new StreetStory(); int _chapter = -1; bool _told, _sure; string _written;

        /// To the title, and out of the story if we were in it.
        void Home() { bool away = Place >= 0; _chapter = _guest = -1; _two = 0; _inCup = _bold = false; _day = null; Seats(); if (!_show || away) NewMatch(true); if (away) Light(); _cut = 99f; Open(Screen.Title); }
        void Wall() { Open(Screen.Story); _row = Mathf.Min(_story.Won, StreetRivals.Count - 1); _sure = false; }
        /// What is said before a match (told: after it is won).
        void Tell(int chapter, bool told) { _guest = -1; if (_chapter != chapter) { _chapter = chapter; NewMatch(); Light(); } _told = told; Open(Screen.Talk); }

        // ------------------------------------------------------------------ those who speak
        StreetScenes.Line[] _lines = { }; int _line1; float _lineT; System.Action _then; bool _bold;
        bool Speaking => _screen == Screen.Scene || _screen == Screen.Ask;
        void Scene(StreetScenes.Line[] lines, System.Action then) { Quiet(); _lines = lines; _then = then; Open(Screen.Scene); Next(0); }
        void Next(int i)
        {
            Quiet(); _line1 = i; _lineT = 0f; Hud.Scene = true; var l = _lines[i]; Hud.Speak(l.Who < 0 ? null : StreetSquad.Name(l.Who, _chapter, _four), l.Key, l.Who < StreetMatch.PerSide ? StreetView.Us : StreetStory.SignOf(_chapter));
        }
        /// His face is his own again, and nothing is said.
        void Quiet() { if (_line1 < _lines.Length && _lines[_line1].Who >= 0) View.Face(_lines[_line1].Who).Force = false; Hud.Scene = false; Hud.Speak(null, null, Color.white); }

        /// A button: the next line. The button that goes back: straight to the end of it.
        void Say(float real)
        {
            _lineT += real; if (_lineT < 0.25f) return; if (_hands.Back || _hands.Ok && _line1 == _lines.Length - 1) { Quiet(); _then(); } else if (_hands.Ok) Next(_line1 + 1);
        }

        /// A neighbourhood is met: what is said, his question, our word, and only then the page before the match.
        void Meet(int chapter)
        {
            _guest = -1; _bold = false; _told = false; if (_chapter != chapter || _all.Count > 0 || _m.Phase == StreetPhase.Over) { _chapter = chapter; NewMatch(); Light(); }
            var all = new List<StreetScenes.Line>(); if (chapter == 0 && _story.Won == 0) all.AddRange(StreetScenes.Start); all.AddRange(StreetScenes.Before(chapter)); Scene(all.ToArray(), Asked);
        }
        void Asked() { _lines = new[] { StreetScenes.Question(_chapter) }; _line1 = 0; _lineT = 0f; Open(Screen.Ask); }
        void Ask(float real)
        {
            _lineT += real; string T(string k) => Hud.Text(k); bool ok = Pick(2, out _); Hud.Page(T(StreetStory.Name(_chapter)), T(_lines[0].Key), T(_row == 0 ? "street.scene.hint.bold" : "street.scene.hint.calm"), _row, (T(StreetScenes.Choice(_chapter, true)), null), (T(StreetScenes.Choice(_chapter, false)), null));
            if (_hands.Back) { Quiet(); Wall(); } else if (ok) { Quiet(); _bold = _row == 0; NewMatch(); Scene(StreetScenes.Reply(_chapter, _bold), () => Tell(_chapter, false)); }
        }

        /// The camera on the one who speaks, from the near side, the stand behind him. False: nobody does, the wall is seen.
        bool Speaker()
        {
            if (!Speaking || _lines[_line1].Who < 0) return false; var l = _lines[_line1]; int who = l.Who; float long1 = 0.6f + Hud.Text(l.Key).Length * 0.05f, talk = _lineT < long1 ? Mathf.Clamp01(0.55f + 0.45f * Mathf.Sin(_lineT * 17f) + 0.35f * Mathf.Sin(_lineT * 7.3f + 1f)) : 0f;
            var f = View.Face(who); f.Force = true; f.Forced = StreetScenes.Look(l.Mood, talk); float side = who < StreetMatch.PerSide ? 1f : -1f, drift = Mathf.Min(_lineT, 8f) * 0.012f;
            View.Turn(who, new Vector3(side * 0.42f, 0f, -1f)); View.Level(who); var at = View.Head(who).position + new Vector3(0f, -0.02f, 0f); var from = at + new Vector3(side * 0.10f, 0.05f, -(1.75f - drift));
            View.Clear(from, who); Cam.transform.SetPositionAndRotation(from, _screen == Screen.Ask ? Aside(from, at) : Quaternion.LookRotation(at - from)); Cam.fieldOfView = 32f; _focus = StreetView.U(_m.Players[who].Pos); return true;
        }

        /// The five of them, and how far we are.
        void Chapters()
        {
            string T(string k) => Hud.Text(k); int n = StreetRivals.Count, won = _story.Won; var rows = new (string, string)[n + (won > 0 ? 2 : 1)]; bool ok = Pick(rows.Length, out _); if (_row != n) _sure = false;
            for (int i = 0; i < n; i++) rows[i] = (T(StreetStory.Name(i)), "=" + T("street.story." + (i < won ? "won" : i == won ? "now" : "later")));
            if (won > 0) rows[n] = (T(_sure ? "street.story.sure" : "street.story.restart"), null); rows[rows.Length - 1] = (T("street.menu.back"), null);
            Hud.Page(T("street.story"), T(won == 0 ? "street.story.start" : won == n ? "street.story.done" : "street.story.going"), "", _row, rows);
            if (_hands.Back || ok && _row == rows.Length - 1) { Dark(Home); return; } if (!ok) return;
            if (_row < n) { int c = _row; if (c <= won) Dark(() => Meet(c)); } else if (_sure) { _story.Restart(); _written = null; Wall(); } else _sure = true;
        }

        void Talk()
        {
            string T(string k) => Hud.Text(k); bool ok = Pick(_told ? 1 : 3, out _), end = _told && _chapter == StreetRivals.Count - 1; string text = T($"street.story.{(_told ? "after" : "before")}.{_chapter}" + (end && !_story.Loud ? ".quiet" : ""));
            if (_told) Hud.Page(T(end ? "street.story.end" : "street.story.back"), text, "", _row, (T("street.story.on"), null)); else Hud.Page(T(StreetStory.Name(_chapter)), text + "\n" + Hud.Named("street.story.star", StreetSquad.Name(5 + StreetRivals.Star[_chapter], _chapter, _four)), Hud.Help(), _row, (T("street.menu.play"), null), (T("street.team"), null), (T("street.menu.back"), null));
            if (ok && _row == 1 && !_told) Team(Screen.Talk, 1, Fresh); else if (ok && _row == 0 && !_told) Dark(() => { if (_all.Count > 0 || _m.Phase == StreetPhase.Over) NewMatch(); Go(); }); else if (ok || _hands.Back) Wall();
        }

        // ------------------------------------------------------------------ who plays
        /// The four in front of the keeper, as he last chose them (StreetMen). -line N: for pictures. The checks keep nothing.
        int Line { get { if (_line < 0) { _line = (int)CommandLine.Current.Get("line", PlayerPrefs.GetInt("street.line", StreetMen.First)); if (!StreetMen.Good(_line, StreetPrizes.Stars)) _line = StreetMen.First; } return _line; } set { _line = value; if (_ui == null && !CommandLine.Current.Has("padtest")) PlayerPrefs.SetInt("street.line", value); } } int _line = -1, _four = StreetMen.First;
        Screen _teamFrom; int _teamRow, _teamLit = -1, _teamWas; System.Action _teamPlay;
        void Fresh() { NewMatch(); Go(); }
        void Team(Screen from, int row, System.Action play) { _teamFrom = from; _teamRow = row; _teamPlay = play; _teamLit = -1; Open(Screen.Team); }
        /// What each row of the page is: -1 play, 0-3 a place, 4 the keeper, 5 the ball, -2 back.
        readonly List<int> _acts = new List<int> { -1 };
        static string Kind(StreetKind k) => "street.kind." + (int)k;

        void Team()
        {
            string T(string k) => Hud.Text(k); _acts.Clear(); _acts.AddRange(new[] { -1, 0, 1, 2, 3 }); if ((StreetPrizes.Stars & 8) != 0) _acts.Add(4); if (StreetPrizes.Balls > 1) _acts.Add(5); _acts.Add(-2);
            bool ok = Pick(_acts.Count, out int turn); if (Hud.Locale == "ar") turn = -turn; int what = _acts[Mathf.Min(_row, _acts.Count - 1)], s = what; bool slot = what >= 0 && what < 4; if (ok && what >= 0) turn = 1; int stars = StreetPrizes.Stars;
            // Turning goes round all of them from the line-up as it stood when the row was reached, so those passed over are left where they were.
            if (_row != _teamLit) { _teamLit = _row; _teamWas = Line; } if (slot && turn != 0) Line = StreetMen.Put(_teamWas, s, StreetMen.Next(StreetMen.At(Line, s), turn, stars));
            if (what == 4 && turn != 0) Line ^= StreetMen.Keeper; if (what == 5 && turn != 0) { StreetPrizes.Ball = StreetPrizes.NextBall(turn); View.Leather(StreetPrizes.Paint[StreetPrizes.Ball]); }
            (string, string) Row(int a) => a < 0 ? (T(a == -1 ? "street.menu.play" : "street.menu.back"), null) : a == 4 ? (T("street.team.keeper"), Hud.Man((Line & StreetMen.Keeper) != 0 ? StreetSquad.NameOfStar(3) : "street.man.0.0", "street.kind.keeper")) : a == 5 ? (T("street.team.ball"), T("street.ball." + StreetPrizes.Ball)) : (T("street.team." + a), Hud.Man(StreetSquad.NameOf(StreetMen.At(Line, a)), Kind(StreetMen.Of(StreetMen.At(Line, a)))));
            int man = slot ? StreetMen.At(Line, s) : -1; string foot = slot ? man < StreetMen.Bench ? T(Kind(StreetMen.Of(man)) + ".is") : T("street.star.is." + StreetMen.From(man)) : what == 4 && (Line & StreetMen.Keeper) != 0 ? T("street.star.is.3") : "";
            Hud.Page(T("street.team"), T("street.team.how"), foot, _row, _acts.ConvertAll(Row).ToArray());
            if (_hands.Back || ok && what == -2) { Open(_teamFrom); _row = _teamRow; } else if (ok && _row == 0) Dark(_teamPlay);
        }

        /// Whom he holds, in the corner; not when two play.
        void Mine() { int me = _screen == Screen.Play && _two == 0 && !_demo && _m.Phase != StreetPhase.Goal && _m.Phase != StreetPhase.Over ? _m.Controlled[0] : -1; if (me < 0) Hud.Mine(null, null); else Hud.Mine(StreetSquad.Name(me, Place, _four), me == 0 ? "street.kind.keeper" : Kind(StreetMen.Of(StreetMen.At(_four, me - 1)))); }

        // ------------------------------------------------------------------ the cup
        bool _inCup; string _news = "";
        string Team(int team) => Hud.Text(team == 0 ? "street.us" : StreetStory.Name(team - 1));
        void CupPlay() { _inCup = true; _guest = StreetPrizes.Cup.Ours.Other(0) - 1; NewMatch(); Go(); }

        void Cup()
        {
            Linger(); string T(string k) => Hud.Text(k); if (StreetPrizes.Cup == null) StreetPrizes.Put(new StreetCup((ulong)System.DateTime.Now.Ticks & 0xFFFFFF, StreetPrizes.Stars)); var c = StreetPrizes.Cup; bool over = c.Ours == null, ok = Pick(2, out _); var s = new System.Text.StringBuilder(); if (_news != "") s.Append(_news).Append('\n'); else if (!over && c.Round == 0) s.Append(T("street.cup.how")).Append('\n');
            void Ties(int r) { s.Append("<color=#FFC21F>").Append(T("street.cup.round." + r)).Append("</color>\n"); foreach (var t in c.Ties(r)) s.Append(Hud.Tie(Team(t.A), t.GA, Team(t.B), t.GB)).Append('\n'); }
            if (over) { if (_news == "") s.Append(Hud.Fill("street.cup.champion", Team(c.Champion))).Append('\n'); Ties(1); Ties(2); } else { if (c.Round > 0) Ties(c.Round - 1); Ties(c.Round); }
            string next = over ? T("street.cup.new") : Hud.Fill("street.cup.play", Team(c.Ours.Other(0)));
            Hud.Page(T("street.cup"), s.ToString().TrimEnd(), Hud.Prizes(Stars(), StreetPrizes.Cups), _row, (next, null), (T("street.menu.back"), null));
            if (_hands.Back || ok && _row == 1) Dark(() => { _news = ""; Home(); _row = 2; }); else if (ok && over) { _news = ""; StreetPrizes.Put(new StreetCup((ulong)System.DateTime.Now.Ticks & 0xFFFFFF, StreetPrizes.Stars)); } else if (ok) Team(Screen.Cup, 0, CupPlay);
        }
        static int Stars() { int n = 0; for (int i = 0; i < StreetRivals.Count; i++) n += StreetPrizes.Stars >> i & 1; return n; }

        /// Our tie is over: kept at once, with what it brought. A cup that is left counts as lost: that is what the wall is about.
        void CupOver(int us, int them)
        {
            var c = StreetPrizes.Cup; if (c?.Ours == null) return; int foe = c.Ours.Other(0) - 1, round = c.Round; c.Report(us, them); var news = new List<string>();
            if (us > them)
            {
                if ((StreetPrizes.Stars & 1 << foe) == 0) { StreetPrizes.Stars |= 1 << foe; news.Add(Hud.Named("street.cup.joins", StreetSquad.NameOfStar(foe))); }
                if (c.Champion == 0) { int balls = StreetPrizes.Balls; StreetPrizes.Cups++; news.Insert(0, Hud.Text("street.cup.ours")); if (StreetPrizes.Balls > balls) news.Add(Hud.Named("street.cup.ball", "street.ball." + StreetPrizes.Cups)); }
            }
            else news.Add(c.Ours != null ? Hud.Text("street.cup.lucky") : Hud.Fill("street.cup.out", Team(c.Champion)));
            StreetPrizes.Put(c); _news = string.Join("\n", news); Debug.Log($"HADAF_CUP {us}-{them} round {round} {c.Save()}");
        }

        // ------------------------------------------------------------------ the day's challenge
        StreetDaily _day; float _dayEnd = -1f; bool _dayWell;
        void DayPlay() { _inCup = false; _day = StreetDaily.Of(StreetPrizes.Today); _guest = _day.Rival; NewMatch(); Light(); Go(); }

        void Day()
        {
            string T(string k) => Hud.Text(k); bool ok = Pick(2, out _); var d = StreetDaily.Of(StreetPrizes.Today); string gift = StreetPrizes.Days < StreetPrizes.DaysForBall ? "\n" + T("street.day.gift") : "";
            Hud.Page(T("street.day"), Hud.Task(d) + "\n" + Hud.Fill("street.day.rival", Team(d.Rival + 1)) + (StreetPrizes.DayDone ? "\n<color=#8CFF99>" + T("street.day.done") + "</color>" : ""), Hud.Days(StreetPrizes.Streak, StreetPrizes.Days) + gift, _row, (T("street.menu.play"), null), (T("street.menu.back"), null));
            if (_hands.Back || ok && _row == 1) Dark(() => { Home(); _row = 3; }); else if (ok) Team(Screen.Day, 0, DayPlay);
        }

        /// After every tick of it: done, or no longer to be done. Then a moment to see it, and the page.
        void DayTick()
        {
            if (_day == null || _dayEnd >= 0f || !_day.Over(_m)) return; _dayEnd = 0f; _dayWell = _day.Done(_m); Hud.Pop(_dayWell ? "street.day.pop" : "street.day.late", _dayWell ? new Color(0.55f, 1f, 0.6f) : Color.white, 1.4f); if (_dayWell) View.Roof.Crowd?.Cheer(0, 3.5f); int balls = StreetPrizes.Balls; bool first = _dayWell && !_demo && StreetPrizes.DayWon();
            _news = !_dayWell ? "" : StreetPrizes.Balls > balls ? Hud.Named("street.cup.ball", "street.ball." + (StreetPrizes.Paint.Length - 1)) : first ? T2("street.day.tomorrow") : ""; Debug.Log($"HADAF_DAY {_day.Day} {_day.Task} {_day.Count(_m)}/{_day.Need} well={_dayWell} days={StreetPrizes.Days} streak={StreetPrizes.Streak}");
        }
        string T2(string k) => Hud.Text(k);

        /// They go on celebrating behind a page.
        void Linger() { if (_show) return; _acc += Mathf.Min(Time.unscaledDeltaTime, 0.1f); const double tick = 1.0 / StreetMatch.Hz; while (_acc >= tick) { _acc -= tick; _m.Step(default, default); View.Capture(); } }

        // ------------------------------------------------------------------ hands
        StreetControls _hands; int _row, _col, _minutes = 1, _light; Screen _behind;

        /// One who plays: what he holds, and which of his buttons count.
        sealed class Seat
        {
            public StreetControls C; public StreetButtons Stale, Latched; public bool Mute, Light;
            public StreetButtons Buttons()
            {
                var b = C.Buttons();
                // The button that closed a panel must not also pass or shoot: each one held then counts again once it has been let go.
                if (Mute) { Stale = b & ~StreetButtons.Sprint; Mute = false; } Stale &= b; return b & ~Stale;
            }
        }
        Seat[] _seats;
        void Hush() { foreach (var s in _seats) { s.Mute = true; s.Latched = 0; } }

        // ------------------------------------------------------------------ two people on one computer
        /// 0: one person; 1: two against each other; 2: the same, one on one and growing; 3: together against the computer.
        int _two; bool Versus => _two == 1 || _two == 2; readonly InputDevice[] _own = new InputDevice[2]; int _padsSeen = -1;
        /// The second person's colour: his side's when they play each other, or one that neither side wears.
        Color Second => Versus ? Color.Lerp(StreetStory.SignOf(Place), Color.white, 0.12f) : new Color(0.1f, 0.72f, 1f);
        static List<InputDevice> Pads() { var l = new List<InputDevice>(); foreach (var d in InputSystem.devices) if (StreetControls.Pads(d)) l.Add(d); return l; }

        /// Each takes what he chose; read anew before every match and after every pause, because the buttons may have been changed.
        void Seats()
        {
            if (_two == 0) { _hands.Still = false; _seats = new[] { new Seat { C = _hands } }; Hud.Light = null; return; }
            for (int i = 0; i < 2 && _seats.Length == 2; i++) _own[i] = _own[i] == null ? null : _seats[i].C.Pad ?? _own[i];      // another pad taken up meanwhile
            var a = new StreetControls(_own[0], null); var b = new StreetControls(_own[1], a); _seats = new[] { new Seat { C = a }, new Seat { C = b } }; _hands.Still = true;
            Hud.Light = side => Versus ? _seats[side].C.Name("ignite") : _seats[0].C.Name("ignite") + " / " + _seats[1].C.Name("ignite");
        }

        string Called(InputDevice d)
        {
            if (d == null) return Hud.Text("street.controls.key"); string n = Hadaf.InputBridge.PadMapping.ProductOf(d).Trim(); if (n.Length > 15) n = n.Substring(0, 14).Trim() + "."; int same = 0, at = 0; foreach (var p in Pads()) if (Hadaf.InputBridge.PadMapping.ProductOf(p) == Hadaf.InputBridge.PadMapping.ProductOf(d)) { same++; if (p == d) at = same; } return same > 1 ? n + " " + at : n;
        }

        void Two()
        {
            string T(string k) => Hud.Text(k); var pads = Pads(); bool can = pads.Count > 0;
            // Who has what, at first and whenever a pad comes or goes: with two pads one each, with one the pad to whoever opened the page with it.
            if (pads.Count != _padsSeen) { _padsSeen = pads.Count; if (pads.Count > 1) { _own[0] = _hands.OnPad && _hands.Pad != null ? _hands.Pad : pads[0]; _own[1] = pads.Find(p => p != _own[0]); } else { _own[0] = can && _hands.OnPad ? pads[0] : null; _own[1] = can && !_hands.OnPad ? pads[0] : null; } }
            bool ok = Pick(6, out int turn); if (Hud.Locale == "ar") turn = -turn; if (ok && (_row == 3 || _row == 4)) turn = 1;
            if (turn != 0 && can && (_row == 3 || _row == 4))
            {
                int me = _row - 3; var all = new List<InputDevice> { null }; all.AddRange(pads); var was = _own[me]; int to = all.IndexOf(was); do to = (to + turn + all.Count) % all.Count; while (all.Count > 2 && all[to] == _own[1 - me]); if (_own[1 - me] == all[to]) _own[1 - me] = was; _own[me] = all[to];      // with two things in all they change hands; with more, the other's is passed over
            }
            Hud.Page(T("street.menu.two"), T(can ? "street.two.how" : "street.two.nopad"), "", _row, (T("street.two.versus"), null), (T("street.two.grow"), null), (T("street.two.together"), null), (Hud.Player(1), can ? Called(_own[0]) : "=" + Called(_own[0])), (Hud.Player(2), can ? Called(_own[1]) : "=-"), (T("street.menu.back"), null));
            if (_hands.Back || ok && _row == 5) { Front(5); return; } if (!ok || _row > 2 || !can) return;
            int way = _row + 1; Dark(() => { _two = way; if (_last < 0) _last = Random.Range(0, StreetRivals.Count); _guest = _last = (_last + 1) % StreetRivals.Count; Seats(); NewMatch(); Go(); });
        }

        // for the pad test
        public StreetControls Hands => _hands; public int Chapter => _chapter; public int Names => _story.Won; public StreetMatch Match => _m; public int LineUp => Line; public string News => _news; public StreetDaily Daily => _day; public bool Bold => _bold; public string Where => _screen.ToString(); public int Row => _row; public StreetButtons Pressed => _hands.Buttons(); public StreetButtons Heard => _hands.Buttons() & ~_seats[0].Stale; public StreetControls HandsOf(int i) => _seats[i].C; public InputDevice OwnOf(int i) => _own[i];

        void Open(Screen s) { _screen = s; _row = 0; _col = 0; }

        /// Moves the light over the rows by stick, key or mouse; true when the row is confirmed.
        bool Pick(int rows, out int turn)
        {
            var n = _hands.Nav(); turn = n.x; if (n.y != 0) _row = (_row - n.y + rows) % rows; bool ok = _hands.Ok; var mouse = Mouse.current;
            if (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 0.5f || mouse.leftButton.wasPressedThisFrame))
            {
                var p = mouse.position.ReadValue(); if (Hud.Under(new Vector2(p.x, UnityEngine.Screen.height - p.y), out int r, out int c)) { _row = r; if (_screen == Screen.Controls && c >= 0) _col = c; if (mouse.leftButton.wasPressedThisFrame) ok = true; }
            }
            return ok;
        }

        /// From here on the first page's rows are the small ones, side by side.
        const int Small = 6;
        void Title()
        {
            bool ok = Pick(9, out int turn); if (turn != 0 && _row >= Small) _row = Mathf.Clamp(_row + (Hud.Locale == "ar" ? -turn : turn), Small, 8); string T(string k) => Hud.Text(k); if (StreetReport.New != null && StreetControls.Tapped(Key.F8)) StreetReport.Open();
            Hud.Home(T("street.title"), T("street.motto"), StreetReport.New != null ? T("street.report") : T("street.about." + About[_row]), _row, Small, (T("street.menu.quick"), null), (T("street.menu.story"), "=" + _story.Won + " / " + StreetRivals.Count), (T("street.cup"), StreetPrizes.Cups > 0 ? "=" + StreetPrizes.Cups : null), (T("street.day"), StreetPrizes.DayDone ? "=" + T("street.day.is.done") : "+" + T("street.day.is.new")), (T("street.menu.grow"), null), (T("street.menu.two"), null), (T("street.menu.settings"), null), (T("street.menu.credits"), null), (T("street.menu.quit"), null));
            if (!ok) return; if (_row == 0) Team(Screen.Title, 0, Fresh); else if (_row == 1) Dark(Wall); else if (_row == 2) { _news = ""; Open(Screen.Cup); } else if (_row == 3) Open(Screen.Day); else if (_row == 4) Team(Screen.Title, 4, Grow); else if (_row == 5) { _padsSeen = -1; Open(Screen.Two); } else if (_row == 6) Open(Screen.Settings); else if (_row == 7) Open(Screen.Credits); else Application.Quit();
        }
        static readonly string[] About = { "quick", "story", "cup", "day", "grow", "two", "settings", "credits", "quit" };

        /// Back to the first page, on the row it was left from.
        void Front(int row) { Open(Screen.Title); _row = row; }

        void Settings()
        {
            bool ok = Pick(9, out int turn); if (Hud.Locale == "ar") turn = -turn; if (ok && _row < 7) turn = 1; string T(string k) => Hud.Text(k);
            if (turn != 0) switch (_row)
            {
                case 0: _level = (_level + turn + 3) % 3; PlayerPrefs.SetInt("street.level", _level); break;
                case 1: _minutes = 1 - _minutes; PlayerPrefs.SetInt("street.minutes", _minutes); break;
                case 2: _light = (_light + turn + 3) % 3; PlayerPrefs.SetInt("street.light", _light); Light(); break;
                case 3: _full = !_full; PlayerPrefs.SetInt("street.graphics", _full ? 1 : 0); Graphics(); break;
                case 4: Wide(!UnityEngine.Screen.fullScreen); break;
                case 5: StreetSound.Loud = ok ? (StreetSound.Loud + 1) % 11 : Mathf.Clamp(StreetSound.Loud + turn, 0, 10); break;
                case 6: Hud.ToggleLanguage(); break;
            }
            Hud.Page(T("street.menu.settings"), "", "", _row, (T("street.menu.level"), T("street.level." + _level)), (T("street.menu.time"), _minutes == 0 ? "2:00" : "3:00"), (T("street.menu.light"), T("street.light." + _light)), (T("street.menu.graphics"), T("street.graphics." + (_full ? 1 : 0))), (T("street.menu.screen"), T("street.screen." + (UnityEngine.Screen.fullScreen ? 1 : 0))),
                (T("street.menu.sound"), StreetSound.Loud == 0 ? T("street.sound.off") : StreetSound.Loud.ToString()), (T("street.menu.language"), T("street.menu.language.name")), (T("street.menu.controls"), null), (T("street.menu.back"), null));
            if (_hands.Back || ok && _row == 8) Front(6); else if (ok && _row == 7) { _behind = Screen.Settings; Open(Screen.Controls); }
        }
        static void Wide(bool all) { var d = UnityEngine.Screen.currentResolution; if (all) UnityEngine.Screen.SetResolution(d.width, d.height, FullScreenMode.FullScreenWindow); else UnityEngine.Screen.SetResolution(d.width * 3 / 4, d.height * 3 / 4, FullScreenMode.Windowed); }

        void Credits() { bool ok = Pick(1, out _); Hud.Page(Hud.Text("street.menu.credits"), Hud.Text("street.credits"), "", _row, (Hud.Text("street.menu.back"), null)); if (ok || _hands.Back) Front(7); }

        // ------------------------------------------------------------------ behind the first pages two sides play by themselves
        bool _show; bool Showing => _show && (_screen == Screen.Title || _screen == Screen.Settings || _screen == Screen.Credits || _screen == Screen.Two || _screen == Screen.Team || _screen == Screen.Cup || _screen == Screen.Day || _screen == Screen.Controls); float _cut = 99f; int _seat; Vector3 _eye;
        void Exhibit(float real)
        {
            _acc += real * Tempo; const double tick = 1.0 / StreetMatch.Hz;
            while (_acc >= tick)
            {
                _acc -= tick; _m.Step(default, default); View.Capture();
                for (; _seen < _m.Events.Count; _seen++) { var e = _m.Events[_seen]; if (e.Type == StreetEventType.Goal) View.Roof.Net(StreetView.U(e.Pos), StreetView.U(_m.Ball.Vel)); }
            }
            if (_m.Phase == StreetPhase.Over && (_resultWait += real) > 6f) NewMatch(true);
        }

        /// Three seats by turns, a dip into the dark between them; what is watched stands beside the list, not under it.
        void Sit(float dt)
        {
            const float Long = 15f; bool cut = (_cut += dt) > Long; if (cut) { _cut = 0f; _seat = (_seat + 1) % 3; }
            float hl = _m.HalfLength, hw = _m.HalfWidth, sway = Mathf.Sin(Time.unscaledTime * 0.13f); var ball = View.Ball.position; ball.y = 0.9f; _focus = cut ? ball : Vector3.Lerp(_focus, ball, 1f - Mathf.Exp(-dt * 2.2f)); Vector3 from; float fov;
            switch (_seat)
            {
                case 0: from = new Vector3(Mathf.Clamp(_focus.x * 0.6f, -hl + 4f, hl - 4f) + sway, 2.1f, -hw - 1.5f); fov = 44f; break;
                case 1: from = new Vector3(sway * 7f, 7.2f, -hw - 8f); fov = 40f; break;
                default: from = new Vector3(-hl + 1f, 2.9f, sway * 2.5f); fov = 50f; break;
            }
            _eye = cut ? from : Vector3.Lerp(_eye, from, 1f - Mathf.Exp(-dt * 2f)); Cam.transform.SetPositionAndRotation(_eye, Aside(_eye, _focus)); Cam.fieldOfView = fov; View.Clear(_eye); _dip = Mathf.Max(1f - _cut / 0.6f, 1f - (Long - _cut) / 0.4f);
        }
        Quaternion Aside(Vector3 from, Vector3 at) => Quaternion.LookRotation(at - from) * Quaternion.Euler(0f, Hud.Locale == "ar" ? 11f : -11f, 0f);

        void Paused()
        {
            if (_inCup)
            {
                bool yes = Pick(3, out _); string C(string k) => Hud.Text(k); if (_row != 2) _sure = false; Hud.Page(C("street.paused"), Hud.Score(_m), Hud.Help(), _row, (C("street.menu.resume"), null), (C("street.menu.controls"), null), (C(_sure ? "street.cup.sure" : "street.cup.leave"), null));
                if (_hands.Back || _hands.Resume || yes && _row == 0) { _sure = false; Go(); } else if (yes && _row == 1) { _behind = Screen.Pause; Open(Screen.Controls); } else if (yes && !_sure) _sure = true; else if (yes) { _sure = false; if (_m.Phase == StreetPhase.Over) { if (_m.Winner < 2) CupOver(_m.Winner == 0 ? 1 : 0, _m.Winner == 0 ? 0 : 1); } else CupOver(0, 3); Dark(() => { _inCup = false; Home(); Open(Screen.Cup); }); } return;
            }
            bool ok = Pick(4, out _); string T(string k) => Hud.Text(k); Hud.Page(T("street.paused"), Hud.Score(_m), Hud.Help(), _row, (T("street.menu.resume"), null), (T("street.menu.new"), null), (T("street.menu.controls"), null), (T("street.menu.home"), null));
            if (_hands.Back || _hands.Resume) { Go(); return; } if (!ok) return; if (_row == 0) Go(); else if (_row == 1) Dark(Fresh); else if (_row == 2) { _behind = Screen.Pause; Open(Screen.Controls); } else Dark(Home);
        }

        /// The figures of the match, and who comes to the next.
        string Figures() { if (Versus) return Hud.Stats(_m); var c = View.Roof.Crowd; var (us, them) = c.Expect(StreetFans.Now / 100f); return Hud.Stats(_m) + "\n" + Hud.Fans(us, us - c.Us, them, them - c.Them); }

        string _figures;
        void Result()
        {
            _figures ??= Figures();
            Linger(); if (_day != null)
            {
                bool yes = Pick(2, out _); Hud.Page(T2(_dayWell ? "street.day.won" : "street.day.lost"), Hud.Task(_day) + (_news == "" ? "" : "\n" + _news), Hud.Days(StreetPrizes.Streak, StreetPrizes.Days), _row, (T2("street.menu.again"), null), (T2("street.menu.home"), null));
                if (yes && _row == 0) Dark(Fresh); else if (yes || _hands.Back) Dark(Home); return;
            }
            if (_inCup)
            {
                bool on = Pick(1, out _), draw = _m.Winner > 1; bool cup = StreetPrizes.Cup.Champion == 0; string all = cup ? _news.Substring(Mathf.Min(_news.Length, _news.IndexOf('\n') + 1)) : _news, news = all == "" || cup && !_news.Contains("\n") ? "" : "\n" + all; Hud.Page(cup ? Hud.Text("street.cup.ours") : Hud.Outcome(_m), Hud.Final(_m) + (draw ? "\n" + Hud.Text("street.cup.draw") : news), _figures, _row, (Hud.Text(draw ? "street.menu.again" : "street.story.on"), null));
                if (on || _hands.Back) { if (draw) Dark(Fresh); else { _inCup = false; Open(Screen.Cup); } } return;
            }
            if (_chapter >= 0 && _m.Winner == 0) { bool on = Pick(1, out _); Hud.Page(Hud.Outcome(_m), Hud.Final(_m), _figures, _row, (Hud.Text("street.story.on"), null)); if (on || _hands.Back) { NewMatch(); int c = _chapter; Scene(StreetScenes.After(c, _story.Loud), () => Tell(c, true)); } return; }
            var again = (Hud.Text("street.menu.again"), (string)null); var home = (Hud.Text("street.menu.home"), (string)null); bool ok = Pick(_two > 0 ? 2 : 3, out _);
            if (_two > 0) Hud.Page(Hud.Outcome(_m), Hud.Final(_m), _figures, _row, again, home); else Hud.Page(Hud.Outcome(_m), Hud.Final(_m), _figures, _row, again, (Hud.Text("street.team"), null), home);
            if (ok && _row == 1 && _two == 0) Team(Screen.Result, 1, Fresh); else if (ok && _row == 0) Dark(Fresh); else if (ok || _hands.Back) Dark(_chapter >= 0 ? Wall : (System.Action)Home);
        }

        void Choose()
        {
            int ways = StreetControls.Ways.Length, n = ways + StreetControls.Actions.Length;
            if (_hands.Asking != null) { _hands.Listen(); _asked = true; }
            else if (_asked) { if (_hands.Buttons() == 0 && !_hands.Pause) _asked = false; }     // the button just chosen is not also a confirmation
            else
            {
                bool ok = Pick(n + 2, out int turn); if (turn != 0) _col = Hud.Locale == "ar" ? (turn < 0 ? 1 : 0) : (turn > 0 ? 1 : 0);
                if (_hands.Back || ok && _row == n + 1) { Open(_behind); if (_behind == Screen.Settings) _row = 7; return; }
                if (ok && _row == n) _hands.Reset(); else if (ok) _hands.Ask(_col == 1 && _row < ways ? "up" : _row < ways ? StreetControls.Ways[_row] : StreetControls.Actions[_row - ways], _col == 1);
            }
            Hud.Controls(_hands, _row, _col);
        }
        bool _asked;

        void Update()
        {
            _pace.Near(View.Nearest(Cam.transform.position)); _pace.Frame(Time.unscaledDeltaTime); float real = Mathf.Min(Time.unscaledDeltaTime, 0.1f); if (_turns != null) real = Turns(real); if (_film) real = 1f / StreetMatch.Hz; _hands.Begin(real); if (_two > 0) foreach (var q in _seats) q.C.Begin(real); if (StreetControls.Tapped(Key.F9)) Hud.ToggleLanguage(); if (StreetControls.Tapped(Key.F10)) Application.Quit();
            if (!Shut(real)) {
            Hud.Turn((int)_screen + (_screen == Screen.Talk ? 100 * (_chapter + 2) + (_told ? 10000 : 0) : 0), Deep(_screen) >= Deep(_shown)); _shown = _screen;
            switch (_screen)
            {
                case Screen.Title: Title(); break;
                case Screen.Settings: Settings(); break;
                case Screen.Credits: Credits(); break;
                case Screen.Two: Two(); break;
                case Screen.Team: Team(); break;
                case Screen.Cup: Cup(); break;
                case Screen.Day: Day(); break;
                case Screen.Play: if ((_hands.Pause || _two > 0 && System.Array.Exists(_seats, q => q.C.Pause)) && _shots == null) { _hands.Still = false; Open(Screen.Pause); } else if (!_faces) Advance(real); break;
                case Screen.Replay: Again(real); break;
                case Screen.Pause: Paused(); break;
                case Screen.Controls: Choose(); break;
                case Screen.Result: Result(); break;
                case Screen.Story: Chapters(); break;
                case Screen.Talk: Talk(); break;
                case Screen.Scene: Say(real); break;
                case Screen.Ask: Ask(real); break;
            } }
            if (Showing) Exhibit(real);
            bool replay = _screen == Screen.Replay; Moments(real); View.Roof.Sway(replay ? real * 0.5f : real); View.Render((float)(_acc * StreetMatch.Hz), _demo || replay || _show || Speaking || _screen == Screen.Talk ? 0 : _seats.Length, Cam, _lit); if (Showing) Sit(real); else { _dip = 0f; if (replay) Film(real); else Shoot(real); } Glide(real); View.Roof.Crowd.Follow(View.Ball.position, _m.T.Length * 0.5f, real); _look.Meter(_m.Haiba, _lit, _m.T.Length * 0.5f, StreetView.Us, StreetStory.SignOf(Place), real); _look.Frame(View.Spot); if (_maps && Time.frameCount == 400) { _look.Save(_shots); ScreenCapture.CaptureScreenshot(Path.Combine(_shots, "now.png")); } if (_film) _film.Frame(_m, View); Hud.Show(_m, _screen == Screen.Play, real, replay); Mine(); Hud.Task(_day != null && _screen == Screen.Play ? Hud.Task(_day) + (_day.Need > 1 ? "   " + Bidi.Isolate(_day.Count(_m) + " / " + _day.Need) : "") : null, _dayEnd >= 0f && _dayWell); if (_screen == Screen.Play && _two == 0) _lesson.Frame(_m, _hands.Stick(), _hands.Buttons(), real); if (_two == 0) Hud.Teach(_screen == Screen.Play && _m.Phase == StreetPhase.Play ? _lesson.Line : null, _lesson.Well); else Hud.Say(_screen == Screen.Play && _m.Tick < 7 * StreetMatch.Hz ? _whose ??= Whose() : null); Sound.Mix(_m, _screen == Screen.Play || replay, real);
            if (!_story.Keep() || _written != Hud.Locale) { _written = Hud.Locale; _story.Write(Hud.Text, _written == "ar"); }
            if (_ui != null) Tour(real);
            if (_stop > 0f && _shots != null && (_stop -= Time.unscaledDeltaTime) <= 0f) Report();                       // -stop N: the figures after N seconds, wherever the match is
        }

        // ------------------------------------------------------------------ the goal again
        // The match is a pure function of its seed and what was pressed: a second one, some seconds behind, is the replay.
        const int Lag = 240, From = 160; StreetMatch _past; readonly Queue<(StreetInput, StreetInput)> _tape = new Queue<(StreetInput, StreetInput)>(); int _seenPast, _left, _angle, _caught; float _t;

        void Remember(StreetInput i, StreetInput j) { if (_two == 0) _all.Add(i); _tape.Enqueue((i, j)); if (_tape.Count > Lag) Behind(); _seenPast = _past.Events.Count; }

        void Behind() { var (i, j) = _tape.Dequeue(); _past.Step(i, j); }
        string _whose; string Whose() => Hud.Who(1, Called(_own[0]), StreetView.Us) + "\u00A0\u00A0\u00A0\u2022\u00A0\u00A0\u00A0" + Hud.Who(2, Called(_own[1]), Second);

        // The last match and the one before, as pressed, on this computer only (persistent data, last-match.haiba): played again in the simulation they show
        // what a button did when someone says it does nothing. Read by the test Every_press_of_a_kept_match.
        readonly List<StreetInput> _all = new List<StreetInput>(); ulong _seed;
        void Keep()
        {
            if (_all.Count > 300 && _shots == null && _ui == null && !_demo && (!CommandLine.Current.Has("padtest") || CommandLine.Current.Has("keep")))
                try
                {
                    string f = Path.Combine(Application.persistentDataPath, "last-match.haiba"), before = Path.Combine(Application.persistentDataPath, "match-before.haiba"); if (File.Exists(f)) File.Copy(f, before, true);
                    using (var w = new BinaryWriter(File.Create(f))) { w.Write(_seed); w.Write(_level0); w.Write(_m.T.MatchSeconds); w.Write(_m.T.StartHaiba); foreach (var i in _all) { w.Write(i.MoveX); w.Write(i.MoveZ); w.Write((int)i.Held); } }
                }
                catch (System.Exception e) { Debug.LogWarning("HADAF_KEEP " + e.Message); }
            _all.Clear();
        }
        int _level0;
        void OnApplicationQuit() => Keep();

        void Replay() { _screen = Screen.Replay; _left = Lag - From + 56; _t = 0f; _acc = 0; _angle++; Hush(); View.Bind(_past); View.Hot = false; }

        void Again(float real)
        {
            // At full pace up to the strike, then slowly, to see it go in.
            bool flying = _past.Owner < 0 && _past.Ball.Vel.Length > 15f || View.Roof.Caught; _speed = Mathf.MoveTowards(_speed, flying ? 0.34f : 0.85f, real * 4f); _acc += real * _speed; _t += real; const double tick = 1.0 / StreetMatch.Hz;
            while (_acc >= tick && _left > 0)
            {
                _acc -= tick; _left--; Behind(); View.Capture();
                for (; _seenPast < _past.Events.Count; _seenPast++) { var e = _past.Events[_seenPast]; if (e.Type == StreetEventType.Shot || e.Type == StreetEventType.Goal) Sound.On(e); if (e.Type == StreetEventType.Sweet) View.Hot = true; if (e.Type == StreetEventType.Goal) { View.Roof.Net(StreetView.U(e.Pos), StreetView.U(_past.Ball.Vel)); View.Sparks(StreetView.U(e.Pos), 40); Snap("replaygoal"); } if (e.Type == StreetEventType.Shot) Snap("replayshot"); }
            }
            if (_shots != null && View.Roof.Caught && ++_caught % 14 == 0 && _caught < 60) Snap("replaynet"); else if (!View.Roof.Caught) _caught = 0;
            if (_left > 0 && (_shots != null || _t < 0.3f || !_hands.AnyAction && !(_two > 0 && System.Array.Exists(_seats, q => q.C.AnyAction)))) return;
            View.Bind(_m); View.Hot = false; _acc = 0; _speed = 1f; _screen = Screen.Play; Hush(); _focus = Vector3.zero;
        }

        /// Three places to see it from, by turns: low beside the play, from behind the net, and over the shoulder of the man.
        void Film(float dt)
        {
            float g = Mathf.Sign(_m.Ball.Pos.X == 0f ? 1f : _goalAt.x), hl = _m.HalfLength; var ball = View.Ball.position; Vector3 from, at; float fov;
            switch (_angle % 3)
            {
                case 0: at = Vector3.Lerp(ball, new Vector3(g * hl, 1f, 0f), 0.25f); from = new Vector3(Mathf.Lerp(ball.x, g * hl, 0.35f) - g * 2.5f, 1.35f, Mathf.Max(-_m.HalfWidth + 0.8f, ball.z - 6.5f)); fov = 46f; break;
                case 1: at = Vector3.Lerp(ball, new Vector3(g * (hl - 5f), 0.8f, 0f), 0.35f); from = new Vector3(g * (hl + 2.1f), 1.9f, Mathf.Clamp(-ball.z * 0.25f, -1.2f, 1.2f)); fov = 58f; break;
                default: at = Vector3.Lerp(ball, new Vector3(g * hl, 1f, 0f), 0.45f); from = ball + new Vector3(-g * 5.5f, 2.3f, ball.z > 0f ? -1.8f : 1.8f); from.z = Mathf.Clamp(from.z, -_m.HalfWidth + 0.5f, _m.HalfWidth - 0.5f); from.x = Mathf.Clamp(from.x, -hl + 0.5f, hl - 0.5f); from.y = 2.4f; fov = 50f; break;
            }
            at.y = Mathf.Max(0.7f, at.y); float k = _t < 0.05f ? 1f : 1f - Mathf.Exp(-dt * 5f); _from = Vector3.Lerp(_from, from, k); _to = Vector3.Lerp(_to, at, k); Cam.transform.SetPositionAndRotation(_from, Quaternion.LookRotation(_to - _from)); Cam.fieldOfView = fov; View.Clear(_from);
        }
        Vector3 _from, _to, _goalAt;

        // ------------------------------------------------------------------ -ui DIR: a picture of every panel, for checking
        string _ui; int _step; float _wait;
        void Tour(float dt)
        {
            if ((_wait -= dt) > 0f) return; _wait = 0.7f; string[] names = { "title_ar", "controls_ar", "ask_ar", "pause_ar", "night", "midday", "title_en", "controls_en", "story_ar", "talk_ar", "end_ar", "settings_ar", "credits_ar", "settings_en", "seat_en", "two_en", "team_en", "two_ar", "team_ar", "talk2_ar", "cup_ar", "cup2_ar", "cup3_ar", "cup4_ar", "day_ar", "start_ar", "sea_ar", "ours_ar", "ask_ar2", "ask_en", "market", "hill", "citadel", "light", "quiet", "loud" };
            if (_step > 0 && _step <= names.Length) ScreenCapture.CaptureScreenshot(Path.Combine(_ui, names[_step - 1] + ".png")); _uiNext = _step++; StartCoroutine(Turn());
        }
        int _uiNext;

        // ------------------------------------------------------------------ -turns DIR: every frame of the way through the pages, thirty to the second; -turns time: how long the frames take
        readonly string _turns = CommandLine.Current.Get("turns", null); int _turnFrame; readonly List<float> _turnMs = new List<float>();
        float Turns(float real)
        {
            bool time = _turns == "time"; int each = time ? 90 : 20, f = _turnFrame++ - (time ? 300 : 30); if (f < 0) return time ? real : 1f / 30f; if (time && f > 0) _turnMs.Add(Time.unscaledDeltaTime * 1000f);
            if (f % each == 0) switch (f / each)
            {
                case 0: Open(Screen.Settings); break; case 1: _behind = Screen.Settings; Open(Screen.Controls); break; case 2: Open(Screen.Settings); break; case 3: Front(6); break; case 4: Dark(Wall); break; case 5: Dark(() => Tell(3, false)); break; case 6: Dark(Home); break; case 7: Dark(Fresh); break; case 8: Open(Screen.Pause); break; case 9: _behind = Screen.Pause; Open(Screen.Controls); break; case 10: Open(Screen.Pause); break; case 11: Go(); break;
                default: if (time) { var s = new List<float>(_turnMs); s.Sort(); int late = 0; foreach (float x in s) if (x > 33.4f) late++; var worst = new List<string>(); for (int i = 0; i < _turnMs.Count; i++) if (_turnMs[i] > 33.4f) worst.Add($"{i / each}:{i % each}={_turnMs[i]:0}"); Debug.Log($"HADAF_BENCH turns frames {s.Count} median {s[s.Count / 2]:0.0} ms, 95% {s[s.Count * 95 / 100]:0.0}, 99% {s[s.Count * 99 / 100]:0.0}, worst {s[s.Count - 1]:0.0}, over two refreshes {late} ({string.Join(" ", worst)})"); } Application.Quit(); break;
            }
            if (time) return real; ScreenCapture.CaptureScreenshot(Path.Combine(_turns, f.ToString("000") + ".png")); return 1f / 30f;
        }
        System.Collections.IEnumerator Turn()
        {
            yield return null; yield return null;
            switch (_uiNext)
            {
                case 0: if (Hud.Locale != "ar") Hud.ToggleLanguage(); Open(Screen.Title); break; case 1: _behind = Screen.Title; Open(Screen.Controls); _row = 5; _col = 1; break; case 2: _hands.Ask("shoot", _hands.Pad != null); break; case 3: _hands.StopAsking(); Open(Screen.Pause); break;
                case 4: _light = 1; Light(); Go(); break; case 5: _light = 2; Light(); break; case 6: _light = 0; Light(); Hud.ToggleLanguage(); Open(Screen.Title); break; case 7: Open(Screen.Controls); break; case 8: Hud.ToggleLanguage(); Wall(); break; case 9: Tell(3, false); break; case 10: Tell(4, true); break; case 11: Home(); Open(Screen.Settings); break; case 12: Open(Screen.Credits); break; case 13: Hud.ToggleLanguage(); Open(Screen.Settings); break; case 14: Front(2); _cut = 99f; break; case 15: Open(Screen.Two); break; case 16: Team(Screen.Title, 0, Fresh); _row = 3; break; case 17: Hud.ToggleLanguage(); Open(Screen.Two); _row = 2; break; case 18: Team(Screen.Title, 0, Fresh); _row = 2; break; case 19: Tell(0, false); break; case 20: Home(); StreetPrizes.Put(new StreetCup(7)); Open(Screen.Cup); break; case 21: CupOver(3, 1); break; case 22: CupOver(2, 0); CupOver(4, 2); break; case 23: break; case 24: Home(); Open(Screen.Day); break; case 25: Meet(0); break; case 26: Next(4); break; case 27: Next(5); break; case 28: Quiet(); Asked(); break; case 29: Hud.ToggleLanguage(); break; case 30: Hud.ToggleLanguage(); Meet(1); break; case 31: Meet(2); break; case 32: Meet(3); break; case 33: Meet(4); Next(2); break; case 34: Scene(StreetScenes.After(4, false), Home); break; case 35: Scene(StreetScenes.After(4, true), Home); Next(2); break; default: Application.Quit(); break;
            }
        }

        void Go() { if (_two > 0) { Seats(); _whose = null; } _screen = Screen.Play; Hush(); }

        /// How fast a match is played. All of it together, so nothing between the sides changes; asked for by the user after part 11.
        const float Tempo = 0.9f;
        void Advance(float real)
        {
            foreach (var q in _seats) q.Latched |= q.Buttons(); _slow = Mathf.Max(0f, _slow - real); _speed = Mathf.MoveTowards(_speed, _slow > 0f ? 0.3f : 1f, real * (_slow > 0f ? 30f : 7f));
            _acc += real * _speed * Tempo; const double tick = 1.0 / StreetMatch.Hz;
            while (_acc >= tick)
            {
                _acc -= tick; if (_drill && _film) _film.Drill(_m); var one = Pressing(0); var two = _seats.Length > 1 ? Pressing(1) : default; _m.Step(one, two); Remember(one, two); if (_walk && _film) _film.Walk(_m); View.Capture();
                for (; _seen < _m.Events.Count; _seen++) On(_m.Events[_seen]); DayTick();
                if (_m.Phase == StreetPhase.Goal && (_m.PhaseTicks == 30 || _m.PhaseTicks == 52 || _m.PhaseTicks == 75 || _m.PhaseTicks == 135)) Snap("party" + _m.Party); if (_m.Phase == StreetPhase.Over && (_m.PhaseTicks == 85 || _m.PhaseTicks == 170)) Snap("over");
                if (_m.Phase == StreetPhase.Goal && _m.PhaseTicks == From && _tape.Count >= Lag && !_film) { Replay(); return; }
            }
            if (_day != null) { if (_dayEnd >= 0f && (_dayEnd += real) > 1.6f) { _hands.Still = false; Open(Screen.Result); } return; }
            if (_m.Phase == StreetPhase.Over && (_resultWait += real) > (_m.Winner > 1 ? 1.6f : 3.2f)) { if (_chapter >= 0 && _m.Winner == 0 && !_demo) { _story.Said(_chapter, _bold); if (_story.Win(_chapter)) _written = null; } if (!_drill && !Versus) StreetFans.Judge(_m, _chapter >= 0 && _bold); if (_inCup && _m.Winner < 2 && !_demo) CupOver(Mathf.Max(_m.Score[0], _m.Winner == 0 ? _m.Score[1] + 1 : 0), Mathf.Max(_m.Score[1], _m.Winner == 1 ? _m.Score[0] + 1 : 0)); if (StreetPrizes.Cup?.Champion == 0 && _inCup) { var hero = StreetView.U(_m.Players[_m.Hero].Pos); View.Cup(new Vector3(hero.x + (Hud.Locale == "ar" ? -1.25f : 1.25f), 0f, hero.z - 0.9f)); } _hands.Still = false; _figures = null; if (_chapter >= 0 && _m.Winner == 1 && !_demo && _shots == null) Scene(StreetScenes.Lost(_bold), () => Open(Screen.Result)); else Open(Screen.Result); if (_shots != null) Report(); }
            if (_shots != null) { if (_opened <= 0f) { _opened = Time.realtimeSinceStartup; _swept = System.GC.CollectionCount(0); } else _frames.Add(Time.unscaledDeltaTime); _nextShot -= real; if (_nextShot <= 0f) { _nextShot = 6f; Snap("time"); } }
        }

        /// What one of them does this tick.
        StreetInput Pressing(int hand)
        {
            var q = _seats[hand]; int side = _m.SideOf(hand); var s = q.C.Stick(); var now = StreetInput.From(s.x, s.y, q.Latched | q.Buttons()); q.Latched = 0; bool light = (now.Held & StreetButtons.Ignite) != 0;
            if (light && !q.Light && _m.Phase == StreetPhase.Play && _m.ReadySide != side && _m.LitSide < 0) Hud.NotYet(side); q.Light = light; return now;
        }

        void On(StreetEvent e)
        {
            Sound.On(e); _lesson.On(e); if (_film) _film.On(e); Feel(e); var at = StreetView.U(e.Pos); bool us = e.Side == 0 || _demo || Versus; Color c = e.Side == 1 ? Color.Lerp(StreetStory.SignOf(Place), Color.white, 0.35f) : StreetView.Us;
            switch (e.Type)
            {
                case StreetEventType.Goal: Hud.Pop(e.Value > 1f ? "street.pop.double" : e.Player >= 0 ? "street.pop.goal.by" : "street.pop.goal", c, 2.2f, e.Player >= 0 ? StreetSquad.Name(e.Player, Place, _four) : null); _slow = 0.5f; _shake = 0.35f; _goalAt = at; View.Roof.Net(at, StreetView.U(_m.Ball.Vel)); View.Sparks(at, 60); View.Paper(StreetView.U(_m.Players[e.Player >= 0 ? e.Player : 0].Pos) + Vector3.up * 4f, e.Side == 0 ? StreetView.Us : StreetStory.SignOf(Place), 160); View.Roof.Crowd?.Cheer(e.Side, 4f); Snap("goal"); break;
                case StreetEventType.Nutmeg: Hud.Flash(e.Side); Hud.Pop("street.pop.nutmeg", c, 1.2f); _slow = 0.18f; View.Sparks(at, 14); Snap("nutmeg"); break;
                case StreetEventType.Beaten: Hud.Flash(e.Side); if (us) Hud.Pop("street.pop.beaten", c, 0.8f); Snap("beaten"); break;
                // Beaten and Nutmeg speak for the first two; the roll and the drag back when a tackle goes by them.
                case StreetEventType.Fooled: Hud.Flash(e.Side); View.Dust(new Vector3(at.x, 0.05f, at.z), 4); if (us && e.Value >= (float)StreetTrick.Side) Hud.Pop(e.Value > (float)StreetTrick.Side ? "street.pop.drag" : "street.pop.roll", c, 0.8f); Snap("fooled"); break;
                case StreetEventType.Shut: Hud.Flash(e.Side); Hud.Pop("street.pop.shut", c, 0.8f); View.Dust(new Vector3(at.x, 0.05f, at.z), 5); Snap("shut"); break;
                case StreetEventType.WallPass: Hud.Flash(e.Side); if (us) Hud.Pop("street.pop.wall", c, 0.8f); Snap("wall"); break;
                case StreetEventType.OneTouch: Hud.Flash(e.Side); break;
                case StreetEventType.TackleWon: Hud.Flash(e.Side); View.Dust(at, 8); if (us && !_demo) Hud.Pop("street.pop.tackle", c, 0.6f); Snap("tackle"); break;
                case StreetEventType.Save: View.Rue(_shooter); _shooter = -1; _shake = 0.12f; if (e.Value > 15f) Hud.Pop("street.pop.save", c, 0.9f); Snap("save"); break;
                case StreetEventType.Sweet: View.Hot = true; View.Sparks(at, 26); _shake = 0.16f; _punch = 1f; if (us) Hud.Pop("street.pop.sweet", c, 0.8f); Snap("sweet"); break;
                case StreetEventType.Volley: Hud.Flash(e.Side); if (us) Hud.Pop("street.pop.volley", c, 0.9f); _slow = 0.16f; Snap("volley"); break;
                case StreetEventType.Lob: Snap("lob"); break;
                case StreetEventType.Shot: _shooter = e.Player; _shake = Mathf.Max(_shake, 0.06f); View.Dust(new Vector3(at.x, 0.05f, at.z), 5); Snap("shot"); break;
                case StreetEventType.Bump: { var hurt = _m.Players[e.Player]; StreetPlayer by = null; foreach (var q in _m.Players) if (q.Side != e.Side && (by == null || (q.Pos - hurt.Pos).Length < (by.Pos - hurt.Pos).Length)) by = q; var way = StreetView.U(hurt.Pos - by.Pos); View.Hit(hurt.Id, way, e.Value * 1.7f); View.Hit(by.Id, -way, e.Value * 0.8f); if (e.Value > 4f) { View.Dust(StreetView.U(hurt.Pos), 4); Snap("bump"); } break; }
                case StreetEventType.Block: View.Hit(e.Player, StreetView.U(_m.Players[e.Player].Pos) - new Vector3(at.x, 0f, at.z), e.Value); View.Dust(at, e.Value > 10f ? 7 : 3); if (e.Value > 12f) _shake = Mathf.Max(_shake, 0.09f); if (e.Value > 9f) Snap("block"); break;
                case StreetEventType.Catch: Snap("catch"); break;
                case StreetEventType.Post: View.Rue(_shooter); _shooter = -1; _shake = 0.25f; View.Sparks(at, 12); break;
                case StreetEventType.WallBounce: if (Mathf.Abs(e.Pos.X) > _m.HalfLength - 0.5f) View.Rue(_shooter); _shooter = -1; if (e.Value > 7f) { _shake = Mathf.Max(_shake, 0.05f); View.Dust(at, 5); } break;
                case StreetEventType.Ignite: Hud.Pop("street.pop.ignite", c, 1.6f); _slow = 0.45f; _shake = 0.3f; View.Sparks(at, 80); View.Roof.Crowd?.Cheer(e.Side, 9f); Snap("ignite"); break;
                case StreetEventType.Joins: Hud.Pop("street.pop.joins", c, 1.4f, StreetSquad.Name(e.Player, Place, _four)); View.Roof.Crowd?.Cheer(e.Side, 3.5f); View.Face(e.Player).Shout(1.2f); View.Dust(new Vector3(at.x, 0.05f, _m.HalfWidth - 1.2f), 6); Snap("joins"); break;
                case StreetEventType.LastMinute: Hud.Pop("street.pop.minute", Color.white, 1.4f); if (_chapter >= 0 && !_demo) { var l = StreetScenes.Late(_m); Hud.Speak(StreetSquad.Name(l.Who, _chapter, _four), l.Key, StreetView.Us, 4f); } break;
                case StreetEventType.GoldenGoal: Hud.Pop("street.pop.golden", Color.white, 2f); break;
            }
        }

        /// Who takes it badly, and who shouts for joy.
        void Feel(StreetEvent e)
        {
            switch (e.Type)
            {
                case StreetEventType.Bump: if (e.Value > 3.5f) View.Face(e.Player)?.Cross(1.6f); break;
                case StreetEventType.TackleMissed: View.Face(e.Player)?.Cross(1.3f); break;
                case StreetEventType.Save: case StreetEventType.Post: case StreetEventType.Block: View.Face(_shooter)?.Cross(1.8f); break;
                case StreetEventType.Nutmeg: case StreetEventType.Sweet: View.Face(e.Player)?.Shout(0.9f); break;
                case StreetEventType.Ignite: foreach (var q in _m.Players) if (q.Side == e.Side) View.Face(q.Id).Shout(1.4f); break;
            }
        }

        /// -faces (with -demo -shots): each man still and from close by, turned to the light: from the front, from the side a little, glad, angry.
        float _facing; readonly bool _faces = CommandLine.Current.Has("faces"), _figure = CommandLine.Current.Has("figure"); int _worn = -1;
        void Faces()
        {
            _facing += Mathf.Min(Time.unscaledDeltaTime, 0.04f); Hud.gameObject.SetActive(false); int n = (int)(_facing / 0.5f) - 4; if (n < 0) return; string one = CommandLine.Current.Get("man", ""); int who = one != "" ? int.Parse(one) : n / 4 % StreetMatch.Count, look = n % 4; if (n >= 40) { Application.Quit(); return; }
            var f = View.Face(who); f.Force = true; f.Forced = look == 2 ? new StreetFace.Look { Jaw = 1f, Smile = 0.75f, Up = 0.6f, Teeth = 1f, Narrow = 0.3f } : look == 3 ? new StreetFace.Look { Jaw = 0.5f, Angry = 1f, Teeth = 1f, Narrow = 0.2f } : default;
            var h = View.Head(who); var light = Quaternion.Euler(0f, 35f, 0f) * Vector3.ProjectOnPlane(-View.Roof.Sun.transform.forward, Vector3.up).normalized; View.Turn(who, light); View.Level(who); f.Frame(_m, _m.Players[who], -1, 0f, Mathf.Min(Time.unscaledDeltaTime, 0.04f)); var at = h.position + Vector3.up * 0.09f; var from = at + Quaternion.Euler(0f, look == 1 ? -42f : 0f, 0f) * light * 0.85f + Vector3.up * 0.02f; Cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from)); Cam.fieldOfView = 26f; Cam.nearClipPlane = 0.05f;
            if (_figure) { at = View.Head(who).position; at.y = 0.98f; from = at + Quaternion.Euler(0f, new[] { 0f, -42f, -90f, 180f }[look], 0f) * Vector3.ProjectOnPlane(-at, Vector3.up).normalized * 4.2f + Vector3.up * 0.25f; Cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from)); f.Forced = default; }   // the whole man, from four sides
            if (n != _worn && _facing - (n + 4) * 0.5f > 0.34f) { _worn = n; ScreenCapture.CaptureScreenshot(Path.Combine(_shots, one != "" ? $"man{n:00}.png" : $"face{who}_{look}.png")); }
        }

        /// The roof goes dark round a spotlight while a side's haiba is lit.
        void Moments(float dt)
        {
            _lit = Mathf.MoveTowards(_lit, _m.LitSide >= 0 ? 1f : 0f, dt * 2.5f); float k = _lit; View.Roof.Sun.intensity = Mathf.Lerp(_sun, 0.62f, k);
            RenderSettings.ambientSkyColor = Color.Lerp(_sky, _sky * new Color(0.55f, 0.56f, 0.8f), k); RenderSettings.ambientEquatorColor = Color.Lerp(_eq, _eq * new Color(0.52f, 0.5f, 0.85f), k); RenderSettings.ambientGroundColor = Color.Lerp(_gr, new Color(0.17f, 0.15f, 0.24f), k);
            View.Roof.Bulbs.SetColor("_BaseColor", new Color(2.4f, 1.7f, 0.9f) * _look.Bulbs * (1f + k * (1.2f + Mathf.Sin(Time.unscaledTime * 9f))));
        }

        // ------------------------------------------------------------------ the eye between two pages
        Screen _shown; static int Deep(Screen s) => s == Screen.Title || s == Screen.Play || s == Screen.Pause || s == Screen.Result ? 0 : s == Screen.Controls ? 3 : s == Screen.Team || s == Screen.Talk ? 2 : 1;
        /// Something else is to be looked at: the dark comes down over the roof, not over the page, and only then is the work done that may take a moment.
        void Dark(System.Action then) { if (_after != null) return; _after = then; _drop = 0f; }
        System.Action _after; float _drop;
        bool Shut(float dt)
        {
            if (_after == null) return false; if (_drop < 1f) { _drop = Mathf.Min(1f, _drop + dt / 0.13f); return true; }
            var then = _after; _after = null; _drop = 0f; then(); _veil = 1.25f; return true;
        }
        float _dip, _veil, _glide = 1f; int _sight = -1; Screen _seen1; StreetMatch _sightOf; Vector3 _gAt; Quaternion _gTurn; float _gFov; Vector3 _lAt; Quaternion _lTurn; float _lFov;
        /// What is looked at: the same thing on two pages and the eye goes over, another thing and it comes up out of the dark.
        int Sight => Showing ? 0 : _screen == Screen.Replay ? 5 : Speaking ? 4 : _out || _screen == Screen.Talk && !_told ? 2 : _screen == Screen.Story || _screen == Screen.Talk ? 1 : 3;
        void Glide(float dt)
        {
            int s = Sight; var t = Cam.transform; bool other = s != _sight || s != 0 && _m != _sightOf;
            if (_sight >= 0 && !_demo && s != 5 && _sight != 5) { if (other) { _veil = Mathf.Max(_veil, 1f); _glide = 1f; } else if (_screen != _seen1 && s != 0) { _glide = 0f; _gAt = _lAt; _gTurn = _lTurn; _gFov = _lFov; } }
            _sight = s; _sightOf = _m; _seen1 = _screen;
            if (_glide < 1f) { _glide = Mathf.Min(1f, _glide + dt / 0.38f); float k = Mathf.SmoothStep(0f, 1f, _glide); t.SetPositionAndRotation(Vector3.Lerp(_gAt, t.position, k), Quaternion.Slerp(_gTurn, t.rotation, k)); Cam.fieldOfView = Mathf.Lerp(_gFov, Cam.fieldOfView, k); }
            _lAt = t.position; _lTurn = t.rotation; _lFov = Cam.fieldOfView; _veil = Mathf.MoveTowards(_veil, 0f, dt / 0.45f); Hud.Dip(Mathf.Max(_dip, Mathf.SmoothStep(0f, 1f, Mathf.Max(_veil, _drop))));
        }

        // ------------------------------------------------------------------ eyes
        void Shoot(float dt)
        {
            if (Speaker()) return;
            // From the near side, a little above; it follows the ball and leans toward where the play is going.
            var ball = View.Ball.position; int star = _m.Phase == StreetPhase.Over ? _m.Hero : _m.Phase == StreetPhase.Goal ? _m.Scorer : -1; bool goal = star >= 0; var look = goal ? StreetView.U(_m.Players[star].Pos) : ball + Vector3.ClampMagnitude(new Vector3(_m.Ball.Vel.X, 0f, 0f) * 0.16f, 2.2f); look.y = 0f;
            _focus = Vector3.Lerp(_focus, look, 1f - Mathf.Exp(-dt * (goal ? 5f : 5.5f))); _zoom = Mathf.Lerp(_zoom, goal ? 1f : 0.35f * _lit, 1f - Mathf.Exp(-dt * 3f));
            float hl = _m.HalfLength, x = Mathf.Clamp(_focus.x, -hl + 6.8f, hl - 6.8f), z = _focus.z; if (_screen == Screen.Title) { x = Mathf.Sin(Time.unscaledTime * 0.15f) * 6f; z = 0f; }
            var at = new Vector3(x, 0.4f, _screen == Screen.Title ? -5.6f : z * 0.45f - 0.6f); var from = at + Vector3.Lerp(new Vector3(0f, 7.9f, -11.8f), new Vector3(0f, 4.6f, -8.2f), _zoom); _shake = Mathf.Max(0f, _shake - dt * 0.8f);
            // The wall itself, on its own pages.
            if (_crowd > 0f) { at = new Vector3(_crowd * 6f - 18f, 2.3f, _m.HalfWidth + 2f); from = at + new Vector3(0.6f, 0.4f, -5.2f); _focus = Vector3.zero; }
            bool wall = _screen == Screen.Story || Speaking || _screen == Screen.Talk && _told; if (wall) { float w = Mathf.Sin(Time.unscaledTime * 0.12f) * 0.8f; at = new Vector3(w * 0.5f, -4.1f, _m.HalfWidth); from = new Vector3(w, 2.6f, _m.HalfWidth - 16.5f); _focus = Vector3.zero; }
            // The name that is back.
            if (_screen == Screen.Talk && _told) { float name = StreetStory.Where(_chapter, Hud.Locale == "ar"), w = Mathf.Sin(Time.unscaledTime * 0.2f) * 0.4f; at = new Vector3(name, 0.85f, _m.HalfWidth); from = new Vector3(name + w, 1.8f, _m.HalfWidth - 7.5f); }
            // Its names, slowly along them, when they are spoken of.
            if (Speaking) { float w = Mathf.Min(_lineT, 12f) * 0.25f - 1.5f; at = new Vector3(w, 0.95f, _m.HalfWidth); from = new Vector3(w - 1.2f, 1.7f, _m.HalfWidth - 6.5f); }
            // Before the match of a chapter: a look over the neighbourhood it is played in.
            if (_screen == Screen.Talk && !_told || _out) { float w = Mathf.Sin(Time.unscaledTime * 0.10f); at = new Vector3(w * 9f, 1.2f, _m.HalfWidth + 24f); from = new Vector3(-w * 5f, 7.4f, -_m.HalfWidth + 1.5f); _focus = Vector3.zero; wall = true; }
            // The party is seen from close by, at the height of a man.
            _party = Mathf.MoveTowards(_party, goal && !wall && _m.PhaseTicks > 14 ? 1f : 0f, goal && !wall ? dt * 1.5f : 1f); if (_party > 0f) { float k = Mathf.SmoothStep(0f, 1f, _party); var man = _focus + Vector3.up * 0.95f; at = Vector3.Lerp(at, man, k); from = Vector3.Lerp(from, man + new Vector3(Mathf.Sin(Time.unscaledTime * 0.5f) * 0.7f, 0.70f, -4.7f), k); }
            View.Clear(from, _party > 0.5f ? star : -1); from += (Vector3)(Random.insideUnitCircle * _shake * 0.5f); Cam.transform.SetPositionAndRotation(from, _screen == Screen.Story || _screen == Screen.Result || _screen == Screen.Talk || _screen == Screen.Pause || _screen == Screen.Controls ? Aside(from, at) : Quaternion.LookRotation(at - from)); _punch = Mathf.Max(0f, _punch - dt * 2.5f); Cam.fieldOfView = 42f + 4f * _punch * _punch; if (_faces && _shots != null) Faces();
        }

        readonly bool _out = CommandLine.Current.Has("lookout"); float _party, _opened; int _swept; bool _drill, _walk; int _shooter = -1;

        // ------------------------------------------------------------------ pictures and numbers for checking
        readonly Dictionary<string, int> _taken = new Dictionary<string, int>();
        void Snap(string what)
        {
            if (_shots == null) return; _taken.TryGetValue(what, out int n); if (n >= (what == "time" ? 12 : what.StartsWith("party") ? 8 : 3)) return; _taken[what] = n + 1; StartCoroutine(Later(what, n));
        }
        System.Collections.IEnumerator Later(string what, int n) { if (CommandLine.Current.Has("nopictures")) yield break; yield return new WaitForSecondsRealtime(what == "goal" || what == "ignite" ? 0.5f : 0.05f); ScreenCapture.CaptureScreenshot(Path.Combine(_shots, $"{what}_{n}.png")); _shotNo++; }
        void Report()
        {
            string slow = ""; for (int i = 0; i < _frames.Count; i++) if (_frames[i] > 0.05f) slow += $" {i}:{_frames[i] * 1000f:0}";
            _frames.Sort(); float sum = 0f; foreach (var f in _frames) sum += f; float p99 = _frames[(int)(_frames.Count * 0.99f)];
            File.WriteAllText(Path.Combine(_shots, "report.txt"), $"score {_m.Score[0]}-{_m.Score[1]} frames {_frames.Count} mean_fps {_frames.Count / sum:0.0} p99_ms {p99 * 1000f:0.0} median_ms {_frames[_frames.Count / 2] * 1000f:0.0} worst_ms {_frames[_frames.Count - 1] * 1000f:0} opened_s {_opened:0.0} pictures {_shotNo} slow_frames{slow}\n{View.Limbs.Report}\n{_pace.Report}\ncrowd: {View.Roof.Crowd.Shown}\n{StreetMasonry.Report}\ngarbage: {(System.GC.CollectionCount(0) - _swept) / Mathf.Max(1f, sum) * 60f:0.0} collections a minute\n"); Application.Quit();
        }
    }
}
