<#
.SYNOPSIS
  Runs a built player out of sight: on a desktop of its own that is never shown, so no window appears and nothing on the
  user's screen loses the focus; without sound and below normal priority. Exits with the player's code, 124 after -Seconds.
.EXAMPLE
  tools/ci/hidden.ps1 -Exe game/Builds/Haiba/Haiba.exe -Seconds 60 -Line '-demo -light 1'
#>
param([Parameter(Mandatory)][string]$Exe, [string]$Line = "", [int]$Seconds = 110)
$ErrorActionPreference = "Stop"
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices; using System.Text;
public static class HiddenRun
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct SI { public int cb; public string r, desktop, title; public int x, y, w, h, cw, ch, fill, flags; public short show, r2; public IntPtr r3, i, o, e; }
    [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr process, thread; public int pid, tid; }
    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateDesktopW(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);
    [DllImport("user32")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcessW(string app, StringBuilder line, IntPtr a, IntPtr b, bool inherit, uint flags, IntPtr env, string dir, ref SI si, out PI pi);
    [DllImport("kernel32")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32")] static extern bool GetExitCodeProcess(IntPtr h, out int code);
    [DllImport("kernel32")] static extern bool TerminateProcess(IntPtr h, uint code);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
    public static int Run(string exe, string line, int seconds)
    {
        string name = "HadafHidden" + System.Diagnostics.Process.GetCurrentProcess().Id; IntPtr desk = CreateDesktopW(name, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);
        if (desk == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();   // never fall back to the desktop in use
        try
        {
            var si = new SI { desktop = "winsta0\\" + name }; si.cb = Marshal.SizeOf(si); PI pi;
            if (!CreateProcessW(exe, new StringBuilder("\"" + exe + "\" " + line), IntPtr.Zero, IntPtr.Zero, false, 0x4000, IntPtr.Zero, null, ref si, out pi)) throw new System.ComponentModel.Win32Exception();
            int code = 124; if (WaitForSingleObject(pi.process, (uint)seconds * 1000) == 0) GetExitCodeProcess(pi.process, out code); else TerminateProcess(pi.process, 124);
            CloseHandle(pi.thread); CloseHandle(pi.process); return code;
        }
        finally { CloseDesktop(desk); }
    }
}
'@
exit [HiddenRun]::Run((Resolve-Path $Exe).Path, $(if ($Line -match "-audio (off|mute)") { $Line } else { "$Line -audio off" }), $Seconds)
