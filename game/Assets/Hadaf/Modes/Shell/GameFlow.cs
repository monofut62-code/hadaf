using System.Collections.Generic;
using System.Globalization;
using System.Collections;
using System.Linq;
using Hadaf.Platform;
using Hadaf.Presentation;
using Hadaf.Sim.Competition;
using Hadaf.Sim.Diagnostics;
using Hadaf.Sim.Events;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;
using Hadaf.Sim.Training;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hadaf.Modes
{
    /// Two clubs and the kits they wear. The kits never clash: the away side's changes when the home side's does.
    public sealed class ClubMatch
    {
        static ClubDatabase _db;
        public static ClubDatabase Db => _db ??= ClubDatabase.FromJson(ConfigSource.Read("teams/clubs.json"), ConfigSource.Read("teams/formations.json"));

        public Club Home { get; private set; } = Db.Clubs[0];
        public Club Away { get; private set; } = Db.Clubs[1];
        public int HomeKit { get; private set; }
        public int AwayKit { get; private set; }

        public void SetHome(Club c) { Home = c; SetHomeKit(0); }
        public void SetAway(Club c) { Away = c; AwayKit = KitRules.AwayKit(Home.Kits[HomeKit], Away); }
        public void SetHomeKit(int k) { HomeKit = k; AwayKit = KitRules.AwayKit(Home.Kits[k], Away); }
        public void SetAwayKit(int k) => AwayKit = k;
        /// The away kits that can be told apart from the home side's (and always the one being worn).
        public List<int> AwayKits() => Enumerable.Range(0, Away.Kits.Length).Where(k => k == AwayKit || !KitRules.Clash(Home.Kits[HomeKit], Away.Kits[k])).ToList();

        public MatchTeams LineUps() => Db.LineUps(Home, Away);
        public ClubKit[] Kits() => KitRules.MatchKits(Home.Kits[HomeKit], Away.Kits[AwayKit]);

        /// "home:away:homekit:awaykit", as written in recordings.
        public override string ToString() => $"{Home.Id}:{Away.Id}:{HomeKit}:{AwayKit}";
        /// Null when the text does not name two clubs (the graybox sides).
        public static ClubMatch Parse(string s)
        {
            var f = s.Split(':');
            return f.Length != 4 ? null : new ClubMatch { Home = Db.Find(f[0]), Away = Db.Find(f[1]), HomeKit = int.Parse(f[2], CultureInfo.InvariantCulture), AwayKit = int.Parse(f[3], CultureInfo.InvariantCulture) };
        }
    }

    /// What the menus ask the match scene to play. The stadium joins it when there is a second one.
    public sealed class MatchRequest
    {
        public string Teams = new ClubMatch().ToString();        // ClubMatch
        public int HalfSeconds = 300;
        public int Difficulty = 3;                  // 1 to 5
        public TeamSide Side = TeamSide.Home;       // the human's team
        public string Lighting = "day", Camera = "broadcast";
        public ulong Seed;                          // 0: from the clock
        public Fixture Fixture;                     // the competition match this is, or null
        public CompetitionRun Run;                  // and the competition
        public bool Shootout;                       // the Penalty Shootout mode: nothing but the kicks
        public DrillKind? Drill;                    // a training drill instead of a match
        public MatchRequest With(ClubMatch clubs, bool shootout = false) { var r = (MatchRequest)MemberwiseClone(); r.Teams = clubs.ToString(); r.Shootout = shootout; return r; }
        public MatchTeams LoadTeams() => ClubMatch.Parse(Teams).LineUps();
    }

    /// What a finished match gives back to the menus.
    public sealed class MatchResult
    {
        public MatchRequest Request;
        public MatchTeams Teams;
        public MatchReport Report;
        public MatchScore Score;                    // with extra time and penalties
        public ulong Seed;
        public string RecordingPath;
        public PenaltyShootout Penalties;           // the kicks, when a shootout was played
    }

    /// The game's one scene manager: title, main menu, loading, match, pause, results and back. It survives scene
    /// changes together with MenuHost. A match flag on the command line (see DirectFlags) skips the menus and starts
    /// the match scene alone, as the player did before M5; every test and capture script works that way.
    public sealed class GameFlow : MonoBehaviour
    {
        public enum Stage { Title, Menu, Loading, Playing, Paused, Results }

        static readonly string[] DirectFlags =
        {
            "match", "teams", "shootout", "drill", "functest", "autoplay", "padtest", "replay", "seed", "halfseconds", "difficulty", "characters", "camera",
            "camerashots", "replayshots", "closeups", "charcheck", "aioverlays", "aioverlayshot", "audiorecord",
        };

        public static GameFlow Instance { get; private set; }
        /// The match being loaded or played; null in a match started by a flag.
        public static MatchRequest Request { get; private set; }

        public MenuHost Menu;
        public Stage At { get; private set; }
        public MatchDirector Match { get; private set; }
        public MatchResult LastResult { get; private set; }
        /// The clubs picked on the team screen, kept for the next match.
        public readonly ClubMatch Clubs = new ClubMatch();
        /// The match settings, kept the same way.
        public readonly MatchRequest Setup = new MatchRequest();
        /// The best score of each drill at each level, and the drill played last.
        Dictionary<(DrillKind kind, int level), int> _best = new Dictionary<(DrillKind kind, int level), int>();
        public int BestAt(DrillKind k, int level) => _best.TryGetValue((k, level), out int n) ? n : -1;
        public DrillKind LastDrillKind { get; private set; }
        public TrainingDrill LastDrill { get; private set; }
        /// The tournament and the league being played, or the last ones finished.
        public CompetitionRun Cup { get; private set; }
        public CompetitionRun League { get; private set; }
        public bool InCompetition => Cup != null && !Cup.C.Over || League != null && !League.C.Over;
        /// From the choice in the menu to the first frame of play.
        public float LastLoadSeconds { get; private set; }

        const float ResultsDelay = 2.5f;             // the final whistle and the full-time banner come first
        float _overFor;
        bool _busy;

        void Awake()
        {
            if (Instance) { gameObject.SetActive(false); Destroy(gameObject); return; }      // back in the menu scene
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void Start()
        {
            var cl = CommandLine.Current;
            if (!cl.Has("shelltest") && DirectFlags.Any(cl.Has))
            {
                Instance = null;
                Destroy(gameObject);
                SceneManager.LoadScene("Match");
                return;
            }
            QualitySettings.vSyncCount = 1;
            GameOptions.Apply(); GameOptions.ApplyDisplayAtStart();
            Cup = GameSaves.LoadRun(GameSaves.Cup); League = GameSaves.LoadRun(GameSaves.League); _best = GameSaves.LoadTraining();
            At = Stage.Title;
            Menu.Show(new TitleScreen());
        }

        public void ToMainMenu()
        {
            At = Stage.Menu;
            Menu.Show(new MainMenuScreen(this));
        }

        /// The friendly chosen on the team and match settings screens.
        public void StartNext(bool shootout) => StartMatch(Setup.With(Clubs, shootout));

        /// A drill with the home club's players against the away club's, from the side-on camera.
        public void StartDrill(DrillKind kind)
        {
            var rq = Setup.With(Clubs);
            rq.Drill = LastDrillKind = kind; rq.Side = TeamSide.Home; rq.Camera = "broadcast";
            StartMatch(rq);
        }

        public void StartCompetition(CompetitionRun run)
        {
            if (run.C is Tournament) Cup = run; else League = run;
            GameSaves.Save(run);
            ToCompetition(run);
        }

        public CompetitionScreen ScreenOf(CompetitionRun run) => run.C is Tournament ? (CompetitionScreen)new TournamentScreen(this, run) : new LeagueScreen(this, run);

        /// The competition's screen over the main menu.
        void ToCompetition(CompetitionRun run)
        {
            ToMainMenu();
            Menu.Open(ScreenOf(run));
        }

        public void StartMatch(MatchRequest rq)
        {
            if (_busy) return;
            StartCoroutine(Load(rq));
        }

        IEnumerator Load(MatchRequest rq)
        {
            _busy = true;
            At = Stage.Loading;
            float t0 = Time.realtimeSinceStartup;
            LeaveMatch();
            Menu.WatchPads = false;
            Menu.Show(new LoadingScreen(rq));
            yield return null; yield return null;                        // put the loading screen on the display first
            Request = rq;
            LookSettings.DefaultLighting = rq.Lighting; GameOptions.Apply();
            MatchView.DefaultCharacters = true;
            MatchView.EmptyStands = rq.Drill.HasValue;
            yield return SceneManager.LoadSceneAsync("Match");
            while (!(Match = FindFirstObjectByType<MatchDirector>()) || Match.Sim == null) yield return null;
            Match.PauseOpened += OpenPause;
            if (Match.Hud) Match.Hud.SetLanguage(Menu.Locale);
            yield return null; yield return null;                        // the first frames compile shaders: keep them covered
            LastLoadSeconds = Time.realtimeSinceStartup - t0;
            Debug.Log($"HADAF_FLOW match started load_s={LastLoadSeconds:0.00} seed={Match.Seed} memory_mb={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576}");
            _overFor = 0f;
            _busy = false;
            Play();
        }

        void Play()
        {
            At = Stage.Playing;
            Menu.Hide();
            Match.Hud.SetVisible(true);
            Match.Resume();
        }

        void OpenPause()
        {
            At = Stage.Paused;
            if (Match.Hud) { Menu.SetLocale(Match.Hud.Locale); Match.Hud.SetVisible(false); }
            if (Match.Input.Pad != null) { Menu.Input.Pad = Match.Input.Pad; Menu.Input.PadDevice = Match.Input.PadDevice; }
            Menu.Show(new PauseScreen(this, Match.Sim.Teams, Match.Report));
        }

        public void ResumeMatch()
        {
            if (At != Stage.Paused) return;
            Match.Hud.SetLanguage(Menu.Locale);                          // it may have changed on the pause screen, and so may the keys
            Match.NameKeys();
            Play();
        }

        public void Restart() => StartMatch(Request);

        public void QuitToMenu()
        {
            if (_busy) return;
            StartCoroutine(Unload());
        }

        IEnumerator Unload()
        {
            _busy = true;
            var run = Request.Run; bool drill = Request.Drill.HasValue;
            LeaveMatch();
            if (run != null) ToCompetition(run); else ToMainMenu();
            if (drill) Menu.Open(new TrainingScreen(this));
            yield return SceneManager.LoadSceneAsync("Shell");
            Menu.WatchPads = true;
            _busy = false;
        }

        void LeaveMatch()
        {
            if (!Match) return;
            Match.SaveRecording();
            Match.PauseOpened -= OpenPause;
            Match = null;
            Request = null;
        }

        void OnApplicationQuit() { if (Instance == this) GameOptions.SaveNow(); }

        void Update()
        {
            GameOptions.Tick();
            foreach (var run in new[] { Cup, League })
                if (run != null && run.Poll())
                {
                    if (!run.Busy) GameSaves.Save(run);
                    if (!(Menu.Current is CompetitionScreen s) || s.Run != run) continue;
                    // When the round is complete the focus goes to the next thing to do, not to the button it was pushed to.
                    if (run.Busy) Menu.Redraw(); else Menu.Refresh();
                }
            if (At != Stage.Playing || Match.Sim.Period != Period.FullTime || Match.ReplayPending) return;
            _overFor += Time.unscaledDeltaTime;
            if (_overFor < (Match.Drill != null ? 1.5f : ResultsDelay)) return;
            if (Match.Drill != null) { FinishDrill(); return; }
            LastResult = new MatchResult { Request = Request, Teams = Match.Sim.Teams, Report = Match.Report, Score = HeadlessMatch.Score(Match.Sim, Match.Seed), Seed = Match.Seed, RecordingPath = Match.RecordingPath, Penalties = Match.Sim.Penalties };
            if (Request.Fixture != null)
            {
                Request.Run.C.Record(Request.Fixture, LastResult.Score);
                GameSaves.Save(Request.Run);                          // before the other matches: closing the game now must not lose this one
                if (Request.Run.C.Round == Request.Fixture.Round) Request.Run.PlayRound();                                        // while the player looks at the result
            }
            ShowResults(new ResultsScreen(this, LastResult));
        }

        void FinishDrill()
        {
            var d = LastDrill = Match.Drill; int level = Request.Difficulty, before = BestAt(d.Kind, level);
            bool better = d.Score > before && d.Score > 0;
            if (d.Score > before) { _best[(d.Kind, level)] = d.Score; GameSaves.Save(_best); }
            ShowResults(new TrainingResultScreen(this, d, better, BestAt(d.Kind, level)));
        }

        void ShowResults(MenuScreen screen)
        {
            At = Stage.Results;
            if (Match.Hud) { Menu.SetLocale(Match.Hud.Locale); Match.Hud.SetVisible(false); }
            if (Match.Input.Pad != null) { Menu.Input.Pad = Match.Input.Pad; Menu.Input.PadDevice = Match.Input.PadDevice; }
            Menu.Show(screen);
        }

        public void QuitGame() => Application.Quit();
    }
}
