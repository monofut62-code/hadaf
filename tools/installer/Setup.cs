// One file to give to a friend: this small program with the whole game (a zip) behind it. Made with the compiler that is part of Windows (tools/installer/make.ps1).
// Installs for the present user only, without administrator rights: %LOCALAPPDATA%\Programs\Haiba, shortcuts, an entry in "Installed apps". Nothing is sent or fetched.
// Setup.exe [/quiet] [/to FOLDER] [/nolinks]     Uninstall.exe /uninstall [/quiet]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Haiba Setup")]
[assembly: AssemblyProduct("Haiba")]
[assembly: AssemblyVersion("1.0.0.0")]

static class Setup
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Haiba", Mark = "HAIBAZIP", List = "installed.txt";
    static string Me { get { return Assembly.GetExecutingAssembly().Location; } }
    static string Desktop { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Haiba.lnk"); } }
    static string Menu { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Haiba.lnk"); } }

    [STAThread]
    static int Main(string[] a)
    {
        bool quiet = Has(a, "/quiet"), links = !Has(a, "/nolinks"); string to = After(a, "/to") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Haiba");
        Application.EnableVisualStyles();
        if (Has(a, "/uninstall")) return Remove(quiet);
        if (quiet) { try { Install(Path.GetFullPath(to), links, null); return 0; } catch (Exception e) { File.WriteAllText(Path.Combine(Path.GetTempPath(), "haiba-setup.txt"), e.ToString()); return 1; } }
        Application.Run(new Window(to)); return 0;
    }

    static bool Has(string[] a, string s) { return Array.Exists(a, x => string.Equals(x, s, StringComparison.OrdinalIgnoreCase)); }
    static string After(string[] a, string s) { int i = Array.FindIndex(a, x => string.Equals(x, s, StringComparison.OrdinalIgnoreCase)); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

    /// The zip lies behind the program: ... zip, its length (8 bytes), the mark (8 bytes).
    static Stream Payload()
    {
        var f = new FileStream(Me, FileMode.Open, FileAccess.Read, FileShare.Read); f.Seek(-16, SeekOrigin.End); var r = new BinaryReader(f); long n = r.ReadInt64(); if (new string(r.ReadChars(8)) != Mark || n <= 0 || n > f.Length - 16) throw new InvalidDataException("The file is not whole: copy or download it again."); return new Part(f, f.Length - 16 - n, n);
    }

    public static void Install(string dir, bool links, Action<int> tell)
    {
        if (Process.GetProcessesByName("Haiba").Length > 0 && links) throw new IOException("Haiba is running: close it first.  /  اللعبة محلولة: سكّرها قبل.");
        bool ours = File.Exists(Path.Combine(dir, List)); if (Directory.Exists(dir) && !ours && Directory.GetFileSystemEntries(dir).Length > 0) throw new IOException("This folder is not empty: " + dir);
        string root = dir.TrimEnd('\\') + "\\"; Directory.CreateDirectory(dir); if (ours) Clear(dir); var files = new List<string>(); long done = 0, all = 0;
        using (var s = Payload()) using (var zip = new ZipArchive(s, ZipArchiveMode.Read))
        {
            foreach (var e in zip.Entries) all += e.Length; var b = new byte[1 << 17];
            string need = Path.GetPathRoot(dir); if (need.Length == 3 && new DriveInfo(need).AvailableFreeSpace < all + (50 << 20)) throw new IOException("Not enough room on " + need);
            File.WriteAllText(Path.Combine(dir, List), "");
            foreach (var e in zip.Entries)
            {
                if (e.Name == "") continue; string at = Path.GetFullPath(Path.Combine(root, e.FullName)); if (!at.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(e.FullName); Directory.CreateDirectory(Path.GetDirectoryName(at)); files.Add(at.Substring(root.Length));
                File.AppendAllText(Path.Combine(dir, List), at.Substring(root.Length) + "\r\n");
                using (var i = e.Open()) using (var o = File.Create(at)) { int n; while ((n = i.Read(b, 0, b.Length)) > 0) { o.Write(b, 0, n); done += n; if (tell != null) tell((int)(1000 * done / Math.Max(1, all))); } }
            }
        }
        // The way out: this program without the game behind it.
        using (var f = File.OpenRead(Me)) using (var o = File.Create(Path.Combine(dir, "Uninstall.exe"))) { long n = f.Length; f.Seek(-16, SeekOrigin.End); n -= 16 + new BinaryReader(f).ReadInt64(); f.Seek(0, SeekOrigin.Begin); var b = new byte[n]; int k = 0; while (k < n) k += f.Read(b, k, (int)n - k); o.Write(b, 0, k); }
        if (!links) return; string exe = Path.Combine(dir, "Haiba.exe"); Link(Desktop, exe); Link(Menu, exe);
        using (var k = Registry.CurrentUser.CreateSubKey(Key))
        {
            k.SetValue("DisplayName", "Haiba - الهيبة"); k.SetValue("DisplayVersion", "1.0"); k.SetValue("DisplayIcon", exe); k.SetValue("InstallLocation", dir); k.SetValue("EstimatedSize", (int)(all / 1024), RegistryValueKind.DWord); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            k.SetValue("UninstallString", "\"" + Path.Combine(dir, "Uninstall.exe") + "\" /uninstall"); k.SetValue("QuietUninstallString", "\"" + Path.Combine(dir, "Uninstall.exe") + "\" /uninstall /quiet");
        }
    }

    static void Link(string at, string exe)
    {
        var t = Type.GetTypeFromProgID("WScript.Shell"); object shell = Activator.CreateInstance(t), l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { at }); var k = l.GetType();
        k.InvokeMember("TargetPath", BindingFlags.SetProperty, null, l, new object[] { exe }); k.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, l, new object[] { Path.GetDirectoryName(exe) }); k.InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
    }

    /// Takes away only what the list says was put there, then the folders that are left empty.
    static void Clear(string dir)
    {
        string list = Path.Combine(dir, List), root = dir.TrimEnd('\\') + "\\"; if (!File.Exists(list)) return;
        foreach (string f in File.ReadAllLines(list)) { if (f == "") continue; string at = Path.GetFullPath(Path.Combine(root, f)); if (at.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(at)) File.Delete(at); }
        var d = new List<string>(Directory.GetDirectories(dir, "*", SearchOption.AllDirectories)); d.Sort((x, y) => y.Length - x.Length); foreach (string x in d) if (Directory.GetFileSystemEntries(x).Length == 0) Directory.Delete(x); File.Delete(list);
    }

    static int Remove(bool quiet)
    {
        string dir = Path.GetDirectoryName(Me); if (!File.Exists(Path.Combine(dir, List))) return 1;
        if (!quiet && MessageBox.Show("Remove Haiba from this computer?\nنحّي لعبة الهيبة من الحاسوب؟", "Haiba", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 2;
        try
        {
            Clear(dir);
            using (var k = Registry.CurrentUser.OpenSubKey(Key)) if (k != null && string.Equals((string)k.GetValue("InstallLocation"), dir, StringComparison.OrdinalIgnoreCase)) { k.Close(); if (File.Exists(Desktop)) File.Delete(Desktop); if (File.Exists(Menu)) File.Delete(Menu); Registry.CurrentUser.DeleteSubKey(Key, false); }
        }
        catch (Exception e) { if (!quiet) MessageBox.Show(e.Message, "Haiba"); return 1; }
        // A program cannot delete itself while it runs: a moment later, itself, and its folder only if nothing is left in it.
        Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & del \"" + Me + "\" & rd \"" + dir + "\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() }); return 0;
    }

    sealed class Part : Stream
    {
        readonly Stream _s; readonly long _from, _n; long _at;
        public Part(Stream s, long from, long n) { _s = s; _from = from; _n = n; }
        public override bool CanRead { get { return true; } } public override bool CanSeek { get { return true; } } public override bool CanWrite { get { return false; } } public override long Length { get { return _n; } } public override long Position { get { return _at; } set { _at = value; } }
        public override int Read(byte[] b, int o, int c) { _s.Position = _from + _at; int n = _s.Read(b, o, (int)Math.Min(c, _n - _at)); _at += n; return n; }
        public override long Seek(long o, SeekOrigin w) { return _at = w == SeekOrigin.Begin ? o : w == SeekOrigin.Current ? _at + o : _n + o; }
        public override void Flush() { } public override void SetLength(long v) { throw new NotSupportedException(); } public override void Write(byte[] b, int o, int c) { throw new NotSupportedException(); }
        protected override void Dispose(bool d) { if (d) _s.Dispose(); base.Dispose(d); }
    }

    sealed class Window : Form
    {
        readonly ProgressBar _bar = new ProgressBar { Left = 28, Top = 168, Width = 424, Height = 14, Maximum = 1000, Visible = false }; readonly Button _go = new Button { Left = 28, Top = 200, Width = 424, Height = 46, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(255, 194, 18), ForeColor = Color.FromArgb(24, 22, 34) };
        readonly Label _say = new Label { Left = 28, Top = 104, Width = 424, Height = 56, ForeColor = Color.FromArgb(200, 198, 214), TextAlign = ContentAlignment.MiddleCenter }; readonly string _dir; bool _done, _busy;

        public Window(string dir)
        {
            _dir = dir; Text = "Haiba - الهيبة"; ClientSize = new Size(480, 272); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; BackColor = Color.FromArgb(24, 22, 34); Font = new Font("Segoe UI", 10f); AutoScaleMode = AutoScaleMode.Dpi;
            try { Icon = Icon.ExtractAssociatedIcon(Me); } catch (Exception) { }
            Controls.Add(new Label { Text = "الهيبة", Left = 28, Top = 18, Width = 424, Height = 80, Font = new Font("Segoe UI", 34f, FontStyle.Bold), ForeColor = Color.FromArgb(255, 194, 18), TextAlign = ContentAlignment.MiddleCenter });
            _say.Text = "كورة خمسة ضد خمسة فوق السطوح\nRooftop football, five a side"; _go.Text = "ثبّت اللعبة  -  Install"; _go.Font = new Font("Segoe UI", 12f, FontStyle.Bold); _go.FlatAppearance.BorderSize = 0; _go.Click += delegate { Go(); }; Controls.Add(_say); Controls.Add(_bar); Controls.Add(_go);
            FormClosing += delegate(object o, FormClosingEventArgs e) { if (_busy) e.Cancel = true; };
        }

        void Go()
        {
            if (_done) { Process.Start(new ProcessStartInfo(Path.Combine(_dir, "Haiba.exe")) { WorkingDirectory = _dir }); Close(); return; }
            _go.Enabled = false; _busy = _bar.Visible = true; _say.Text = "لحظة...\nInstalling..."; int last = -1;
            new Thread(delegate()
            {
                string wrong = null; try { Install(_dir, true, n => { if (n != last) { last = n; BeginInvoke((Action)(() => _bar.Value = Math.Min(1000, n))); } }); } catch (Exception e) { wrong = e.Message; }
                BeginInvoke((Action)delegate { _busy = false; _go.Enabled = true; if (wrong != null) { _say.Text = wrong; _bar.Visible = false; return; } _done = true; _bar.Value = 1000; _say.Text = "تمّت. تلقى اللعبة على سطح المكتب.\nDone. The game is on your desktop."; _go.Text = "العب  -  Play"; });
            }) { IsBackground = true }.Start();
        }
    }
}
