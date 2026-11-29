using System.ComponentModel;
using System.Runtime.InteropServices;

namespace WinTools.Tools;

/// <summary>Same switch Win+P uses: SetDisplayConfig with a topology preset.</summary>
public static partial class DisplayTool
{
    private const uint SDC_TOPOLOGY_INTERNAL = 0x1, SDC_TOPOLOGY_EXTEND = 0x4, SDC_APPLY = 0x80;
    private const int SM_CMONITORS = 80;

    [LibraryImport("user32.dll")]
    private static partial int SetDisplayConfig(uint numPaths, IntPtr paths, uint numModes, IntPtr modes, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);

    public static int ActiveMonitors => GetSystemMetrics(SM_CMONITORS);
    public static bool IsExtended => ActiveMonitors > 1;

    public static void ShowOnlyPrimary() => Apply(SDC_TOPOLOGY_INTERNAL);
    public static void Extend() => Apply(SDC_TOPOLOGY_EXTEND);

    private static void Apply(uint topology)
    {
        int err = SetDisplayConfig(0, IntPtr.Zero, 0, IntPtr.Zero, SDC_APPLY | topology);
        if (err != 0) throw new Win32Exception(err);
    }
}
