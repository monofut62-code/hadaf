using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hadaf.Audio;
using Hadaf.InputBridge;
using Hadaf.Persistence;
using Hadaf.Platform;
using Hadaf.Presentation;
using Hadaf.UI;
using UnityEngine;

namespace Hadaf.Modes
{
    /// The player's settings: read once, put into effect at once when they change, and saved a moment later.
    /// A match started by a flag never applies them, so tests and captures look the same on every computer.
    public static class GameOptions
    {
        static GameSettings _data; static string _path;
        static float _saveAt = -1f, _displayAt = -1f;

        public static GameSettings Data { get { if (_data == null) Load(); return _data; } }
        public static string FilePath { get { if (_path == null) Load(); return _path; } }

        static void Load()
        {
            var cl = CommandLine.Current;
            _path = cl.Get("settings", cl.Has("shelltest") ? Path.Combine(cl.Get("shelltest", "."), "settings.json") : Path.Combine(Application.persistentDataPath, "settings.json"));
            _data = GameSettings.Load(_path, out string error);
            if (error != null) { Debug.LogWarning("HADAF_SETTINGS the file could not be used as it was: " + error); GameSaves.Notice("save.settings", GameSaves.Settings); }
        }

        /// After any change of Data.
        public static void Changed() { Apply(); _saveAt = Time.unscaledTime + 0.4f; }
        /// The same for the window and its resolution: the display follows when the choice has settled.
        public static void DisplayChanged() { _displayAt = Time.unscaledTime + 0.6f; _saveAt = _displayAt; }

        public static void Tick()
        {
            if (_displayAt >= 0f && Time.unscaledTime >= _displayAt) { _displayAt = -1f; ApplyDisplay(); }
            if (_saveAt >= 0f && Time.unscaledTime >= _saveAt) SaveNow();
        }

        public static void SaveNow()
        {
            if (_saveAt < 0f) return;
            _saveAt = -1f;
            try { _data.Save(_path); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("HADAF_SETTINGS not saved: " + e.Message); GameSaves.Notice("save.failed", GameSaves.Settings); }
        }

        public static void Apply()
        {
            var d = Data;
            foreach (var a in d.Keys.Actions) InputBinds.Set(a, d.Keys[a], false);
            foreach (var a in d.Pad.Actions) InputBinds.Set(a, d.Pad[a], true);
            InputBinds.SprintToggle = d.SprintToggle; InputBinds.ShotToggle = d.ShotToggle;
            AudioListener.volume = d.Master / 100f;
            MatchAudio.CrowdVolume = d.Crowd / 100f; MatchAudio.EffectsVolume = d.Effects / 100f;
            LookSettings.Choose(d.Quality, d.RenderScale);
            MatchHud.SetStyle(d.TextPercent / 100f, Palette, d.Digits);
        }

        public static UiPalette Palette => Data.ColourBlind ? UiPalette.ColourBlind : UiPalette.Standard;

        // ---- display

        static (int w, int h) Desktop { get { var i = Screen.mainWindowDisplayInfo; return i.width > 0 ? (i.width, i.height) : (Screen.currentResolution.width, Screen.currentResolution.height); } }

        /// The resolutions to choose from, the screen's own first. The menus are made for 720 lines and more.
        public static List<(int w, int h)> Resolutions()
        {
            var own = Desktop;
            var list = Screen.resolutions.Select(r => (r.width, r.height)).Where(r => r.height >= 720 && r.width >= r.height && r.width <= own.w && r.height <= own.h && r != own)
                .Distinct().OrderByDescending(r => r.width).ThenByDescending(r => r.height).ToList();
            var chosen = (Data.Width, Data.Height);
            if (Data.Width > 0 && chosen != own && !list.Contains(chosen)) list.Insert(0, chosen);
            list.Insert(0, own);
            return list;
        }

        /// At the start, unless the size was given on the command line. (Unity keeps the last window of its own accord, whoever opened it.)
        public static void ApplyDisplayAtStart()
        {
            if (Environment.GetCommandLineArgs().Contains("-screen-width")) return;
            var (w, h) = Data.Width > 0 ? (Data.Width, Data.Height) : Desktop;
            if (Screen.width != w || Screen.height != h || (Screen.fullScreenMode == FullScreenMode.Windowed) != Data.Windowed) ApplyDisplay();
        }

        static void ApplyDisplay()
        {
            var (w, h) = Data.Width > 0 ? (Data.Width, Data.Height) : Desktop;
            Screen.SetResolution(w, h, Data.Windowed ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow);
            Debug.Log($"HADAF_SETTINGS display {w}x{h} windowed={Data.Windowed}");
        }
    }
}
