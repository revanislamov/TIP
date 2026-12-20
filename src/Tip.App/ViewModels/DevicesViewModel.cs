using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tip.App.Services;
using Tip.Core.Data;
using Tip.Core.Identify;
using Tip.Core.Mac;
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
        Checks = new CheckGroup(() => View.OfType<DeviceRow>());
        foreach (var r in Rows) Checks.Watch(r);
        Layout = new LayoutChoice(_session.Db, "devices", 0);
        Changed();
    }

    public MainViewModel Main => _main;
    public ObservableCollection<DeviceRow> Rows { get; }
    public DataGridCollectionView View { get; }
    public CheckGroup Checks { get; }
    public LayoutChoice Layout { get; }
    public ObservableCollection<string> Groups { get; } = [];
    public IReadOnlyList<string> GroupNames => [.. Rows.Select(r => r.Group).Concat(StoredGroups).Where(g => g.Length > 0).Distinct().Order()];
    /// <summary>Groups that the user made. They stay when no device is in them.</summary>
    public IReadOnlyList<string> StoredGroups
    {
        get => (_session.Db.GetSetting("groups") ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        set => _session.Db.SetSetting("groups", string.Join('\n', value.Distinct()));
    }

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
    public IReadOnlyList<CheckRow> SelectedRows { get; set; } = [];
    /// <summary>The checked rows, or the selected ones when none is checked.</summary>
    private List<DeviceRow> Targets => [.. (Checks.Any ? Checks.Checked : SelectedRows).OfType<DeviceRow>()];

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
        Checks?.Update(); // null while the constructor runs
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
            Checks?.Watch(row);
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

    /// <summary>The name of a switch is shown on every device behind it.</summary>
    public void RefreshUplinks() { Load(); foreach (var r in Rows) if (r.Device.Parent != 0 || r.HasUplink) r.Refresh(); }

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
        var rows = Targets;
        if (rows.Count == 0) return;
        var text = rows.Count == 1 ? L.F("Delete.One", rows[0].Title) : L.F("Delete.Many", rows.Count);
        _main.Dialog = new ConfirmDialog(_main, L.T("Delete.Title"), text, L.T("Menu.Delete"), () =>
        {
            _session.Delete([.. rows.Select(r => r.Id)]);
            Selected = null;
            foreach (var r in rows) { _byId.Remove(r.Id); Rows.Remove(r); }
            Load(); // devices behind a deleted switch
            Changed();
        }, true);
    }

    [RelayCommand] private Task Copy() => _main.CopyAsync(string.Join(Environment.NewLine, Targets.Select(r => r.Ip)));
    [RelayCommand] private Task CopyMac() => _main.CopyAsync(string.Join(Environment.NewLine, Targets.Select(r => r.Mac).Where(m => m.Length > 0)));
    [RelayCommand] private Task CopyRows() => _main.CopyAsync(Describe.Table(Targets.Select(r => new[] { r.Ip, r.Name, r.Mac, r.Product, r.Group, r.Location })));

    [RelayCommand] private void ManageGroups() => _main.Dialog = new GroupsDialog(_main);

    [RelayCommand]
    private void Attach()
    {
        var rows = Targets;
        if (rows.Count > 0) _main.Dialog = new LinkDialog(_main, [.. rows.Select(r => r.Id)]);
    }

    [RelayCommand]
    private void Ignore()
    {
        var rows = Targets;
        if (rows.Count > 0) SetIgnored(rows, !(Selected ?? rows[0]).IsIgnored);
    }

    public void SetIgnored(IEnumerable<DeviceRow> rows, bool ignored)
    {
        foreach (var r in rows) if (r.IsIgnored != ignored) r.Save(r.Device with { Ignored = ignored });
    }

    [RelayCommand]
    private void SetGroup()
    {
        var rows = Targets;
        if (rows.Count > 0) _main.Dialog = new GroupDialog(_main, rows);
    }

    /// <summary>Keeps what a scan found out about a device in the list. Data that is already there stays.</summary>
    public void Learn(string ip, DeviceIdentity identity)
    {
        if (Rows.FirstOrDefault(r => r.Ip == ip) is not { } row) return;
        var d = row.Device;
        // A model replaces a bare brand name, and then its kind is the better one too: "Hikvision" was shown as a camera, "DS-7608" is a recorder.
        var better = identity.Model.Length > 0 && (d.Model.Length == 0 || (Brand.IsName(d.Model) && !Brand.IsName(identity.Model)));
        var kind = identity.Kind != DeviceKind.Unknown && (better || d.Kind == DeviceKind.Unknown) ? identity.Kind : d.Kind;
        var changed = d with { Model = better ? identity.Model : d.Model, Kind = kind };
        if (changed != d) row.Save(changed);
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
    [RelayCommand] private void Nmap() { if (Targets is { Count: > 0 } t) _main.CheckWithNmap(string.Join(", ", t.Select(r => r.Ip))); }

    [RelayCommand]
    private Task ExportList() => _main.ExportCsvAsync("TIP-devices",
        Rows.Select(r => new[] { r.Ip, r.Name, r.Group, r.StatusText, r.Mac, r.Vendor, r.Product, r.Location, r.Note })
            .Prepend([L.T("Col.Ip"), L.T("Col.Name"), L.T("Col.Group"), L.T("Col.Status"), L.T("Col.Mac"), L.T("Col.Vendor"), L.T("Col.Product"), L.T("Col.Location"), L.T("Col.Note")]));

    [RelayCommand]
    private Task ExportCable() => _main.ExportCsvAsync("TIP-cable-map",
        Rows.OrderBy(r => r.Location.Length == 0).ThenBy(r => r.Location, StringComparer.CurrentCulture).Select(r => new[] { r.Location, r.Name, r.Ip, r.Mac })
            .Prepend([L.T("Col.Location"), L.T("Col.Name"), L.T("Col.Ip"), L.T("Col.Mac")]));
}
