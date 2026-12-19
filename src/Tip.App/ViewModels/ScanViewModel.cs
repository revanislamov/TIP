using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tip.App.Services;
using Tip.Core.Data;
using Tip.Core.Mac;
using Tip.Core.Net;
using Tip.Core.Nmap;
using Tip.Core.Scanning;

namespace Tip.App.ViewModels;

public sealed partial class ScanRow(ScanHit hit, Vendor vendor, bool added) : ObservableObject
{
    public string Ip => hit.Ip;
    public uint IpValue { get; } = Ipv4.TryParse(hit.Ip, out var v) ? v : 0;
    public string HostName => hit.HostName;
    public string Mac => hit.Mac ?? "";
    public string Vendor => vendor.Kind switch { VendorKind.Known => vendor.Name, VendorKind.Random => L.T("Vendor.Random"), _ => "" };
    public int PingValue => hit.Ms ?? int.MaxValue;
    public string PingText => hit.Ms switch { null => "ARP", 0 => "<1 ms", var ms => $"{ms} ms" };
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanAdd))] public partial bool IsAdded { get; set; } = added;
    public bool CanAdd => !IsAdded;
    public Device ToDevice() => new() { Ip = Ip, Name = HostName.Split('.')[0], Mac = Mac };
}

public sealed partial class ScanViewModel : ObservableObject
{
    private const int ConfirmAbove = 4096;
    private readonly MainViewModel _main;
    private readonly ConcurrentQueue<ScanHit> _found = new();
    private CancellationTokenSource? _cancel;
    private volatile int _done;
    private int _total;
    private Func<string> _result = () => ""; // kept so that a new language can show it again

    public ScanViewModel(MainViewModel main)
    {
        _main = main;
        Nmap = new NmapViewModel(main);
        if (Ipv4.TryParse(main.Session.Network.PrimaryAddress, out var own)) Range = Ipv4.Format(own & 0xFFFFFF00) + "/24";
        Rows.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasRows));
    }

    public NmapViewModel Nmap { get; }
    public ObservableCollection<ScanRow> Rows { get; } = [];
    public bool HasRows => Rows.Count > 0;

    /// <summary>0 network, 1 nmap.</summary>
    [ObservableProperty] public partial int Mode { get; set; }
    [ObservableProperty] public partial string Range { get; set; } = "";
    [ObservableProperty] public partial string Error { get; set; } = "";
    [ObservableProperty] public partial string Summary { get; set; } = "";
    [ObservableProperty] public partial double Progress { get; set; }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowIntro), nameof(ShowNothing))] public partial bool IsRunning { get; set; }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowIntro), nameof(ShowNothing))] public partial bool HasRun { get; set; }
    public bool ShowIntro => !HasRun && !IsRunning;
    public bool ShowNothing => HasRun && !IsRunning && Rows.Count == 0;

    partial void OnRangeChanged(string value) => Error = "";

    public static string Describe(RangeError e) => L.T($"Range.{e}");

    [RelayCommand]
    private void Start()
    {
        if (IsRunning) return;
        if (!IpRange.TryParse(Range, _main.Session.Network.PrimaryAddress, out var range, out var error)) { Error = Describe(error); return; }
        var n = range!.Addresses.Count;
        if (n <= ConfirmAbove) _ = RunAsync(range);
        else _main.Dialog = new ConfirmDialog(_main, L.T("Scan.LargeTitle"), L.F("Scan.Large", n), L.T("Scan.Start"), () => _ = RunAsync(range), false);
    }

    [RelayCommand] public void Stop() => _cancel?.Cancel();

    private async Task RunAsync(IpRange range)
    {
        Rows.Clear();
        _found.Clear();
        (_done, _total, Progress, IsRunning) = (0, range.Addresses.Count, 0, true);
        using var cancel = _cancel = new CancellationTokenSource();
        _result = () => L.F("Scan.Done", Rows.Count);
        try { await Task.Run(() => _main.Session.Scanner.ScanAsync(range, _found.Enqueue, n => { if (n > _done) _done = n; }, cancel.Token)); }
        catch (OperationCanceledException) { _result = () => L.F("Scan.Stopped", Rows.Count); }
        catch (Exception e)
        {
            _main.Session.Log(e);
            _result = () => L.T("Msg.Error");
        }
        _cancel = null;
        Tick();
        HasRun = true;
        IsRunning = false;
        Summary = _result();
    }

    /// <summary>Moves results from background threads to the table.</summary>
    public void Tick()
    {
        Nmap.Tick();
        if (!IsRunning) return;
        while (_found.TryDequeue(out var hit))
        {
            var row = new ScanRow(hit, _main.Session.Vendors.Lookup(hit.Mac), _main.Devices.HasIp(hit.Ip));
            var i = 0;
            while (i < Rows.Count && Rows[i].IpValue < row.IpValue) i++;
            Rows.Insert(i, row);
        }
        Progress = 100.0 * _done / Math.Max(1, _total);
        Summary = L.F("Scan.Progress", _done, _total, Rows.Count);
    }

    public void Refresh()
    {
        foreach (var r in Rows) r.IsAdded = _main.Devices.HasIp(r.Ip);
        if (!IsRunning && HasRun) Summary = _result();
        Error = "";
        Nmap.Refresh();
    }

    [RelayCommand]
    private void Add(ScanRow row)
    {
        if (!_main.Devices.HasIp(row.Ip)) _main.Devices.Add(row.ToDevice());
        row.IsAdded = true;
    }

    [RelayCommand]
    private void AddAll()
    {
        var fresh = Rows.Where(r => !_main.Devices.HasIp(r.Ip)).Select(r => r.ToDevice()).ToList();
        if (fresh.Count > 0) _main.Devices.AddMany(fresh);
        foreach (var r in Rows) r.IsAdded = true;
    }
}

public sealed record NmapHostRow(NmapHost Host)
{
    public string Title => Host.HostName.Length > 0 ? $"{Host.Ip}  {Host.HostName}" : Host.Ip;
    public string Os => Host.Os;
    public bool HasPorts => Host.Ports.Count > 0;
    public IReadOnlyList<NmapPort> Ports => Host.Ports;
}

public sealed partial class NmapViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly ConcurrentQueue<NmapHost> _found = new();
    private CancellationTokenSource? _cancel;
    private string? _path;
    private double _percent = -1;
    private Func<string> _result = () => "";

    public NmapViewModel(MainViewModel main)
    {
        _main = main;
        Recheck();
        Hosts.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasHosts));
    }

    public ObservableCollection<NmapHostRow> Hosts { get; } = [];
    public bool HasHosts => Hosts.Count > 0;
    [ObservableProperty] public partial bool IsInstalled { get; set; }
    [ObservableProperty] public partial string Version { get; set; } = "";
    [ObservableProperty] public partial string Target { get; set; } = "";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(NeedsAdmin))] public partial int ProfileIndex { get; set; }
    [ObservableProperty] public partial string Error { get; set; } = "";
    [ObservableProperty] public partial string Summary { get; set; } = "";
    [ObservableProperty] public partial double Progress { get; set; }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowIntro))] public partial bool IsRunning { get; set; }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowIntro))] public partial bool HasRun { get; set; }
    public bool ShowIntro => !HasRun && !IsRunning;
    public bool NeedsAdmin => (NmapProfile)ProfileIndex == NmapProfile.OperatingSystem && !_main.Session.Platform.Privileges.IsElevated;

    partial void OnTargetChanged(string value) => Error = "";
    partial void OnProfileIndexChanged(int value) => Error = "";

    [RelayCommand]
    private void Recheck()
    {
        _path = _main.Session.Platform.Nmap.Find();
        IsInstalled = _path is not null;
        if (_path is not null) _ = ReadVersionAsync(_path);
    }

    private async Task ReadVersionAsync(string path)
    {
        Version = await NmapRunner.VersionAsync(path, CancellationToken.None) ?? "";
        _main.Settings.Refresh();
    }

    [RelayCommand] private void Install() => _main.Ui.OpenUri("https://nmap.org/download.html");
    [RelayCommand] public void Stop() => _cancel?.Cancel();

    [RelayCommand]
    private async Task Start()
    {
        if (IsRunning || _path is null) return;
        if (NeedsAdmin) { Error = L.T("Nmap.NeedsAdmin"); return; }
        if (!IpRange.TryParse(Target, _main.Session.Network.PrimaryAddress, out var range, out var error)) { Error = ScanViewModel.Describe(error); return; }
        Hosts.Clear();
        _found.Clear();
        (_percent, Progress, IsRunning) = (-1, 0, true);
        using var cancel = _cancel = new CancellationTokenSource();
        var profile = (NmapProfile)ProfileIndex;
        try
        {
            var r = await Task.Run(() => NmapRunner.RunAsync(_path, profile, range!, p => Volatile.Write(ref _percent, p), _found.Enqueue, cancel.Token));
            _result = () => r.Completed ? L.F("Nmap.Done", r.Hosts.Count) : L.F("Nmap.Failed", r.Error.Length > 0 ? r.Error : L.T("Nmap.UnknownError"));
        }
        catch (OperationCanceledException) { _result = () => L.F("Scan.Stopped", Hosts.Count); }
        catch (Exception e)
        {
            _main.Session.Log(e);
            _result = () => L.F("Nmap.Failed", e.Message);
        }
        _cancel = null;
        Tick();
        HasRun = true;
        IsRunning = false;
        Summary = _result();
    }

    public void Tick()
    {
        if (!IsRunning) return;
        while (_found.TryDequeue(out var h)) Hosts.Add(new NmapHostRow(h));
        var p = Volatile.Read(ref _percent);
        Progress = Math.Max(0, p);
        Summary = p < 0 ? L.T("Nmap.Running") : L.F("Nmap.RunningPercent", (int)p);
    }

    public void Refresh() { Error = ""; if (!IsRunning) Summary = _result(); }
}
