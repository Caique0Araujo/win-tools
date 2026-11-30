using System.Diagnostics;
using System.IO;

namespace WinTools.Tools;

/// <summary>Timed shutdown through Windows' own scheduler (shutdown.exe): it still fires if WinTools is closed.</summary>
public static class ShutdownTool
{
    public static readonly int[] PresetHours = [1, 2, 3];

    // shortcut: kept in memory only, so a restarted WinTools forgets a pending schedule (Windows still runs it);
    // persist it in Settings if that ever matters
    private static DateTime? _at;

    public static int Hours { get; private set; }
    public static DateTime? ScheduledAt => _at > DateTime.Now ? _at : null;

    public static void Schedule(int hours)
    {
        Run("/a"); // Windows refuses a second schedule while one is pending; fails harmlessly if none
        int code = Run($"/s /t {hours * 3600}");
        if (code != 0) throw new InvalidOperationException($"shutdown.exe saiu com código {code}");
        _at = DateTime.Now.AddHours(hours);
        Hours = hours;
    }

    public static void Cancel()
    {
        Run("/a");
        _at = null;
        Hours = 0;
    }

    /// <summary>Time left as "1h 59min" or "45min", rounded up so a fresh 2h schedule reads "2h 00min".</summary>
    public static string FormatRemaining(TimeSpan left)
    {
        int minutes = Math.Max(0, (int)Math.Ceiling(left.TotalMinutes));
        return minutes >= 60 ? $"{minutes / 60}h {minutes % 60:00}min" : $"{minutes}min";
    }

    private static int Run(string args)
    {
        var exe = Path.Combine(Environment.SystemDirectory, "shutdown.exe");
        using var p = Process.Start(new ProcessStartInfo(exe, args) { CreateNoWindow = true, UseShellExecute = false })!;
        p.WaitForExit();
        return p.ExitCode;
    }
}
