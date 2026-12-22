using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Threading;
using Tip.App.Services;
using Tip.App.ViewModels;
using Tip.App.Views;

namespace Tip.App;

public sealed partial class App : Application
{
    private TipSession? _session;
    private MainViewModel? _main;
    private MainWindow? _window;
    private WindowPlacement? _placement;
    private TrayIcon? _tray;
    private WindowIcon? _normalIcon, _alertIcon;
    private bool _exiting;

    /// <summary>Set by the entry project before the app starts.</summary>
    public static Func<TipSession>? CreateSession { get; set; }
    public static bool StartHidden { get; set; }
    /// <summary>False when the desktop shows no tray icons. Then a hidden window could not be brought back, so it is never hidden.</summary>
    public static bool TrayAvailable { get; set; } = true;
    /// <summary>Runs on the UI thread when the window and the tray icon exist.</summary>
    public static Action<App>? Started { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && CreateSession is not null) StartDesktop(desktop);
        base.OnFrameworkInitializationCompleted();
    }

    private void StartDesktop(IClassicDesktopStyleApplicationLifetime desktop)
    {
        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        _session = CreateSession!();
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            _session.Log(e.Exception);
            _main?.Say(L.T("Msg.Error"));
            e.Handled = true;
        };
        _window = new MainWindow();
        _main = new MainViewModel(_session, _window);
        _window.DataContext = _main;
        _placement = new WindowPlacement(_window, _session.Db);
        _ = new AlertWindow(_main.Cable, _session.Platform.Motion.AnimationsEnabled);
        _window.Closing += (_, e) =>
        {
            if (_exiting || e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown) return;
            e.Cancel = true;
            _placement.Save();
            if (_main.Settings.Tray && TrayAvailable) _window.Hide(); else Exit();
        };
        desktop.Exit += (_, _) =>
        {
            if (_tray is not null) _tray.IsVisible = false;
            _main.Scan.Stop();
            _main.Scan.Nmap.Stop(); // ends the nmap process
            Task.Run(async () => await _session.DisposeAsync()).Wait(TimeSpan.FromSeconds(5));
        };

        CreateTray();
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background, (_, _) =>
        {
            _main.Tick();
            var icon = _main.HasOutage ? _alertIcon : _normalIcon;
            if (_tray!.Icon != icon) _tray.Icon = icon;
        });
        timer.Start();
        _session.Monitor.Start();
        if (!StartHidden || !TrayAvailable) ShowMain();
        Started?.Invoke(this);
    }

    private void CreateTray()
    {
        static WindowIcon Load(string name) => new(AssetLoader.Open(new Uri($"avares://Tip.App/Assets/{name}")));
        (_normalIcon, _alertIcon) = (Load("tip.ico"), Load("tip-alert.ico"));
        var open = new NativeMenuItem();
        var exit = new NativeMenuItem();
        open.Click += (_, _) => ShowMain();
        exit.Click += (_, _) => Exit();
        void Texts() { open.Header = L.T("Tray.Open"); exit.Header = L.T("Tray.Exit"); }
        Texts();
        L.Changed += Texts;
        _tray = new TrayIcon { Icon = _normalIcon, ToolTipText = "TIP", Menu = [open, new NativeMenuItemSeparator(), exit], IsVisible = true };
        _tray.Clicked += (_, _) => ShowMain();
        TrayIcon.SetIcons(this, [_tray]);
    }

    public void ShowMain() => _placement?.Show();

    public void Exit()
    {
        _exiting = true;
        if (_window is { IsVisible: true }) _placement?.Save();
        (ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
    }
}
