using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tip.App.Services;
using Tip.Core.Data;
using Tip.Core.Mac;
using Tip.Core.Net;

namespace Tip.App.ViewModels;

public abstract partial class DialogViewModel(MainViewModel main) : ObservableObject
{
    protected MainViewModel Main { get; } = main;
    public abstract string Title { get; }
    public abstract string AcceptText { get; }
    public virtual bool IsDangerous => false;

    /// <returns>True when the dialog can close.</returns>
    protected abstract bool Accept();

    [RelayCommand] private void Ok() { if (Accept()) Cancel(); }
    [RelayCommand] public void Cancel() { if (Main.Dialog == this) Main.Dialog = null; }
}

public sealed class ConfirmDialog(MainViewModel main, string title, string text, string accept, Action action, bool dangerous) : DialogViewModel(main)
{
    public override string Title => title;
    public string Text => text;
    public override string AcceptText => accept;
    public override bool IsDangerous => dangerous;
    protected override bool Accept() { action(); return true; }
}

/// <param name="Id">0 for "not connected".</param>
public sealed record ParentChoice(long Id, string Title)
{
    public override string ToString() => Title;

    /// <summary>Everything that the nodes can be connected to, network equipment first.</summary>
    public static IReadOnlyList<ParentChoice> For(MainViewModel main, IReadOnlyCollection<long> nodes)
    {
        var map = main.Map.Network;
        return [new(0, L.T("Map.NotConnected")), .. map.Nodes.Where(n => nodes.All(id => map.CanAttach(id, n.Id)))
            .OrderByDescending(map.IsBranch).ThenBy(n => n.Title, StringComparer.CurrentCultureIgnoreCase).Select(n => new ParentChoice(n.Id, n.Title))];
    }
}

public sealed partial class DeviceDialog : DialogViewModel
{
    private static readonly DeviceKind[] KindOrder = [DeviceKind.Unknown, .. Enum.GetValues<DeviceKind>().Where(k => k != DeviceKind.Unknown)];
    private readonly DeviceRow? _row;

    public DeviceDialog(MainViewModel main, DeviceRow? row) : base(main)
    {
        _row = row;
        Parents = ParentChoice.For(main, row is null ? [] : [row.Id]);
        Parent = Parents.FirstOrDefault(p => p.Id == row?.Device.Parent) ?? Parents[0];
        if (row is null) return;
        (Ip, Name, Group, Note, Location, Model, Mac) = (row.Ip, row.Name, row.Group, row.Note, row.Location, row.Device.Model, row.Mac);
        (KindIndex, Port) = (Array.IndexOf(KindOrder, row.Device.Kind), row.Device.Port);
    }

    [ObservableProperty] public partial string Ip { get; set; } = "";
    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial string Group { get; set; } = "";
    [ObservableProperty] public partial string Note { get; set; } = "";
    [ObservableProperty] public partial string Location { get; set; } = "";
    [ObservableProperty] public partial string Model { get; set; } = "";
    [ObservableProperty] public partial int KindIndex { get; set; }
    [ObservableProperty] public partial ParentChoice Parent { get; set; }
    [ObservableProperty] public partial string Port { get; set; } = "";
    [ObservableProperty] public partial string Error { get; set; } = "";
    private string Mac { get; } = "";

    public IReadOnlyList<string> Groups => Main.Devices.GroupNames;
    public IReadOnlyList<string> Kinds { get; } = [.. KindOrder.Select(k => k == DeviceKind.Unknown ? L.T("Kind.Unknown") : Describe.Kind(k))];
    public IReadOnlyList<ParentChoice> Parents { get; }
    public override string Title => L.T(_row is null ? "Dialog.AddTitle" : "Dialog.EditTitle");
    public override string AcceptText => L.T(_row is null ? "Dialog.Add" : "Dialog.Save");

    protected override bool Accept()
    {
        var ip = Ip.Trim();
        if (!Ipv4.TryParseHost(ip, out _)) { Error = L.T("Dialog.BadIp"); return false; }
        var d = new Device
        {
            Id = _row?.Id ?? 0, Ip = ip, Name = Name.Trim(), Group = (Group ?? "").Trim(), Note = Note.Trim(), Location = Location.Trim(),
            Mac = _row?.Ip == ip ? Mac : "", // another address is another device until its MAC is learned
            Model = Model.Trim(), Kind = KindOrder[Math.Max(0, KindIndex)],
            Ignored = _row?.IsIgnored == true, Parent = Parent?.Id ?? 0, Port = Parent is { Id: not 0 } ? (Port ?? "").Trim() : "",
        };
        try
        {
            if (_row is null) Main.Devices.Add(d); else { _row.Save(d); Main.Devices.RefreshUplinks(); Main.Devices.Changed(); }
            return true;
        }
        catch (DuplicateIpException) { Error = L.T("Dialog.DuplicateIp"); return false; }
    }
}

/// <summary>Connects devices to a switch. A switch without an IP address can be made here.</summary>
public sealed partial class LinkDialog : DialogViewModel
{
    private readonly IReadOnlyList<long> _nodes;

    public LinkDialog(MainViewModel main, IReadOnlyList<long> nodes) : base(main)
    {
        _nodes = nodes;
        Parents = ParentChoice.For(main, nodes);
        var node = main.Map.Network.ParentOf(nodes[0]);
        Parent = Parents.FirstOrDefault(p => p.Id == node) ?? Parents[0];
        Port = nodes.Count == 1 ? main.Map.PortOf(nodes[0]) : "";
    }

    public IReadOnlyList<ParentChoice> Parents { get; }
    [ObservableProperty] public partial ParentChoice Parent { get; set; }
    [ObservableProperty] public partial string NewSwitch { get; set; } = "";
    [ObservableProperty] public partial string Port { get; set; }
    public bool IsSingle => _nodes.Count == 1;
    public string Text => IsSingle ? Main.Map.TitleOf(_nodes[0]) : L.F("Check.Count", _nodes.Count);
    public override string Title => L.T("Link.Title");
    public override string AcceptText => L.T("Dialog.Save");

    protected override bool Accept()
    {
        var name = (NewSwitch ?? "").Trim();
        var parent = name.Length > 0 ? Main.Session.AddHub(name).Id : Parent?.Id ?? 0;
        Main.Map.Attach(_nodes, parent, IsSingle ? (Port ?? "").Trim() : null);
        return true;
    }
}

/// <summary>Name of a switch without an IP address.</summary>
public sealed partial class HubDialog(MainViewModel main, Hub? hub) : DialogViewModel(main)
{
    [ObservableProperty] public partial string Name { get; set; } = hub?.Name ?? "";
    [ObservableProperty] public partial string Error { get; set; } = "";
    public override string Title => L.T(hub is null ? "Hub.New" : "Hub.Rename");
    public override string AcceptText => L.T("Dialog.Save");

    protected override bool Accept()
    {
        var name = (Name ?? "").Trim();
        if (name.Length == 0) return false;
        var taken = Main.Session.Hubs.Any(h => h.Name == name && h.Id != hub?.Id);
        if (taken || (hub is not null && !Main.Session.UpdateHub(hub with { Name = name }))) { Error = L.T("Hub.Taken"); return false; }
        if (hub is null) Main.Session.AddHub(name);
        Main.Devices.RefreshUplinks();
        Main.Map.Refresh();
        return true;
    }
}

public sealed partial class GroupLine(GroupsDialog owner, string old, string name, int count) : ObservableObject
{
    public string Old => old;
    public int Count => count;
    [ObservableProperty] public partial string Name { get; set; } = name;
    [RelayCommand] private void Remove() => owner.Lines.Remove(this);
}

/// <summary>Makes, renames and deletes groups. Nothing changes before "Save".</summary>
public sealed partial class GroupsDialog : DialogViewModel
{
    public GroupsDialog(MainViewModel main) : base(main)
    {
        Lines = [.. main.Devices.GroupNames.Select(g => new GroupLine(this, g, g, main.Devices.Rows.Count(r => r.Group == g)))];
        Lines.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsEmpty));
    }

    public System.Collections.ObjectModel.ObservableCollection<GroupLine> Lines { get; }
    public bool IsEmpty => Lines.Count == 0;
    [ObservableProperty] public partial string NewName { get; set; } = "";
    public override string Title => L.T("Groups.Title");
    public override string AcceptText => L.T("Dialog.Save");

    [RelayCommand]
    private void Add()
    {
        var name = (NewName ?? "").Trim();
        if (name.Length > 0 && Lines.All(l => l.Name.Trim() != name)) Lines.Add(new GroupLine(this, "", name, 0));
        NewName = "";
    }

    protected override bool Accept()
    {
        Add(); // a name that was typed but not added
        var names = Lines.Where(l => l.Old.Length > 0).ToDictionary(l => l.Old, l => (l.Name ?? "").Trim());
        foreach (var r in Main.Devices.Rows)
            if (r.Group.Length > 0 && names.GetValueOrDefault(r.Group, "") is var to && to != r.Group) r.Save(r.Device with { Group = to });
        Main.Devices.StoredGroups = [.. Lines.Select(l => (l.Name ?? "").Trim()).Where(n => n.Length > 0)];
        Main.Devices.Changed();
        return true;
    }
}

/// <summary>Writes where a cable goes and what is there.</summary>
public sealed partial class NoteDialog(MainViewModel main, DeviceRow row) : DialogViewModel(main)
{
    [ObservableProperty] public partial string Location { get; set; } = row.Location;
    [ObservableProperty] public partial string Note { get; set; } = row.Note;
    public override string Title => L.F("Note.Title", row.Title);
    public override string AcceptText => L.T("Dialog.Save");

    protected override bool Accept()
    {
        row.Save(row.Device with { Location = (Location ?? "").Trim(), Note = (Note ?? "").Trim() });
        Main.Devices.Changed();
        return true;
    }
}

/// <summary>Puts several devices into one group.</summary>
public sealed partial class GroupDialog(MainViewModel main, IReadOnlyList<DeviceRow> rows) : DialogViewModel(main)
{
    [ObservableProperty] public partial string Group { get; set; } = "";
    public IReadOnlyList<string> Groups => Main.Devices.GroupNames;
    public string Text => L.F("Group.Text", rows.Count);
    public override string Title => L.T("Group.Title");
    public override string AcceptText => L.T("Dialog.Save");

    protected override bool Accept()
    {
        foreach (var r in rows) r.Save(r.Device with { Group = (Group ?? "").Trim() });
        Main.Devices.Changed();
        return true;
    }
}

public sealed partial class BulkDialog(MainViewModel main) : DialogViewModel(main)
{
    private ParsedList _parsed = new([], []);

    [ObservableProperty] public partial string Text { get; set; } = "";
    [ObservableProperty] public partial string Summary { get; set; } = "";
    [ObservableProperty] public partial string Problems { get; set; } = "";

    public override string Title => L.T("Bulk.Title");
    public override string AcceptText => L.T("Dialog.Add");

    partial void OnTextChanged(string value)
    {
        _parsed = DeviceListParser.Parse(value ?? "", Main.Devices.Rows.Select(r => r.Ip).ToHashSet());
        Summary = _parsed.Accepted.Count + _parsed.Rejected.Count == 0 ? "" : L.F("Bulk.Ready", _parsed.Accepted.Count);
        Problems = _parsed.Rejected.Count == 0 ? "" : string.Join('\n', _parsed.Rejected.Take(50)
            .Select(r => L.F("Bulk.Line", r.Line, r.Text.Length > 60 ? r.Text[..60] + "…" : r.Text, L.T(r.Reason switch
            {
                RejectReason.NoIp => "Bulk.NoIp", RejectReason.Duplicate => "Bulk.Duplicate", _ => "Bulk.Exists",
            }))).Prepend(L.F("Bulk.Rejected", _parsed.Rejected.Count)));
    }

    protected override bool Accept()
    {
        if (_parsed.Accepted.Count == 0) return false;
        Main.Devices.AddMany(_parsed.Accepted);
        return true;
    }
}
