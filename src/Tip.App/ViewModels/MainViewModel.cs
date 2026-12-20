using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tip.App.Services;
using Tip.Core.Data;

namespace Tip.App.ViewModels;

/// <summary>What the view models need from the window.</summary>
public interface IUi
{
    Task<Stream?> SaveFileAsync(string name, string extension);
    Task<Stream?> OpenFileAsync(string extension);
    Task CopyAsync(string text);
    void OpenUri(string uri);
}

public sealed partial class MainViewModel : ObservableObject
{
    private DateTimeOffset _noticeUntil;

    public MainViewModel(TipSession session, IUi ui)
    {
        Session = session;
        Ui = ui;
        Settings = new SettingsViewModel(this);
        Devices = new DevicesViewModel(this);
        Scan = new ScanViewModel(this);
        Map = new MapViewModel(this);
        Cable = new CableViewModel(this);
        History = new HistoryViewModel(this);
    }

    public TipSession Session { get; }
    public IUi Ui { get; }
    public DevicesViewModel Devices { get; } = null!;
    public ScanViewModel Scan { get; } = null!;
    public MapViewModel Map { get; } = null!;
    public CableViewModel Cable { get; } = null!;
    public HistoryViewModel History { get; } = null!;
    public SettingsViewModel Settings { get; } = null!;

    /// <summary>0 devices, 1 scan, 2 cable, 3 map, 4 history, 5 settings.</summary>
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Page))] public partial int PageIndex { get; set; }
    public object Page => PageIndex switch { 1 => Scan, 2 => Cable, 3 => Map, 4 => History, 5 => Settings, _ => Devices };

    [ObservableProperty] public partial DialogViewModel? Dialog { get; set; }
    [ObservableProperty] public partial string Notice { get; set; } = "";
    [ObservableProperty] public partial bool ConnectionLost { get; set; }
    [ObservableProperty] public partial bool HasOutage { get; set; }

    partial void OnPageIndexChanged(int value)
    {
        if (value == 1) Scan.Refresh();
        if (value == 2) Cable.Refresh();
        if (value == 3) Map.Refresh();
        if (value == 5) Settings.Refresh();
    }

    /// <summary>Called four times per second by the window.</summary>
    public void Tick()
    {
        var now = DateTimeOffset.UtcNow;
        Devices.Apply(Session.Monitor.TakeUpdates(), now);
        Cable.Tick(now);
        Scan.Tick();
        if (PageIndex == 3) Map.Tick();
        if (PageIndex == 4) History.Tick();
        ConnectionLost = Session.Monitor.ConnectionLost;
        HasOutage = Session.OngoingOutages > 0;
        if (Notice.Length > 0 && now > _noticeUntil) Notice = "";
    }

    public void Say(string text) { Notice = text; _noticeUntil = DateTimeOffset.UtcNow.AddSeconds(5); }

    public void RefreshTexts()
    {
        Devices.Refresh();
        Scan.Refresh();
        Cable.Refresh();
        Map.Refresh();
        History.Refresh();
        Settings.Refresh();
    }

    public void CheckWithNmap(string ip)
    {
        Scan.Mode = 1;
        Scan.Nmap.Target = ip;
        PageIndex = 1;
    }

    /// <summary>Copies what was clicked, for example an address.</summary>
    [RelayCommand]
    public async Task CopyAsync(string text)
    {
        if (text.Length == 0) { Say(L.T("Msg.NothingToCopy")); return; }
        await Ui.CopyAsync(text);
        Say(text.Length <= 60 && !text.Contains('\n') ? L.F("Msg.CopiedText", text) : L.T("Msg.Copied"));
    }

    public Task ExportCsvAsync(string name, IEnumerable<IReadOnlyList<string>> rows) =>
        SaveAsync($"{name}-{DateTime.Now:yyyy-MM-dd}", "csv", s => Csv.Write(s, rows));

    public async Task SaveAsync(string name, string extension, Action<Stream> write)
    {
        try
        {
            await using var file = await Ui.SaveFileAsync(name, extension);
            if (file is null) return;
            write(file);
            Say(L.T("Msg.Saved"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Session.Log(e); Say(L.T("Msg.SaveFailed")); }
    }

    [RelayCommand]
    private Task Report() => SaveAsync($"TIP-report-{DateTime.Now:yyyy-MM-dd}", "html", s => SiteReport.Write(this, s));

    [RelayCommand]
    private void AddDevice() { PageIndex = 0; Devices.NewCommand.Execute(null); }
}
