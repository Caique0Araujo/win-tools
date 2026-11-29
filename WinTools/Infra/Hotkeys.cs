using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace WinTools.Infra;

/// <summary>Global hotkeys via RegisterHotKey on an existing window handle.</summary>
public sealed partial class Hotkeys
{
    private const int WM_HOTKEY = 0x0312;
    private const uint MOD_NOREPEAT = 0x4000;

    private readonly HwndSource _source;
    private readonly Dictionary<int, Action> _actions = [];
    private int _nextId;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint vk);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnregisterHotKey(IntPtr hwnd, int id);

    public Hotkeys(IntPtr hwnd)
    {
        _source = HwndSource.FromHwnd(hwnd);
        _source.AddHook(Hook);
    }

    /// <returns>false if the text is invalid or another app already owns the shortcut.</returns>
    public bool Register(string gesture, Action action)
    {
        if (!TryParse(gesture, out uint mods, out uint vk)) return false;
        int id = ++_nextId;
        if (!RegisterHotKey(_source.Handle, id, mods | MOD_NOREPEAT, vk)) return false;
        _actions[id] = action;
        return true;
    }

    public void UnregisterAll()
    {
        foreach (int id in _actions.Keys) UnregisterHotKey(_source.Handle, id);
        _actions.Clear();
    }

    /// <summary>"Ctrl+Alt+D" → Win32 modifiers + virtual key. WPF ModifierKeys values equal the MOD_* flags.</summary>
    public static bool TryParse(string text, out uint modifiers, out uint vk)
    {
        modifiers = vk = 0;
        try
        {
            if (new KeyGestureConverter().ConvertFromInvariantString(text) is not KeyGesture g || g.Modifiers == ModifierKeys.None)
                return false;
            modifiers = (uint)g.Modifiers;
            vk = (uint)KeyInterop.VirtualKeyFromKey(g.Key);
            return true;
        }
        catch (Exception e) when (e is NotSupportedException or ArgumentException) { return false; }
    }

    /// <summary>Formats a key press as "Ctrl+Alt+D"; null if it isn't a valid shortcut (needs a modifier).</summary>
    public static string? Format(Key key, ModifierKeys modifiers)
    {
        if (modifiers == ModifierKeys.None) return null;
        try
        {
            return new KeyGestureConverter().ConvertTo(null, CultureInfo.InvariantCulture, new KeyGesture(key, modifiers), typeof(string)) as string;
        }
        catch (NotSupportedException) { return null; }
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && _actions.TryGetValue((int)wParam, out var action))
        {
            action();
            handled = true;
        }
        return IntPtr.Zero;
    }
}
