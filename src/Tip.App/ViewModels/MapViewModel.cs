using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tip.App.Services;
using Tip.Core.Data;
using Tip.Core.Monitoring;
using Tip.Core.Topology;

namespace Tip.App.ViewModels;

public enum MapState { Unknown, Online, Offline, Ignored }

/// <param name="IsCause">The fault is probably here, because everything behind it is offline too.</param>
public sealed record MapLabel(string Title, string Line, string Port, DeviceKind Kind, MapState State, bool IsCause, bool IsHub);

/// <summary>The topology: which device is connected to which switch.</summary>
public sealed partial class MapViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly HashSet<long> _collapsed = [];
    private NetworkMap? _network;

    public MapViewModel(MainViewModel main)
    {
        _main = main;
        foreach (var id in (_main.Session.Db.GetSetting("map.collapsed") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
            if (long.TryParse(id, out var n)) _collapsed.Add(n);
        _main.Devices.Rows.CollectionChanged += (_, _) => _network = null;
        Layout = new MapLayout(Network, _collapsed);
    }

    /// <summary>Asks the view to draw again.</summary>
    public event Action? Changed;

    public MainViewModel Main => _main;
    public NetworkMap Network => _network ??= Build();
    [ObservableProperty] public partial MapLayout Layout { get; set; }
    public HashSet<long> Selection { get; } = [];
    public bool HasSelection => Selection.Count > 0;
    public bool IsSingle => Selection.Count == 1;
    public bool IsHub => IsSingle && Selection.First() < 0;
    public DeviceRow? Device => IsSingle ? _main.Devices.Find(Selection.First()) : null;
    public bool IsDevice => Device is not null;
    public string SelectionTitle => IsSingle ? TitleOf(Selection.First()) : L.F("Check.Count", Selection.Count);
    public string SelectionUplink => IsSingle && Describe.Uplink(_main.Session, Network.ParentOf(Selection.First()), PortOf(Selection.First())) is { Length: > 0 } t ? t : L.T("Map.NotConnected");
    public string SelectionBehind => IsSingle && Network.Below(Selection.First()).Count() is var n and > 0 ? L.F("Map.Behind", n) : "";
    public bool CanCollapse => IsSingle && Network.ChildrenOf(Selection.First()).Any();
    public string CollapseText => L.T(IsSingle && _collapsed.Contains(Selection.First()) ? "Map.Expand" : "Map.Collapse");
    public bool IsEmpty => _main.Devices.Rows.Count == 0 && _main.Session.Hubs.Count == 0;
    public bool HasFaults => Faults.Count > 0;
    /// <summary>Places where a fault probably is, with the number of devices behind them.</summary>
    public ObservableCollection<MapFault> Faults { get; } = [];

    private NetworkMap Build() => new(_main.Devices.Rows.Select(r => new MapNode(r.Id, r.Device.Parent, r.ShownKind, r.Title))
        .Concat(_main.Session.Hubs.Select(h => new MapNode(h.Id, h.Parent, DeviceKind.Switch, h.Name))));

    /// <summary>Reads the devices and cables again.</summary>
    public void Refresh()
    {
        _network = null;
        Selection.RemoveWhere(id => _main.Devices.Find(id) is null && _main.Session.FindHub(id) is null);
        Layout = new MapLayout(Network, _collapsed);
        Selected();
        FindFaults();
        OnPropertyChanged(nameof(IsEmpty));
        Changed?.Invoke();
    }

    public void Tick()
    {
        if (_network is null) { Refresh(); return; }
        FindFaults();
        Changed?.Invoke();
    }

    private void FindFaults()
    {
        var down = Network.Nodes.Where(n => IsDown(n.Id)).Select(n => Network.CauseOf(n.Id, IsDown)).Distinct()
            .Select(id => new MapFault(id, TitleOf(id), Network.Below(id).Count())).OrderByDescending(f => f.Behind).ThenBy(f => f.Title).ToList();
        if (down.SequenceEqual(Faults)) return;
        Faults.Clear();
        foreach (var f in down) Faults.Add(f);
        OnPropertyChanged(nameof(HasFaults));
    }

    public string TitleOf(long id) => id < 0 ? _main.Session.FindHub(id)?.Name ?? "" : _main.Devices.Find(id)?.Title ?? "";
    public string PortOf(long id) => id < 0 ? _main.Session.FindHub(id)?.Port ?? "" : _main.Devices.Find(id)?.Device.Port ?? "";

    /// <summary>A switch without an address is down when all devices behind it are.</summary>
    private MapState StateOf(long id)
    {
        if (id > 0)
            return _main.Devices.Find(id) is not { } r ? MapState.Unknown : r.IsIgnored && r.IsOffline ? MapState.Ignored
                : r.Status switch { DeviceStatus.Online => MapState.Online, DeviceStatus.Offline => MapState.Offline, _ => MapState.Unknown };
        var any = false;
        foreach (var c in Network.ChildrenOf(id))
            switch (StateOf(c.Id))
            {
                case MapState.Online: return MapState.Online;
                case MapState.Offline: any = true; break;
            }
        return any ? MapState.Offline : MapState.Unknown;
    }

    private bool IsDown(long id) => StateOf(id) == MapState.Offline;

    public MapLabel LabelOf(long id)
    {
        var state = StateOf(id);
        var cause = state == MapState.Offline && !IsDown(Network.ParentOf(id)) && Network.ChildrenOf(id).Any();
        if (id < 0) return new(TitleOf(id), L.T("Hub.NoIp"), PortOf(id), DeviceKind.Switch, state, cause, true);
        var r = _main.Devices.Find(id);
        return r is null ? new("", "", "", DeviceKind.Unknown, state, false, false)
            : new(r.Title, r.HasName ? $"{r.Ip} · {r.TileText}" : r.TileText, r.Device.Port, r.ShownKind, state, cause, false);
    }

    // Selection

    public void Select(long id, bool add)
    {
        if (!add) { var only = Selection.Count == 1 && Selection.Contains(id); if (only) return; Selection.Clear(); Selection.Add(id); }
        else if (!Selection.Remove(id)) Selection.Add(id);
        Selected();
    }

    public void SelectMany(IEnumerable<long> ids) { Selection.Clear(); Selection.UnionWith(ids); Selected(); }

    private void Selected()
    {
        foreach (var name in new[] { nameof(HasSelection), nameof(IsSingle), nameof(IsHub), nameof(Device), nameof(IsDevice), nameof(SelectionTitle), nameof(SelectionUplink), nameof(SelectionBehind), nameof(CanCollapse), nameof(CollapseText) })
            OnPropertyChanged(name);
        Changed?.Invoke();
    }

    // Changes

    /// <param name="port">Null keeps the port of each node, unless it moves to another switch.</param>
    public void Attach(IReadOnlyCollection<long> nodes, long parent, string? port)
    {
        _network = null; // the parent can be a switch that was just made
        foreach (var id in nodes)
        {
            if (!Network.CanAttach(id, parent)) continue;
            var keep = Network.ParentOf(id) == parent ? PortOf(id) : "";
            var now = parent == 0 ? "" : port ?? keep;
            if (id < 0) { if (_main.Session.FindHub(id) is { } h) _main.Session.UpdateHub(h with { Parent = parent, Port = now }); }
            else if (_main.Devices.Find(id) is { } r) r.Save(r.Device with { Parent = parent, Port = now });
            _network = null; // the next check sees this cable
        }
        _main.Devices.RefreshUplinks();
        Refresh();
    }

    /// <summary>After a node was dropped on another one.</summary>
    public void Drop(long target)
    {
        var nodes = Selection.Where(id => id != target && Network.CanAttach(id, target)).ToList();
        if (nodes.Count == 0) { _main.Say(L.T("Map.Loop")); return; }
        Attach(nodes, target, null);
        _main.Say(L.F("Map.Attached", nodes.Count, TitleOf(target)));
    }

    [RelayCommand] private void Link() { if (HasSelection) _main.Dialog = new LinkDialog(_main, [.. Selection]); }
    [RelayCommand] private void Detach() { if (HasSelection) Attach([.. Selection], 0, null); }
    [RelayCommand] private void NewHub() => _main.Dialog = new HubDialog(_main, null);
    [RelayCommand] private void ClearSelection() => SelectMany([]);

    [RelayCommand]
    private void Edit()
    {
        if (!IsSingle) { Link(); return; }
        if (Device is { } r) _main.Dialog = new DeviceDialog(_main, r);
        else if (_main.Session.FindHub(Selection.First()) is { } h) _main.Dialog = new HubDialog(_main, h);
    }

    [RelayCommand]
    private void DeleteHub()
    {
        if (!IsHub) return;
        var id = Selection.First();
        _main.Dialog = new ConfirmDialog(_main, L.T("Hub.Delete"), L.F("Hub.DeleteText", TitleOf(id)), L.T("Menu.Delete"), () =>
        {
            _main.Session.DeleteHub(id);
            _main.Devices.RefreshUplinks();
            Refresh();
        }, true);
    }

    [RelayCommand]
    private void Toggle()
    {
        if (!CanCollapse) return;
        if (!_collapsed.Remove(Selection.First())) _collapsed.Add(Selection.First());
        SaveCollapsed();
    }

    public void Toggle(long id)
    {
        if (!_collapsed.Remove(id)) _collapsed.Add(id);
        SaveCollapsed();
    }

    [RelayCommand]
    private void ExpandAll() { _collapsed.Clear(); SaveCollapsed(); }

    [RelayCommand]
    private void CollapseAll()
    {
        foreach (var n in Network.Nodes) if (Network.ParentOf(n.Id) != 0 && Network.ChildrenOf(n.Id).Any()) _collapsed.Add(n.Id);
        SaveCollapsed();
    }

    private void SaveCollapsed()
    {
        _main.Session.Db.SetSetting("map.collapsed", string.Join(',', _collapsed));
        Refresh();
    }
}

public sealed record MapFault(long Id, string Title, int Behind)
{
    public string Text => Behind > 0 ? L.F("Map.Fault", Title, Behind) : Title;
}
