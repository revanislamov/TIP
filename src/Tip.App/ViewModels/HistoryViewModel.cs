using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tip.App.Services;
using Tip.Core.Data;

namespace Tip.App.ViewModels;

public sealed class EventRow(OutageEvent e, bool isSwitch)
{
    public OutageEvent Event => e;
    public string Title => e.Name.Length > 0 ? e.Name : e.Ip;
    public string Ip => e.Ip;
    public DateTimeOffset DroppedAt => e.DroppedAt;
    public string Dropped => L.Time(e.DroppedAt);
    public string Returned => e.ReturnedAt is { } r ? L.Time(r) : L.T(e.Interrupted ? "History.Interrupted" : "History.Ongoing");
    public string Duration => e.Duration is { } d ? L.Duration(d) : "";
    public TimeSpan DurationValue => e.Duration ?? TimeSpan.MaxValue;
    public string Kind => isSwitch ? L.T("History.Switch") : "";
}

public sealed partial class HistoryViewModel(MainViewModel main) : ObservableObject
{
    private const int MaxRows = 5000;
    private int _version = -1;

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsEmpty))] public partial IReadOnlyList<EventRow> Rows { get; set; } = [];
    public bool IsEmpty => Rows.Count == 0;

    private static List<EventRow> ToRows(IReadOnlyList<OutageEvent> events)
    {
        var switches = events.Where(e => e.AlertId is not null).GroupBy(e => e.AlertId).Where(g => g.Select(e => e.DeviceId).Distinct().Count() > 1).Select(g => g.Key).ToHashSet();
        return [.. events.Select(e => new EventRow(e, e.AlertId is not null && switches.Contains(e.AlertId)))];
    }

    /// <summary>Reads the list only when the page is open and something changed.</summary>
    public void Tick()
    {
        var version = main.Session.HistoryVersion;
        if (version == _version) return;
        _version = version;
        Rows = ToRows(main.Session.Db.GetEvents(MaxRows));
    }

    public void Refresh() => _version = -1;

    [RelayCommand]
    private Task Export() => main.ExportCsvAsync("TIP-history",
        ToRows(main.Session.Db.GetEvents(int.MaxValue)).Select(r => new[] { r.Event.Name, r.Ip, r.Dropped, r.Returned, r.Duration, r.Event.Duration is { } d ? ((long)d.TotalSeconds).ToString() : "", r.Kind })
            .Prepend([L.T("Col.Name"), L.T("Col.Ip"), L.T("Col.Dropped"), L.T("Col.Returned"), L.T("Col.Duration"), L.T("Col.Duration") + " (s)", L.T("Col.Kind")]));

    [RelayCommand]
    private void Clear() => main.Dialog = new ConfirmDialog(main, L.T("History.Clear"), L.T("History.ClearAsk"), L.T("Menu.Delete"),
        () => { main.Session.Db.ClearEvents(); Refresh(); Tick(); }, true);
}
