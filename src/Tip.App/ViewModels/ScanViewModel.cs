using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tip.App.Services;
using Tip.Core.Data;
using Tip.Core.Identify;
using Tip.Core.Mac;
using Tip.Core.Net;
using Tip.Core.Scanning;

namespace Tip.App.ViewModels;

public sealed partial class ScanRow(ScanHit hit, Vendor vendor, bool added) : CheckRow
{
    private DeviceIdentity _identity = DeviceIdentity.None;

    public string Ip => hit.Ip;
    public uint IpValue { get; } = Ipv4.TryParse(hit.Ip, out var v) ? v : 0;
    public string HostName => hit.HostName;
    public string Title => hit.HostName.Length > 0 ? hit.HostName : Product.Length > 0 ? Product : Vendor;
    public string Mac => hit.Mac ?? "";
    public string Vendor => Describe.Vendor(vendor);
    public string Product => Describe.Product(_identity.Kind, _identity.Model, vendor);
    public int PingValue => hit.Ms ?? int.MaxValue;
    public string PingText => hit.Ms switch { null => "ARP", 0 => "<1 ms", var ms => $"{ms} ms" };
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanAdd))] public partial bool IsAdded { get; set; } = added;
    public bool CanAdd => !IsAdded;
    public DeviceIdentity Identity { get => _identity; set { _identity = value; Refresh(); } }
    public void Refresh() { OnPropertyChanged(nameof(Product)); OnPropertyChanged(nameof(Title)); OnPropertyChanged(nameof(Vendor)); }
    public Device ToDevice() => new() { Ip = Ip, Name = HostName.Split('.')[0], Mac = Mac, Model = _identity.Model, Kind = _identity.Kind };
}

/// <summary>One entry of the network list.</summary>
public sealed record NetworkItem(NetworkChoice Network)
{
    public string Text => $"{Network.Name}  {Network.Cidr}";
    public string Adapter => Network.Adapter;
}

public sealed partial class ScanViewModel : ObservableObject
{
    private const int ConfirmAbove = 4096;
    /// <summary>More devices than this are not asked what they are, because it takes too long.</summary>
    private const int MaxIdentify = 1024;
    private readonly MainViewModel _main;
    private readonly ConcurrentQueue<ScanHit> _found = new();
    private readonly ConcurrentQueue<(string Ip, DeviceIdentity Identity)> _identified = new();
    private CancellationTokenSource? _cancel;
    private volatile int _done;
    private int _total;
    private Func<string> _result = () => ""; // kept so that a new language can show it again

    public ScanViewModel(MainViewModel main)
    {
        _main = main;
        Checks = new CheckGroup(() => Rows);
        Layout = new LayoutChoice(main.Session.Db, "scan", 0);
        Nmap = new NmapViewModel(main, this);
        ReadNetworks();
        Router = new RouterViewModel(main, Network?.Gateway);
        Rows.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasRows));
    }

    public NmapViewModel Nmap { get; }
    public RouterViewModel Router { get; }
    public ObservableCollection<ScanRow> Rows { get; } = [];
    public bool HasRows => Rows.Count > 0;
    public CheckGroup Checks { get; }
    public LayoutChoice Layout { get; }
    public IReadOnlyList<CheckRow> SelectedRows { get; set; } = [];

    /// <summary>Networks that this computer is connected to.</summary>
    public ObservableCollection<NetworkItem> Networks { get; } = [];
    public bool HasNetworks => Networks.Count > 0;
    [ObservableProperty] public partial NetworkItem? SelectedNetwork { get; set; }
    public NetworkChoice? Network => SelectedNetwork?.Network;
    /// <summary>Supplies the network part for the short form "1-254".</summary>
    public string? LocalAddress => Network?.Address ?? _main.Session.Network.PrimaryAddress;

    /// <summary>0 network, 1 nmap, 2 MikroTik.</summary>
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsNetwork), nameof(IsNmap), nameof(IsRouter))] public partial int Mode { get; set; }
    public bool IsNetwork => Mode == 0;
    public bool IsNmap => Mode == 1;
    public bool IsRouter => Mode == 2;
    [ObservableProperty] public partial string Range { get; set; } = "";
    [ObservableProperty] public partial string Error { get; set; } = "";
    [ObservableProperty] public partial string Summary { get; set; } = "";
    [ObservableProperty] public partial double Progress { get; set; }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowIntro), nameof(ShowNothing))] public partial bool IsRunning { get; set; }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowIntro), nameof(ShowNothing))] public partial bool HasRun { get; set; }
    public bool ShowIntro => !HasRun && !IsRunning;
    public bool ShowNothing => HasRun && !IsRunning && Rows.Count == 0;

    partial void OnRangeChanged(string value) => Error = "";
    partial void OnSelectedNetworkChanged(NetworkItem? value)
    {
        if (value is null) return;
        Range = value.Network.Cidr;
        if (!Nmap.IsRunning) Nmap.Target = value.Network.Cidr;
    }

    public static string Describe(RangeError e) => L.T($"Range.{e}");

    /// <summary>Keeps the choice when the list did not change, so that a typed range is not lost.</summary>
    private void ReadNetworks()
    {
        var now = _main.Session.Network.Networks.Select(n => new NetworkItem(n)).ToList();
        if (now.SequenceEqual(Networks)) return;
        var keep = now.FirstOrDefault(n => n.Network == Network);
        Networks.Clear();
        foreach (var n in now) Networks.Add(n);
        OnPropertyChanged(nameof(HasNetworks));
        SelectedNetwork = keep ?? now.FirstOrDefault();
    }

    [RelayCommand]
    private void Start()
    {
        if (IsRunning) return;
        if (string.IsNullOrWhiteSpace(Range)) Range = Network?.Cidr ?? "";
        if (!IpRange.TryParse(Range, LocalAddress, out var range, out var error)) { Error = Describe(error); return; }
        var n = range!.Addresses.Count;
        if (n <= ConfirmAbove) _ = RunAsync(range);
        else _main.Dialog = new ConfirmDialog(_main, L.T("Scan.LargeTitle"), L.F("Scan.Large", n), L.T("Scan.Start"), () => _ = RunAsync(range), false);
    }

    [RelayCommand] public void Stop() => _cancel?.Cancel();

    private async Task RunAsync(IpRange range)
    {
        Rows.Clear();
        Checks.Update();
        _found.Clear();
        _identified.Clear();
        (_done, _total, Progress, IsRunning) = (0, range.Addresses.Count, 0, true);
        using var cancel = _cancel = new CancellationTokenSource();
        _result = () => L.F("Scan.Done", Rows.Count);
        try { await Task.Run(() => ScanAndIdentifyAsync(range, cancel.Token)); }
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

    private async Task ScanAndIdentifyAsync(IpRange range, CancellationToken ct)
    {
        using var questions = _main.Session.Identifier.Start(ct);
        var asked = new ConcurrentBag<Task>();
        var vendors = _main.Session.Vendors;
        await _main.Session.Scanner.ScanAsync(range, hit =>
        {
            _found.Enqueue(hit);
            if (asked.Count < MaxIdentify) asked.Add(AskAsync(hit));
        }, n => { if (n > _done) _done = n; }, ct);
        await Task.WhenAll(asked);

        async Task AskAsync(ScanHit hit)
        {
            var identity = await questions.IdentifyAsync(hit.Ip, vendors.Lookup(hit.Mac), hit.HostName, ct).ConfigureAwait(false);
            if (!identity.IsEmpty) _identified.Enqueue((hit.Ip, identity));
        }
    }

    /// <summary>Moves results from background threads to the table.</summary>
    public void Tick()
    {
        Nmap.Tick();
        if (!IsRunning) return;
        var count = _identified.Count; // read first: the row of an identified device is then already in the other queue
        while (_found.TryDequeue(out var hit))
        {
            var row = new ScanRow(hit, _main.Session.Vendors.Lookup(hit.Mac), _main.Devices.HasIp(hit.Ip));
            Checks.Watch(row);
            var i = 0;
            while (i < Rows.Count && Rows[i].IpValue < row.IpValue) i++;
            Rows.Insert(i, row);
        }
        for (; count > 0 && _identified.TryDequeue(out var x); count--)
        {
            if (Rows.FirstOrDefault(r => r.Ip == x.Ip) is { } row) row.Identity = x.Identity;
            _main.Devices.Learn(x.Ip, x.Identity);
        }
        Progress = 100.0 * _done / Math.Max(1, _total);
        Summary = _done < _total ? L.F("Scan.Progress", _done, _total, Rows.Count) : L.F("Scan.Identifying", Rows.Count);
    }

    public void Refresh()
    {
        ReadNetworks();
        foreach (var r in Rows) { r.IsAdded = _main.Devices.HasIp(r.Ip); r.Refresh(); }
        if (!IsRunning && HasRun) Summary = _result();
        Error = "";
        Checks.Update();
        Nmap.Refresh();
        Router.Refresh();
    }

    [RelayCommand]
    private void Add(ScanRow row)
    {
        if (!_main.Devices.HasIp(row.Ip)) _main.Devices.Add(row.ToDevice());
        row.IsAdded = true;
    }

    /// <summary>Adds the checked devices, or all when none is checked.</summary>
    [RelayCommand]
    private void AddAll()
    {
        var rows = Checks.Any ? Checks.Checked.OfType<ScanRow>().ToList() : [.. Rows];
        var fresh = rows.Where(r => !_main.Devices.HasIp(r.Ip)).Select(r => r.ToDevice()).ToList();
        if (fresh.Count > 0) _main.Devices.AddMany(fresh); else _main.Say(L.T("Msg.NothingNew"));
        foreach (var r in rows) r.IsAdded = true;
        Checks.All = false;
    }

    private List<ScanRow> Targets => [.. (Checks.Any ? Checks.Checked : SelectedRows).OfType<ScanRow>()];

    [RelayCommand] private Task CopyIp() => _main.CopyAsync(string.Join(Environment.NewLine, Targets.Select(r => r.Ip)));
    [RelayCommand] private Task CopyMac() => _main.CopyAsync(string.Join(Environment.NewLine, Targets.Select(r => r.Mac).Where(m => m.Length > 0)));
    [RelayCommand] private Task CopyRows() => _main.CopyAsync(ViewModels.Describe.Table(Targets.Select(r => new[] { r.Ip, r.HostName, r.Mac, r.Vendor, r.Product, r.PingText })));
    [RelayCommand] private void CheckNmap() { if (Targets is { Count: > 0 } t) _main.CheckWithNmap(string.Join(", ", t.Select(r => r.Ip))); }
    [RelayCommand] private void Browser() { if (Targets.FirstOrDefault() is { } r) _main.Ui.OpenUri($"http://{r.Ip}/"); }
}
