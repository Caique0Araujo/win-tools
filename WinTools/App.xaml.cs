using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using WinTools.Infra;
using WinTools.Tools;
using Microsoft.Win32;
using Wpf.Ui.Appearance;
using Forms = System.Windows.Forms;

namespace WinTools;

public partial class App : Application
{
    public static App Me => (App)Current;

    public Settings Settings { get; private set; } = null!;
    public AudioTool Audio { get; private set; } = null!;
    public bool IsExiting { get; private set; }

    /// <summary>Display, audio, startup or settings changed; the hub re-reads everything.</summary>
    public event Action? StateChanged;

    private Mutex? _singleInstance;
    private MainWindow _window = null!;
    private Forms.NotifyIcon _tray = null!;
    private Hotkeys _hotkeys = null!;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(IntPtr hwnd);

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new Mutex(true, "WinTools.SingleInstance", out bool first);
        var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "WinTools.Show");
        if (!first)
        {
            showSignal.Set(); // a second launch just opens the hub of the running one
            Shutdown();
            return;
        }
        ThreadPool.RegisterWaitForSingleObject(showSignal, (_, _) => Dispatcher.BeginInvoke(ShowHub), null, -1, false);

        Settings = Settings.Load();
        AutoStart.MigrateLegacy();
        if (AutoStart.IsEnabled) AutoStart.IsEnabled = true; // refresh the exe path in case the app moved

        ApplicationThemeManager.ApplySystemTheme(true);

        Audio = new AudioTool();
        Audio.Changed += NotifyState;
        SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.BeginInvoke(NotifyState);

        _window = new MainWindow();
        _hotkeys = new Hotkeys(new WindowInteropHelper(_window).EnsureHandle());
        CreateTray();

        var failed = RegisterHotkeys();
        if (failed.Count > 0) Toast($"Atalho já usado por outro programa: {string.Join(", ", failed)}");
        // starts in the tray; "--show" (installer's "open now" and the Start menu shortcut) also opens the hub,
        // so a first-time user sees something happen
        if (e.Args.Contains("--show")) ShowHub();
    }

    public void NotifyState() => StateChanged?.Invoke();

    // ---------- actions (hub, tray and hotkeys all call these) ----------

    public void ToggleDisplay() => SetDisplay(!DisplayTool.IsExtended);

    public void SetDisplay(bool extend) => Try("trocar a exibição", () =>
    {
        if (extend) DisplayTool.Extend(); else DisplayTool.ShowOnlyPrimary();
        Toast(extend ? "Exibição: estendida" : "Exibição: só a tela 1");
    });

    public void ToggleAudio() => Try("trocar a saída de áudio", () =>
    {
        var outputs = Audio.Outputs();
        var favorites = Settings.AudioFavorites.Where(id => outputs.Any(o => o.Id == id)).ToList();
        if (favorites.Count < 2) favorites = outputs.Take(2).Select(o => o.Id).ToList();
        if (AudioTool.NextFavorite(Audio.DefaultId(), favorites) is { } next) SetAudio(next);
    });

    public void SetAudio(string id) => Try("trocar a saída de áudio", () =>
    {
        AudioTool.SetDefault(id);
        var name = Audio.Outputs().FirstOrDefault(o => o.Id == id)?.Name;
        Toast($"Saída de áudio: {name}");
    });

    public void ScheduleShutdown(int hours) => Try("agendar o desligamento", () =>
    {
        ShutdownTool.Schedule(hours);
        Toast($"Desligamento agendado para {ShutdownTool.ScheduledAt:HH:mm}");
        NotifyState(); // no system event tells the hub about this one
    });

    public void CancelShutdown() => Try("cancelar o desligamento", () =>
    {
        ShutdownTool.Cancel();
        Toast("Desligamento cancelado");
        NotifyState();
    });

    /// <returns>The shortcuts that could not be registered.</returns>
    public List<string> RegisterHotkeys()
    {
        _hotkeys.UnregisterAll();
        var failed = new List<string>();
        if (!_hotkeys.Register(Settings.HotkeyDisplay, ToggleDisplay)) failed.Add(Settings.HotkeyDisplay);
        if (!_hotkeys.Register(Settings.HotkeyAudio, ToggleAudio)) failed.Add(Settings.HotkeyAudio);
        return failed;
    }

    /// <summary>While the user types a new shortcut, the current ones must not fire.</summary>
    public void PauseHotkeys() => _hotkeys.UnregisterAll();

    public void ShowHub()
    {
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    public void Quit()
    {
        IsExiting = true;
        _hotkeys.UnregisterAll();
        _tray.Dispose();
        Audio.Dispose();
        Shutdown();
    }

    private void Try(string what, Action action)
    {
        try { action(); }
        catch (Exception ex) { Toast($"Não foi possível {what}: {ex.Message}", force: true); }
    }

    private void Toast(string text, bool force = false)
    {
        // the open hub already shows the new state; the toast is for tray/hotkey use
        if (force || !_window.IsVisible) _tray.ShowBalloonTip(2000, "WinTools", text, Forms.ToolTipIcon.None);
    }

    // ---------- tray ----------

    private void CreateTray()
    {
        using var stream = GetResourceStream(new Uri("pack://application:,,,/Assets/wintools.ico")).Stream;
        _tray = new Forms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize),
            Text = "WinTools",
            Visible = true,
        };
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) ShowHub();
            else if (e.Button == Forms.MouseButtons.Right) ShowTrayMenu();
        };
    }

    private void ShowTrayMenu()
    {
        var menu = new ContextMenu { Placement = PlacementMode.MousePoint };

        menu.Items.Add(Item(DisplayTool.IsExtended ? "Alternar exibição (agora: estendida)" : "Alternar exibição (agora: só tela 1)",
            ToggleDisplay, Settings.HotkeyDisplay));
        menu.Items.Add(new Separator());
        menu.Items.Add(new MenuItem { Header = "Saída de áudio", InputGestureText = Settings.HotkeyAudio, IsEnabled = false });
        var current = Audio.DefaultId();
        foreach (var d in Audio.Outputs())
        {
            var item = Item(d.Name, () => SetAudio(d.Id));
            item.IsChecked = d.Id == current;
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        var at = ShutdownTool.ScheduledAt;
        menu.Items.Add(new MenuItem { Header = at is null ? "Desligar daqui a" : $"Desligar · agendado para {at:HH:mm}", IsEnabled = false });
        foreach (int h in ShutdownTool.PresetHours)
        {
            var item = Item(h == 1 ? "1 hora" : $"{h} horas", () => ScheduleShutdown(h), $"às {DateTime.Now.AddHours(h):HH:mm}");
            item.IsChecked = at is not null && ShutdownTool.Hours == h;
            menu.Items.Add(item);
        }
        if (at is not null) menu.Items.Add(Item("Cancelar desligamento", CancelShutdown));
        menu.Items.Add(new Separator());
        var startup = new MenuItem { Header = "Iniciar com o Windows", IsCheckable = true, IsChecked = AutoStart.IsEnabled };
        startup.Click += (_, _) => { AutoStart.IsEnabled = startup.IsChecked; NotifyState(); };
        menu.Items.Add(startup);
        menu.Items.Add(Item("Abrir WinTools", ShowHub));
        menu.Items.Add(Item("Sair", Quit));

        // a tray popup only closes on outside click if its window is in the foreground
        menu.Opened += (_, _) =>
        {
            if (PresentationSource.FromVisual(menu) is HwndSource src) SetForegroundWindow(src.Handle);
        };
        menu.IsOpen = true;
    }

    private static MenuItem Item(string header, Action action, string? gesture = null)
    {
        var item = new MenuItem { Header = header, InputGestureText = gesture ?? "" };
        item.Click += (_, _) => action();
        return item;
    }
}
