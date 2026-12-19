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
    [ObservableProperty] public partial bool IsResolved { get; set; }
    [ObservableProperty] public partial bool IsSwitch { get; set; }
    [ObservableProperty] public partial string Heading { get; set; } = "";
    [ObservableProperty] public partial string DurationText { get; set; } = "";
    public string Title => IsSwitch ? string.Join(", ", Members.Select(m => m.Title)) : Members.FirstOrDefault()?.Title ?? "";
    public string Ip => IsSwitch ? "" : Members.FirstOrDefault()?.Ip ?? "";
    public string TimeText => L.Time(_alert.DroppedAt);

    public void Apply(CableAlert a, DateTimeOffset now)
    {
        _alert = a;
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
            (true, false) => L.F("Alert.Switch", Members.Count),
            (true, true) => L.F("Alert.SwitchBack", Members.Count),
            (false, false) => L.T("Alert.Disconnected"),
            _ => L.T("Alert.Connected"),
        };
        DurationText = L.F(IsResolved ? "Alert.Was" : "Alert.For", L.Duration(_alert.Duration(now)));
    }

    [RelayCommand] private void Close() => owner.Open.Remove(this);
}

public sealed partial class CableViewModel : ObservableObject
{
    private const int MaxRecent = 100;
    private readonly MainViewModel _main;
    private readonly TipSession _session;

    public CableViewModel(MainViewModel main)
    {
        _main = main;
        _session = main.Session;
        Recent.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasRecent));
    }

    /// <summary>Cards on the screen, newest first.</summary>
    public ObservableCollection<AlertViewModel> Open { get; } = [];
    public ObservableCollection<AlertViewModel> Recent { get; } = [];
    public bool HasRecent => Recent.Count > 0;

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
            var wasResolved = vm?.IsResolved ?? true;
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
            if (!_main.Settings.Sound) continue;
            if (a.IsResolved) _session.Platform.Sound.PlayReturn();
            else if (wasResolved) _session.Platform.Sound.PlayDrop();
        }
        foreach (var r in Recent) if (!r.IsResolved) r.Tick(now);
    }
}
