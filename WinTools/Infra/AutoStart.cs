using Microsoft.Win32;

namespace WinTools.Infra;

/// <summary>"Start with Windows" via the per-user Run key (no admin needed).</summary>
public static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "WinTools";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue(ValueName, $"\"{Environment.ProcessPath}\"");
            else key.DeleteValue(ValueName, false);
        }
    }

    /// <summary>shortcut: moves the entry of the pre-rename "Comuta" build; delete once nobody has it installed.</summary>
    public static void MigrateLegacy()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        if (key?.GetValue("Comuta") is null) return;
        key.DeleteValue("Comuta", false);
        IsEnabled = true;
    }
}
