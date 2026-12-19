using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tip.App.Services;
using Tip.Core.Data;
using Tip.Core.MikroTik;
using Tip.Core.Net;

namespace Tip.App.ViewModels;

public sealed partial class RouterClientRow(RouterClient client, string vendor, bool added) : CheckRow
{
    public string Ip => client.Ip;
    public uint IpValue { get; } = Ipv4.TryParse(client.Ip, out var v) ? v : uint.MaxValue;
    public string Name => client.Name;
    public string Mac => client.Mac;
    public string Vendor => client.Model.Length > 0 ? client.Model : vendor;
    public string Port => client.Port;
    public string Vlan => client.Vlan;
    public int VlanValue { get; } = int.TryParse(client.Vlan, out var id) ? id : 0;
    [ObservableProperty] public partial bool IsAdded { get; set; } = added;
}

/// <summary>Reads devices, VLANs and ports from a MikroTik router.</summary>
public sealed partial class RouterViewModel : ObservableObject
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);
    private readonly MainViewModel _main;
    private readonly string? _winBox;
    private Func<string> _result = () => "";

    public RouterViewModel(MainViewModel main, string? gateway)
    {
        _main = main;
        Address = main.Session.Db.GetSetting("mikrotik.address") ?? gateway ?? "";
        User = main.Session.Db.GetSetting("mikrotik.user") ?? "admin";
        Tls = main.Session.Db.GetSetting("mikrotik.tls") == "on";
        Checks = new CheckGroup(() => Clients);
        _winBox = main.Session.Platform.WinBox?.Find();
    }

    [ObservableProperty] public partial string Address { get; set; }
    [ObservableProperty] public partial string User { get; set; }
    /// <summary>Kept only in memory.</summary>
    [ObservableProperty] public partial string Password { get; set; } = "";
    [ObservableProperty] public partial bool Tls { get; set; }
    [ObservableProperty] public partial string Error { get; set; } = "";
    [ObservableProperty] public partial string Summary { get; set; } = "";
    [ObservableProperty] public partial bool IsRunning { get; set; }
    [ObservableProperty] public partial bool HasData { get; set; }
    /// <summary>0 devices, 1 VLANs, 2 ports.</summary>
    [ObservableProperty] public partial int Section { get; set; }
    [ObservableProperty] public partial IReadOnlyList<RouterVlan> Vlans { get; set; } = [];
    [ObservableProperty] public partial IReadOnlyList<RouterPort> Ports { get; set; } = [];

    public ObservableCollection<RouterClientRow> Clients { get; } = [];
    public CheckGroup Checks { get; }
    public IReadOnlyList<CheckRow> SelectedRows { get; set; } = [];
    public bool WinBoxSupported => _main.Session.Platform.WinBox is not null;

    partial void OnAddressChanged(string value) => Error = "";
    partial void OnPasswordChanged(string value) => Error = "";

    [RelayCommand]
    private async Task Read()
    {
        if (IsRunning) return;
        Error = "";
        var ip = (Address ?? "").Trim();
        if (!Ipv4.TryParseHost(ip, out _)) { Error = L.T("Dialog.BadIp"); return; }
        var db = _main.Session.Db;
        var pin = $"mikrotik.cert.{ip}";
        var (user, password, tls, known) = ((User ?? "").Trim(), Password ?? "", Tls, db.GetSetting(pin));
        IsRunning = true;
        Summary = L.T("Router.Reading");
        using var cancel = new CancellationTokenSource(Limit);
        try
        {
            var (data, certificate) = await Task.Run(async () =>
            {
                await using var client = await RouterOsClient.ConnectAsync(ip, tls ? RouterOsClient.TlsPort : RouterOsClient.PlainPort, tls, user, password, known, cancel.Token);
                return (await RouterReader.ReadAsync(client, cancel.Token), client.Fingerprint);
            });
            foreach (var (key, value) in new[] { ("mikrotik.address", ip), ("mikrotik.user", user), ("mikrotik.tls", tls ? "on" : "off") }) db.SetSetting(key, value);
            if (certificate.Length > 0) db.SetSetting(pin, certificate);
            Show(data);
        }
        catch (RouterOsException e) when (e.Problem == RouterOsProblem.CertificateChanged)
        {
            _main.Dialog = new ConfirmDialog(_main, L.T("Router.CertTitle"), L.T("Router.CertText"), L.T("Router.CertAccept"), () => { db.SetSetting(pin, ""); _ = Read(); }, true);
        }
        catch (RouterOsException e)
        {
            Error = e.Problem switch
            {
                RouterOsProblem.WrongLogin => L.F("Router.WrongLogin", e.Message),
                RouterOsProblem.NotReachable => L.T(tls ? "Router.NotReachableTls" : "Router.NotReachable"),
                _ => L.T("Router.Strange"),
            };
        }
        catch (OperationCanceledException) { Error = L.T(tls ? "Router.NotReachableTls" : "Router.NotReachable"); }
        IsRunning = false;
        Summary = _result();
    }

    public void Show(RouterSnapshot d)
    {
        Clients.Clear();
        foreach (var c in d.Clients)
        {
            var row = new RouterClientRow(c, Describe.Vendor(_main.Session.Vendors.Lookup(c.Mac)), _main.Devices.HasIp(c.Ip));
            Checks.Watch(row);
            Clients.Add(row);
        }
        (Vlans, Ports, HasData) = (d.Vlans, d.Ports, true);
        _result = () => L.F("Router.Done", string.Join(", ", new[] { d.Identity, d.Board, d.Version }.Where(t => t.Length > 0)), d.Clients.Count, d.Vlans.Count);
        Summary = _result();
        Checks.Update();
    }

    private List<RouterClientRow> Targets => [.. (Checks.Any ? Checks.Checked : SelectedRows).OfType<RouterClientRow>()];

    [RelayCommand] private Task CopyIp() => _main.CopyAsync(string.Join(Environment.NewLine, Targets.Select(r => r.Ip).Where(t => t.Length > 0)));
    [RelayCommand] private Task CopyMac() => _main.CopyAsync(string.Join(Environment.NewLine, Targets.Select(r => r.Mac)));
    [RelayCommand] private Task CopyRows() => _main.CopyAsync(Describe.Table(Targets.Select(r => new[] { r.Ip, r.Name, r.Mac, r.Vendor, r.Port, r.Vlan })));
    [RelayCommand] private Task CopyVlans() => _main.CopyAsync(Describe.Table(Vlans.Select(v => new[] { v.Id, v.Name, v.Interface, v.Ports, v.Address })));

    /// <summary>Adds the checked devices, or all when none is checked. The router port becomes the cable location.</summary>
    [RelayCommand]
    private void Add()
    {
        var rows = (Checks.Any ? Checks.Checked.OfType<RouterClientRow>() : Clients).Where(r => r.Ip.Length > 0).DistinctBy(r => r.Ip).ToList();
        var fresh = rows.Where(r => !_main.Devices.HasIp(r.Ip)).Select(r => new Device
        {
            Ip = r.Ip, Name = r.Name, Mac = r.Mac, Location = r.Port, Group = r.Vlan.Length > 0 ? $"VLAN {r.Vlan}" : "",
        }).ToList();
        if (fresh.Count > 0) _main.Devices.AddMany(fresh); else _main.Say(L.T("Msg.NothingNew"));
        Refresh();
        Checks.All = false;
    }

    [RelayCommand]
    private void ScanVlan(RouterVlan vlan)
    {
        _main.Scan.Range = vlan.Range;
        _main.Scan.Mode = 0;
    }

    [RelayCommand]
    private void OpenWinBox()
    {
        var path = _winBox ?? _main.Session.Platform.WinBox?.Find();
        if (path is null) { _main.Ui.OpenUri("https://mikrotik.com/download/winbox"); return; }
        try { _main.Session.Platform.WinBox!.Open(path, (Address ?? "").Trim(), (User ?? "").Trim()); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { _main.Session.Log(e); _main.Say(L.T("Msg.OpenFailed")); }
    }

    public void Refresh()
    {
        foreach (var r in Clients) r.IsAdded = _main.Devices.HasIp(r.Ip);
        if (!IsRunning) Summary = _result();
        Checks.Update();
    }
}
