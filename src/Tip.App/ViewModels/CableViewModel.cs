using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tip.App.Services;
using Tip.Core.Monitoring;

namespace Tip.App.ViewModels;

/// <summary>One disconnection: a single cable or several devices behind a switch.</summary>
public sealed partial class AlertViewModel(CableAlert alert, CableViewModel owner, Func<long, DeviceRow?> find) : ObservableObject
{
    private CableAlert _alert = alert;

    public string Id => _alert.Id;
    public ObservableCollection<DeviceRow> Members { get; } = [];
    /// <summary>Devices of this alert that are still away.</summary>
    public int Away => _alert.Members.Count(m => m.ReturnedAt is null);
    /// <summary>The number that was last spoken.</summary>
    internal int Announced { get; set; }
    internal DateTimeOffset ChangedAt { get; private set; }
    [ObservableProperty] public partial bool IsResolved { get; set; }
    [ObservableProperty] public partial bool IsSwitch { get; set; }
    [ObservableProperty] public partial string Heading { get; set; } = "";
    [ObservableProperty] public partial string DurationText { get; set; } = "";
    public string Title => IsSwitch ? string.Join(", ", Members.Select(m => m.Title)) : Members.FirstOrDefault()?.Title ?? "";
    public string Ip => IsSwitch ? "" : Members.FirstOrDefault()?.Ip ?? "";
    public string TimeText => L.Time(_alert.DroppedAt);
    /// <summary>The switch that all devices of this alert are connected to, when it is on the map.</summary>
    public string CauseText => IsSwitch && owner.Main.Map is { } map && map.Network.CommonParent([.. Members.Select(m => m.Id)]) is var id and not 0 ? L.F("Alert.Cause", map.TitleOf(id)) : "";

    public void Apply(CableAlert a, DateTimeOffset now)
    {
        _alert = a;
        ChangedAt = now;
        var rows = a.Members.Select(m => find(m.DeviceId)).OfType<DeviceRow>().ToList();
        foreach (var gone in Members.Except(rows).ToList()) Members.Remove(gone);
        foreach (var added in rows.Except(Members).ToList()) Members.Add(added);
        IsResolved = a.IsResolved;
        IsSwitch = a.IsSwitch;
        Tick(now);
        OnPropertyChanged(string.Empty);
    }

    public void Tick(DateTimeOffset now)
    {
        Heading = (IsSwitch, IsResolved) switch
        {
            (true, false) => L.F(Members.Count > Announcer.UplinkAbove ? "Alert.Uplink" : "Alert.Switch", Members.Count),
            (true, true) => L.F("Alert.SwitchBack", Members.Count),
            (false, false) => L.T("Alert.Disconnected"),
            _ => L.T("Alert.Connected"),
        };
        DurationText = L.F(IsResolved ? "Alert.Was" : "Alert.For", L.Duration(_alert.Duration(now)));
    }

    [RelayCommand] private void Close() => owner.Open.Remove(this);
    /// <summary>The device leaves this alert and makes no new ones.</summary>
    [RelayCommand] private void Ignore(DeviceRow row) => owner.SetIgnored(row, true);
}

public sealed partial class CableViewModel : ObservableObject
{
    private const int MaxRecent = 100;
    /// <summary>When more devices drop after the announcement, the new number is spoken once it stops growing.</summary>
    private static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(1.5);
    private readonly MainViewModel _main;
    private readonly TipSession _session;

    public CableViewModel(MainViewModel main)
    {
        _main = main;
        _session = main.Session;
        Layout = new LayoutChoice(_session.Db, "cable", 1);
        RecentWidth = double.TryParse(_session.Db.GetSetting("cable.recent"), System.Globalization.CultureInfo.InvariantCulture, out var w) ? Math.Clamp(w, MinRecent, MaxRecentWidth) : 280;
        IsRecentHidden = _session.Db.GetSetting("cable.recent.hidden") == "1";
        Layout.PropertyChanged += (_, _) => { OnPropertyChanged(nameof(ShowsRecent)); OnPropertyChanged(nameof(IsRecentHidden)); };
        Recent.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasRecent));
    }

    /// <summary>Cards on the screen, newest first.</summary>
    public ObservableCollection<AlertViewModel> Open { get; } = [];
    public ObservableCollection<AlertViewModel> Recent { get; } = [];
    public MainViewModel Main => _main;
    public bool HasRecent => Recent.Count > 0;
    public LayoutChoice Layout { get; }
    public const double MinRecent = 150, MaxRecentWidth = 520;
    private bool _recentHidden;
    /// <summary>The list beside the tiles can be made smaller or hidden.</summary>
    public bool ShowsRecent => Layout.IsTiles && !_recentHidden;
    public bool IsRecentHidden { get => Layout.IsTiles && _recentHidden; private set => _recentHidden = value; }
    public double RecentWidth
    {
        get;
        set { field = value; _session.Db.SetSetting("cable.recent", value.ToString("0", System.Globalization.CultureInfo.InvariantCulture)); }
    }

    [RelayCommand]
    private void ToggleRecent()
    {
        _recentHidden = !_recentHidden;
        _session.Db.SetSetting("cable.recent.hidden", _recentHidden ? "1" : "0");
        OnPropertyChanged(nameof(IsRecentHidden));
        OnPropertyChanged(nameof(ShowsRecent));
    }

    public ObservableCollection<DeviceRow> Devices => _main.Devices.Rows;

    /// <summary>The tile that was clicked last; the menu works on it.</summary>
    [ObservableProperty] public partial DeviceRow? Selected { get; set; }
    [ObservableProperty] public partial bool IsOn { get; set; }
    public string Heading => L.T(IsOn ? "Cable.On" : "Cable.Off");
    public string Hint => _main.Devices is not { Rows.Count: > 0 } d ? L.T("Cable.NoDevices") : IsOn ? L.F("Cable.OnHint", d.Rows.Count) : L.T("Cable.OffHint");
    public string ButtonText => L.T(IsOn ? "Cable.Stop" : "Cable.Start");

    public void Refresh() => OnPropertyChanged(string.Empty);
    partial void OnIsOnChanged(bool value) => Refresh();

    [RelayCommand]
    private void Toggle()
    {
        if (!IsOn && _main.Devices.Rows.Count == 0) { _main.PageIndex = 0; return; }
        IsOn = !IsOn;
        _session.Monitor.CableMode = IsOn;
        Open.Clear();
    }

    [RelayCommand] private void CloseAll() => Open.Clear();
    [RelayCommand] private Task CopyIp() => Selected is { } r ? _main.CopyAsync(r.Ip) : Task.CompletedTask;
    [RelayCommand] private Task CopyMac() => Selected is { } r ? _main.CopyAsync(r.Mac) : Task.CompletedTask;
    [RelayCommand] private void EditNote() { if (Selected is { } r) _main.Dialog = new NoteDialog(_main, r); }
    [RelayCommand] private void Edit() { if (Selected is { } r) _main.Dialog = new DeviceDialog(_main, r); }
    [RelayCommand] private void Attach() { if (Selected is { } r) _main.Dialog = new LinkDialog(_main, [r.Id]); }
    [RelayCommand] private void Ignore() { if (Selected is { } r) SetIgnored(r, !r.IsIgnored); }

    public void SetIgnored(DeviceRow row, bool ignored)
    {
        _main.Devices.SetIgnored([row], ignored);
        _main.Say(L.F(ignored ? "Msg.Ignored" : "Msg.Unignored", row.Title));
    }

    public void Tick(DateTimeOffset now)
    {
        foreach (var a in _session.Watcher.Tick(now))
        {
            var vm = Recent.FirstOrDefault(r => r.Id == a.Id);
            if (a.Members.Count == 0) // its devices were deleted
            {
                if (vm is not null) { Open.Remove(vm); Recent.Remove(vm); }
                continue;
            }
            var (isNew, wasResolved) = (vm is null, vm?.IsResolved ?? true);
            if (vm is null)
            {
                vm = new AlertViewModel(a, this, _main.Devices.Find);
                vm.Apply(a, now);
                Recent.Insert(0, vm);
                if (Recent.Count > MaxRecent) Recent.RemoveAt(MaxRecent);
            }
            else vm.Apply(a, now);
            if (!IsOn) continue; // the list is still updated, so a cable that is plugged in later does not stay red
            if (wasResolved && !Open.Contains(vm)) Open.Insert(0, vm);
            if (a.IsResolved) { if (isNew || !wasResolved) Announce(a.Members.Count, true); } // not again when a device was ignored or deleted
            else if (wasResolved) { vm.Announced = vm.Away; Announce(vm.Away, false); }
        }
        foreach (var r in Recent) if (!r.IsResolved) r.Tick(now);
        if (!IsOn || _main.Settings.VoiceLanguage is null) return;
        foreach (var r in Open)
        {
            if (r.IsResolved || r.Away <= r.Announced || now - r.ChangedAt < SettleTime) continue;
            r.Announced = r.Away;
            Announce(r.Away, false);
        }
    }

    /// <summary>Speaks the number of devices, or plays a tone when there are no recordings.</summary>
    public void Announce(int devices, bool returned)
    {
        if (!_main.Settings.HasSound) return;
        var spoken = _main.Settings.VoiceLanguage is { } language ? Voice.Sentence(language, devices, returned) : null;
        _session.Platform.Sound.Play(spoken ?? (returned ? Wave.Return : Wave.Drop));
    }
}
