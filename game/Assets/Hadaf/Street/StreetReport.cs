using System;
using System.IO;
using System.Linq;
using System.Text;
using Hadaf.Platform;
using UnityEngine;

namespace Hadaf.Street
{
    /// When something goes wrong a small text file is left on the player's own computer, to be sent by them if they wish. Nothing is ever sent by the game.
    /// It is written at the first fault, or at the next start when the game did not end by itself. Names of folders that carry the user's name are taken out.
    ///   -crashtest DIR   a fault made on purpose, the file in DIR, then the end: for checking
    public sealed class StreetReport : MonoBehaviour
    {
        /// The newest file, while there is one the player has not been told of.
        public static string New { get; private set; }
        static string _dir, _mark; readonly StringBuilder _said = new StringBuilder(); int _faults; bool _real; float _test = -1f;

        public static void Begin(GameObject on, bool real)
        {
            string test = CommandLine.Current.Get("crashtest", ""); if (!real && test == "") return;
            try
            {
                _dir = test != "" ? test : Path.Combine(Application.persistentDataPath, "reports"); Directory.CreateDirectory(_dir); _mark = Path.Combine(_dir, "running"); var r = on.AddComponent<StreetReport>(); r._real = true; if (test != "") r._test = 1f;
                if (File.Exists(_mark)) { string last = Path.Combine(Path.GetDirectoryName(Application.consoleLogPath) ?? "", "Player-prev.log"); r.Write("the game did not end by itself", File.Exists(last) ? Tail(last) : "no log of the last time"); }
                File.WriteAllText(_mark, Application.version); Application.logMessageReceived += r.Heard;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("no reports: " + e.Message); }
        }

        void Update() { if (_test > 0f && (_test -= Time.unscaledDeltaTime) <= 0f) { Invoke(nameof(Leave), 1f); throw new InvalidOperationException("made on purpose in " + Application.persistentDataPath); } }
        void Leave() => Application.Quit();

        void Heard(string what, string where, LogType kind)
        {
            if (_said.Length > 6000) _said.Remove(0, 3000); _said.Append('[').Append(kind).Append("] ").AppendLine(what); if (kind != LogType.Exception && kind != LogType.Assert) return;
            if (_faults++ == 0) Write(what, where + "\n" + _said);                                   // the first one tells; those that follow are mostly its children
        }

        void Write(string what, string more)
        {
            try
            {
                foreach (var old in new DirectoryInfo(_dir).GetFiles("haiba-*.txt").OrderByDescending(f => f.LastWriteTimeUtc).Skip(9)) old.Delete();
                string path = Path.Combine(_dir, $"haiba-{DateTime.Now:yyyy-MM-dd-HHmmss}.txt");
                File.WriteAllText(path, Clean($"Haiba {Application.version}\n{what}\n\n{SystemInfo.operatingSystem}\n{SystemInfo.processorType}, {SystemInfo.systemMemorySize} MB\n{SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsMemorySize} MB, {SystemInfo.graphicsDeviceVersion}\n{UnityEngine.Screen.width}x{UnityEngine.Screen.height}, after {Time.realtimeSinceStartup:0} s\n\n{more}\n")); New = path;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        static string Tail(string path) { using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); f.Seek(-Math.Min(f.Length, 8000), SeekOrigin.End); return new StreamReader(f).ReadToEnd(); }
        public static string Clean(string s)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), user = Environment.UserName;
            if (home.Length > 3) s = s.Replace(home, "~", StringComparison.OrdinalIgnoreCase).Replace(home.Replace('\\', '/'), "~", StringComparison.OrdinalIgnoreCase); return user.Length > 2 ? s.Replace(user, "(user)", StringComparison.OrdinalIgnoreCase) : s;
        }

        public static void Open() { if (_dir != null) Application.OpenURL("file:///" + _dir.Replace('\\', '/')); New = null; }
        void OnApplicationQuit() { if (_real) try { File.Delete(_mark); } catch (IOException) { } }
        void OnDestroy() => Application.logMessageReceived -= Heard;
    }
}
