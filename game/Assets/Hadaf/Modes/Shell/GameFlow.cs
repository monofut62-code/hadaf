using System.Collections;
using System.Linq;
using Hadaf.Platform;
using Hadaf.Presentation;
using Hadaf.Sim.Diagnostics;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hadaf.Modes
{
    /// What the menus ask the match scene to play. More choices join it as they exist: kits with the clubs (P3),
    /// the stadium when there is a second one.
    public sealed class MatchRequest
    {
        public string Teams = "graybox";            // data/teams/<name>.json
        public int HalfSeconds = 300;
        public int Difficulty = 3;                  // 1 to 5
        public string Lighting = "day", Quality = "medium", Camera = "broadcast";
        public ulong Seed;                          // 0: from the clock
        public MatchTeams LoadTeams() => MatchTeams.FromJson(ConfigSource.Read($"teams/{Teams}.json"));
    }

    /// What a finished match gives back to the menus.
    public sealed class MatchResult
    {
        public MatchRequest Request;
        public MatchTeams Teams;
        public MatchReport Report;
        public ulong Seed;
        public string RecordingPath;
    }

    /// The game's one scene manager: title, main menu, loading, match, pause, results and back. It survives scene
    /// changes together with MenuHost. A match flag on the command line (see DirectFlags) skips the menus and starts
    /// the match scene alone, as the player did before M5; every test and capture script works that way.
    public sealed class GameFlow : MonoBehaviour
    {
        public enum Stage { Title, Menu, Loading, Playing, Paused, Results }

        static readonly string[] DirectFlags =
        {
            "match", "functest", "autoplay", "padtest", "replay", "seed", "halfseconds", "difficulty", "characters", "camera",
            "camerashots", "replayshots", "closeups", "charcheck", "aioverlays", "aioverlayshot", "audiorecord",
        };

        public static GameFlow Instance { get; private set; }
        /// The match being loaded or played; null in a match started by a flag.
        public static MatchRequest Request { get; private set; }

        public MenuHost Menu;
        public Stage At { get; private set; }
        public MatchDirector Match { get; private set; }
        public MatchResult LastResult { get; private set; }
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
            At = Stage.Title;
            Menu.Show(new TitleScreen());
        }

        public void ToMainMenu()
        {
            At = Stage.Menu;
            Menu.Show(new MainMenuScreen(this));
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
            LookSettings.DefaultLighting = rq.Lighting; LookSettings.DefaultQuality = rq.Quality;
            MatchView.DefaultCharacters = true;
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
            Match.Hud.SetLanguage(Menu.Locale);                          // it may have changed on the pause screen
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
            LeaveMatch();
            ToMainMenu();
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

        void Update()
        {
            if (At != Stage.Playing || Match.Sim.Period != Period.FullTime || Match.ReplayPending) return;
            _overFor += Time.unscaledDeltaTime;
            if (_overFor < ResultsDelay) return;
            LastResult = new MatchResult { Request = Request, Teams = Match.Sim.Teams, Report = Match.Report, Seed = Match.Seed, RecordingPath = Match.RecordingPath };
            At = Stage.Results;
            if (Match.Hud) { Menu.SetLocale(Match.Hud.Locale); Match.Hud.SetVisible(false); }
            if (Match.Input.Pad != null) { Menu.Input.Pad = Match.Input.Pad; Menu.Input.PadDevice = Match.Input.PadDevice; }
            Menu.Show(new ResultsScreen(this, LastResult));
        }

        public void QuitGame() => Application.Quit();
    }
}
