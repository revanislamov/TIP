using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tip.App.Services;
using Tip.Core.Data;
using Tip.Core.Monitoring;
using Tip.Core.Platform;

namespace Tip.App.ViewModels;

public sealed partial class DevicesViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly TipSession _session;
    private readonly Dictionary<long, DeviceRow> _byId = [];

    public DevicesViewModel(MainViewModel main)
    {
        _main = main;
        _session = main.Session;
        Rows = [];
        Load();
        View = new DataGridCollectionView(Rows) { Filter = o => o is DeviceRow r && Passes(r) };
        Changed();
    }

    public ObservableCollection<DeviceRow> Rows { get; }
    public DataGridCollectionView View { get; }
    public ObservableCollection<string> Groups { get; } = [];
    public IReadOnlyList<string> GroupNames => [.. Rows.Select(r => r.Group).Where(g => g.Length > 0).Distinct().Order()];

    [ObservableProperty] public partial string Search { get; set; } = "";
    /// <summary>0 all, 1 online, 2 offline.</summary>
    [ObservableProperty] public partial int StatusFilter { get; set; }
    /// <summary>0 is "all groups".</summary>
    [ObservableProperty] public partial int GroupIndex { get; set; }
    [ObservableProperty] public partial DeviceRow? Selected { get; set; }
    [ObservableProperty] public partial bool IsEmpty { get; set; }
    [ObservableProperty] public partial bool NoMatch { get; set; }
    [ObservableProperty] public partial int OnlineCount { get; set; }
    [ObservableProperty] public partial int OfflineCount { get; set; }

    /// <summary>All selected rows; kept up to date by the view.</summary>
    public IReadOnlyList<DeviceRow> SelectedRows { get; set; } = [];

    public ITerminalLauncher Terminal => _session.Platform.Terminal;
    public IRemoteAccess Remote => _session.Platform.Remote;

    partial void OnSearchChanged(string value) => Filter();
    partial void OnStatusFilterChanged(int value) => Filter();
    partial void OnGroupIndexChanged(int value) { if (value >= 0) Filter(); }

    private bool Passes(DeviceRow r) =>
        (StatusFilter == 0 || (StatusFilter == 1 ? r.IsOnline : r.IsOffline))
        && (GroupIndex <= 0 || GroupIndex >= Groups.Count || r.Group == Groups[GroupIndex])
        && r.Matches((Search ?? "").Trim());

    private void Filter()
    {
        var keep = Selected;
        View.Refresh();
        if (keep is not null && View.Contains(keep)) Selected = keep;
        IsEmpty = Rows.Count == 0;
        NoMatch = Rows.Count > 0 && View.Count == 0;
    }

    private void Load()
    {
        foreach (var d in _session.Devices)
        {
            if (_byId.TryGetValue(d.Id, out var known))
            {
                if (known.Device != d) known.Show(d);
                continue;
            }
            var row = new DeviceRow(_session, d);
            _byId.Add(d.Id, row);
            Rows.Add(row);
        }
    }

    public DeviceRow? Find(long id) => _byId.GetValueOrDefault(id);
    public bool HasIp(string ip) => Rows.Any(r => r.Ip == ip);

    /// <summary>Updates groups, filter and empty states after the list was edited.</summary>
    public void Changed()
    {
        var group = GroupIndex > 0 && GroupIndex < Groups.Count ? Groups[GroupIndex] : null;
        Groups.Clear();
        Groups.Add(L.T("Filter.AllGroups"));
        foreach (var g in GroupNames) Groups.Add(g);
        GroupIndex = Math.Max(0, group is null ? 0 : Groups.IndexOf(group));
        Count();
        Filter();
    }

    private void Count()
    {
        OnlineCount = Rows.Count(r => r.IsOnline);
        OfflineCount = Rows.Count(r => r.IsOffline);
    }

    public void Add(Device d) { _session.Add(d); Load(); Changed(); }

    public void AddMany(IReadOnlyCollection<Device> devices)
    {
        _session.AddMany(devices);
        Load();
        Changed();
        _main.Say(L.F("Msg.Added", devices.Count));
    }

    /// <summary>Shows the data again after an import. Keeps the rows, because open alerts use them too.</summary>
    public void Reload()
    {
        Load();
        Changed();
    }

    public void Refresh() { foreach (var r in Rows) r.Refresh(); Changed(); }

    public void Apply(IReadOnlyList<DeviceUpdate> updates, DateTimeOffset now)
    {
        var changed = false;
        foreach (var u in updates) if (_byId.TryGetValue(u.Id, out var row)) changed |= row.Apply(u, now);
        while (_session.MacUpdates.TryDequeue(out var m))
            if (_byId.TryGetValue(m.Id, out var row) && row.Mac != m.Mac) row.Save(row.Device with { Mac = m.Mac });
        foreach (var r in Rows) if (r.IsOffline) r.UpdateTexts(now);
        if (!changed) return;
        Count();
        if (StatusFilter != 0) Filter();
    }

    [RelayCommand] private void New() => _main.Dialog = new DeviceDialog(_main, null);
    [RelayCommand] private void Bulk() => _main.Dialog = new BulkDialog(_main);
    [RelayCommand] private void Edit() { if (Selected is { } r) _main.Dialog = new DeviceDialog(_main, r); }
    [RelayCommand] private void GoScan() => _main.PageIndex = 1;
    [RelayCommand] private void ClosePanel() => Selected = null;
    [RelayCommand] private void PingNow() => _session.Monitor.PingNow();
    [RelayCommand] private void ClearFilter() { Search = ""; StatusFilter = 0; GroupIndex = 0; }

    [RelayCommand]
    private void Delete()
    {
        var rows = SelectedRows.ToList();
        if (rows.Count == 0) return;
        var text = rows.Count == 1 ? L.F("Delete.One", rows[0].Title) : L.F("Delete.Many", rows.Count);
        _main.Dialog = new ConfirmDialog(_main, L.T("Delete.Title"), text, L.T("Menu.Delete"), () =>
        {
            _session.Delete([.. rows.Select(r => r.Id)]);
            Selected = null;
            foreach (var r in rows) { _byId.Remove(r.Id); Rows.Remove(r); }
            Changed();
        }, true);
    }

    [RelayCommand]
    private async Task Copy()
    {
        if (SelectedRows.Count == 0) return;
        await _main.Ui.CopyAsync(string.Join(Environment.NewLine, SelectedRows.Select(r => r.Ip)));
        _main.Say(L.T("Msg.Copied"));
    }

    private void Open(Action<string> action)
    {
        if (Selected is not { } r) return;
        try { action(r.Ip); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { _session.Log(e); _main.Say(L.T("Msg.OpenFailed")); }
    }

    [RelayCommand] private void Browser() => Open(ip => _main.Ui.OpenUri($"http://{ip}/"));
    [RelayCommand] private void Ping() => Open(Terminal.Ping);
    [RelayCommand] private void Trace() => Open(Terminal.TraceRoute);
    [RelayCommand] private void Rdp() => Open(Remote.OpenRemoteDesktop);
    [RelayCommand] private void Shares() => Open(Remote.OpenSharedFolders);
    [RelayCommand] private void Nmap() { if (Selected is { } r) _main.CheckWithNmap(r.Ip); }

    [RelayCommand]
    private Task ExportList() => _main.ExportCsvAsync("TIP-devices",
        Rows.Select(r => new[] { r.Ip, r.Name, r.Group, r.StatusText, r.Mac, r.Vendor, r.Location, r.Note })
            .Prepend([L.T("Col.Ip"), L.T("Col.Name"), L.T("Col.Group"), L.T("Col.Status"), L.T("Col.Mac"), L.T("Col.Vendor"), L.T("Col.Location"), L.T("Col.Note")]));

    [RelayCommand]
    private Task ExportCable() => _main.ExportCsvAsync("TIP-cable-map",
        Rows.OrderBy(r => r.Location.Length == 0).ThenBy(r => r.Location, StringComparer.CurrentCulture).Select(r => new[] { r.Location, r.Name, r.Ip, r.Mac })
            .Prepend([L.T("Col.Location"), L.T("Col.Name"), L.T("Col.Ip"), L.T("Col.Mac")]));
}
