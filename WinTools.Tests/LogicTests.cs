using System.Windows.Input;
using WinTools.Infra;
using WinTools.Tools;

namespace WinTools.Tests;

public class LogicTests
{
    [Theory]
    [InlineData("a", "b")]
    [InlineData("b", "a")]
    [InlineData("other", "a")] // current isn't a favorite → go to the first
    [InlineData(null, "a")]
    public void NextFavorite_alternates(string? current, string expected) =>
        Assert.Equal(expected, AudioTool.NextFavorite(current, ["a", "b"]));

    [Fact]
    public void NextFavorite_needs_two() => Assert.Null(AudioTool.NextFavorite("a", ["a"]));

    [Theory]
    [InlineData("Alto-falantes (Realtek(R) Audio)", "Realtek(R) Audio", "Alto-falantes")]
    [InlineData("LG ULTRAGEAR", "NVIDIA High Definition Audio", "LG ULTRAGEAR")]
    public void SplitName_strips_device_suffix(string friendly, string device, string name) =>
        Assert.Equal((name, device), AudioTool.SplitName(friendly, device));

    [Fact]
    public void Hotkey_parses_to_win32_values()
    {
        Assert.True(Hotkeys.TryParse("Ctrl+Alt+D", out uint mods, out uint vk));
        Assert.Equal(0x1u | 0x2u, mods); // MOD_ALT | MOD_CONTROL
        Assert.Equal(0x44u, vk);         // 'D'
    }

    [Theory]
    [InlineData("banana")]
    [InlineData("D")] // no modifier: would steal the key globally
    [InlineData("")]
    public void Hotkey_rejects_invalid(string text) => Assert.False(Hotkeys.TryParse(text, out _, out _));

    [Fact]
    public void Hotkey_format_roundtrips()
    {
        var text = Hotkeys.Format(Key.A, ModifierKeys.Control | ModifierKeys.Alt);
        Assert.Equal("Ctrl+Alt+A", text);
        Assert.True(Hotkeys.TryParse(text!, out _, out _));
        Assert.Null(Hotkeys.Format(Key.A, ModifierKeys.None));
    }

    [Theory]
    [InlineData(120, 0, "2h 00min")]   // fresh 2h schedule
    [InlineData(119, 30, "2h 00min")]  // rounds up, never shows less than what's left
    [InlineData(119, 0, "1h 59min")]
    [InlineData(45, 0, "45min")]
    [InlineData(0, 10, "1min")]
    [InlineData(-1, 0, "0min")]
    public void Shutdown_remaining_format(int minutes, int seconds, string expected) =>
        Assert.Equal(expected, ShutdownTool.FormatRemaining(new TimeSpan(0, minutes, seconds)));
}
