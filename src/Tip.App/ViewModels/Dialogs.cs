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

public sealed partial class DeviceDialog : DialogViewModel
{
    private readonly DeviceRow? _row;

    public DeviceDialog(MainViewModel main, DeviceRow? row) : base(main)
    {
        _row = row;
        if (row is null) return;
        (Ip, Name, Group, Note, Location, Model, Mac) = (row.Ip, row.Name, row.Group, row.Note, row.Location, row.Device.Model, row.Mac);
    }

    [ObservableProperty] public partial string Ip { get; set; } = "";
    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial string Group { get; set; } = "";
    [ObservableProperty] public partial string Note { get; set; } = "";
    [ObservableProperty] public partial string Location { get; set; } = "";
    [ObservableProperty] public partial string Model { get; set; } = "";
    [ObservableProperty] public partial string Error { get; set; } = "";
    private string Mac { get; } = "";

    public IReadOnlyList<string> Groups => Main.Devices.GroupNames;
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
            Model = Model.Trim(), Kind = _row?.Ip == ip ? _row.Device.Kind : DeviceKind.Unknown,
            Ignored = _row?.IsIgnored == true,
        };
        try
        {
            if (_row is null) Main.Devices.Add(d); else { _row.Save(d); Main.Devices.Changed(); }
            return true;
        }
        catch (DuplicateIpException) { Error = L.T("Dialog.DuplicateIp"); return false; }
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
