using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using WinTools.Infra;
using WinTools.Tools;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace WinTools;

public sealed record DeviceRow(string Id, string Name, string Detail, bool IsDefault, bool IsFavorite);
public sealed record ShutdownPreset(int Hours, string Label, string Sub, ControlAppearance Appearance);

public partial class MainWindow : FluentWindow
{
    private bool _refreshing;
    private string? _capturing; // "display" | "audio" while waiting for a new shortcut

    public MainWindow()
    {
        InitializeComponent();
        App.Me.StateChanged += Refresh;
        Loaded += (_, _) => SystemThemeWatcher.Watch(this);
        Deactivated += (_, _) => StopCapture();
        IsVisibleChanged += (_, _) => { if (IsVisible) Refresh(); };

        // keeps the shutdown countdown and the "às HH:mm" labels current
        var clock = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        clock.Tick += (_, _) => Refresh();
        clock.Start();
    }

    private void Refresh()
    {
        if (!IsVisible) return; // nothing to update while it lives in the tray
        _refreshing = true;
        var app = App.Me;
        var s = app.Settings;

        int monitors = DisplayTool.ActiveMonitors;
        bool extended = monitors > 1;
        ModeLabel.Text = extended ? $"Estendido · {monitors} monitores ativos" : "Só a tela 1 · 1 monitor ativo";
        Monitor2.Opacity = extended ? 1 : 0.3;
        SingleButton.Appearance = extended ? ControlAppearance.Transparent : ControlAppearance.Secondary;
        ExtendButton.Appearance = extended ? ControlAppearance.Secondary : ControlAppearance.Transparent;

        var at = ShutdownTool.ScheduledAt;
        ShutdownStatus.Text = at is null
            ? "Nenhum desligamento agendado"
            : $"Desliga às {at:HH:mm} · faltam {ShutdownTool.FormatRemaining(at.Value - DateTime.Now)}";
        ShutdownStatus.FontWeight = at is null ? FontWeights.Normal : FontWeights.SemiBold;
        ShutdownStatus.SetResourceReference(ForegroundProperty, at is null ? "TextFillColorSecondaryBrush" : "AccentTextFillColorPrimaryBrush");
        ShutdownIconTile.SetResourceReference(BackgroundProperty, at is null ? "SubtleFillColorSecondaryBrush" : "AccentFillColorDefaultBrush");
        ShutdownIcon.SetResourceReference(ForegroundProperty, at is null ? "AccentTextFillColorPrimaryBrush" : "TextOnAccentFillColorPrimaryBrush");
        CancelShutdownButton.Visibility = at is null ? Visibility.Collapsed : Visibility.Visible;
        ShutdownPresets.ItemsSource = ShutdownTool.PresetHours
            .Select(h => new ShutdownPreset(h, h == 1 ? "1 hora" : $"{h} horas", $"às {DateTime.Now.AddHours(h):HH:mm}",
                at is not null && ShutdownTool.Hours == h ? ControlAppearance.Primary : ControlAppearance.Secondary))
            .ToList();

        var outputs = app.Audio.Outputs();
        var current = app.Audio.DefaultId();
        DeviceList.ItemsSource = outputs
            .Select(d => new DeviceRow(d.Id, d.Name, d.Detail, d.Id == current, s.AudioFavorites.Contains(d.Id)))
            .ToList();
        CurrentAudio.Text = "Tocando em: " + (outputs.FirstOrDefault(o => o.Id == current)?.Name ?? "nenhum dispositivo");

        Favorite1.ItemsSource = outputs;
        Favorite2.ItemsSource = outputs;
        Favorite1.SelectedValue = s.AudioFavorites.ElementAtOrDefault(0);
        Favorite2.SelectedValue = s.AudioFavorites.ElementAtOrDefault(1);

        DisplayHotkeyHint.Text = DisplayHotkeyText.Text = s.HotkeyDisplay;
        AudioHotkeyHint.Text = AudioHotkeyText.Text = s.HotkeyAudio;
        if (_capturing is null)
        {
            ChangeDisplayHotkey.Content = "Alterar";
            ChangeAudioHotkey.Content = "Alterar";
        }

        StartupSwitch.IsChecked = AutoStart.IsEnabled;
        _refreshing = false;
    }

    private void Nav_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (HomePage is null) return; // fires during InitializeComponent
        HomePage.Visibility = Nav.SelectedIndex == 1 ? Visibility.Collapsed : Visibility.Visible;
        SettingsPage.Visibility = Nav.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ToggleDisplay_Click(object sender, RoutedEventArgs e) => App.Me.ToggleDisplay();
    private void Single_Click(object sender, RoutedEventArgs e) => App.Me.SetDisplay(extend: false);
    private void Extend_Click(object sender, RoutedEventArgs e) => App.Me.SetDisplay(extend: true);
    private void ToggleAudio_Click(object sender, RoutedEventArgs e) => App.Me.ToggleAudio();
    private void CancelShutdown_Click(object sender, RoutedEventArgs e) => App.Me.CancelShutdown();

    private void SchedulePreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: int hours }) App.Me.ScheduleShutdown(hours);
    }

    private void Device_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string id }) App.Me.SetAudio(id);
    }

    private void StartupSwitch_Click(object sender, RoutedEventArgs e) =>
        AutoStart.IsEnabled = StartupSwitch.IsChecked == true;

    private void Favorite_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_refreshing) return;
        var s = App.Me.Settings;
        s.AudioFavorites = new[] { Favorite1.SelectedValue, Favorite2.SelectedValue }.OfType<string>().ToList();
        s.Save();
        App.Me.NotifyState();
    }

    // ---------- shortcut capture ----------

    private void ChangeHotkey_Click(object sender, RoutedEventArgs e)
    {
        StopCapture();
        var button = (Wpf.Ui.Controls.Button)sender;
        _capturing = (string)button.Tag;
        button.Content = "Pressione o atalho… (Esc cancela)";
        HotkeyError.Visibility = Visibility.Collapsed;
        App.Me.PauseHotkeys();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (_capturing is null) { base.OnPreviewKeyDown(e); return; }
        e.Handled = true;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape) { StopCapture(); return; }
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            return; // wait for the real key

        if (Hotkeys.Format(key, Keyboard.Modifiers) is not { } text) return; // needs Ctrl/Alt/Shift/Win
        var s = App.Me.Settings;
        if (_capturing == "display") s.HotkeyDisplay = text; else s.HotkeyAudio = text;
        s.Save();
        StopCapture();
    }

    private void StopCapture()
    {
        if (_capturing is null) return;
        _capturing = null;
        var failed = App.Me.RegisterHotkeys();
        HotkeyError.Text = $"Atalho já usado por outro programa: {string.Join(", ", failed)}. Escolha outro.";
        HotkeyError.Visibility = failed.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        App.Me.NotifyState();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // the X only hides the hub; "Sair" in the tray menu really exits
        if (!App.Me.IsExiting)
        {
            e.Cancel = true;
            StopCapture();
            Hide();
        }
        base.OnClosing(e);
    }
}
