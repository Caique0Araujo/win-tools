using System.Runtime.InteropServices;
using System.Windows;
using NAudio.CoreAudioApi;

namespace WinTools.Tools;

public sealed record AudioDevice(string Id, string Name, string Detail);

public sealed class AudioTool : IDisposable
{
    private readonly MMDeviceEnumerator _enumerator = new();
    private readonly MMDeviceNotificationClient _notify;

    /// <summary>Raised on the UI thread when a device is added/removed or the default changes.</summary>
    public event Action? Changed;

    public AudioTool()
    {
        // callbacks come on an audio worker thread holding a lock: only post, never touch the audio stack there
        _notify = _enumerator.CreateNotificationClient(false);
        _notify.DefaultDeviceChanged += (_, _) => Raise();
        _notify.DeviceStateChanged += (_, _) => Raise();
        _notify.DeviceAdded += (_, _) => Raise();
        _notify.DeviceRemoved += (_, _) => Raise();
    }

    private void Raise() => Application.Current?.Dispatcher.BeginInvoke(() => Changed?.Invoke());

    public List<AudioDevice> Outputs()
    {
        var list = new List<AudioDevice>();
        foreach (var d in _enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            using (d)
            {
                var (name, detail) = SplitName(d.FriendlyName, d.DeviceFriendlyName);
                list.Add(new AudioDevice(d.ID, name, detail));
            }
        }
        return list;
    }

    public string? DefaultId()
    {
        if (!_enumerator.TryGetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out var d)) return null;
        using (d) return d.ID;
    }

    /// <summary>Sets the default output for all roles, so games, music and calls all follow.</summary>
    public static void SetDefault(string id)
    {
        var config = (IPolicyConfig)new PolicyConfigClient();
        try
        {
            foreach (var role in new[] { Role.Console, Role.Multimedia, Role.Communications })
                Marshal.ThrowExceptionForHR(config.SetDefaultEndpoint(id, role));
        }
        finally { Marshal.ReleaseComObject(config); }
    }

    /// <summary>"Alto-falantes (Realtek Audio)" + "Realtek Audio" → ("Alto-falantes", "Realtek Audio").</summary>
    public static (string Name, string Detail) SplitName(string friendly, string device)
    {
        string suffix = $" ({device})";
        return friendly.EndsWith(suffix) && friendly.Length > suffix.Length
            ? (friendly[..^suffix.Length], device)
            : (friendly, device);
    }

    /// <summary>Next device in a two-favorite toggle; null if there aren't two.</summary>
    public static string? NextFavorite(string? current, IReadOnlyList<string> favorites) =>
        favorites.Count < 2 ? null : current == favorites[0] ? favorites[1] : favorites[0];

    public void Dispose()
    {
        _notify.Dispose();
        _enumerator.Dispose();
    }

    // Undocumented but stable since Windows 7; used by SoundSwitch, EarTrumpet, AudioDeviceCmdlets.
    // Only the vtable order matters for the unused slots.
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat();
        [PreserveSig] int GetDeviceFormat();
        [PreserveSig] int ResetDeviceFormat();
        [PreserveSig] int SetDeviceFormat();
        [PreserveSig] int GetProcessingPeriod();
        [PreserveSig] int SetProcessingPeriod();
        [PreserveSig] int GetShareMode();
        [PreserveSig] int SetShareMode();
        [PreserveSig] int GetPropertyValue();
        [PreserveSig] int SetPropertyValue();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, Role role);
        [PreserveSig] int SetEndpointVisibility();
    }

    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
    private class PolicyConfigClient;
}
