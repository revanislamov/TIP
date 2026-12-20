using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tip.App.Services;
using Tip.Core.Mac;
using Tip.Core.Net;
using Tip.Core.Nmap;

namespace Tip.App.ViewModels;

public sealed record NmapPortRow(NmapPort Port)
{
    public string Number => $"{Port.Number}/{Port.Protocol}";
    public string Service => Port.Service;
    /// <summary>The state is shown only when it is not simply "open".</summary>
    public string Details => Port.State == "open" ? Port.Version : $"{L.T(Port.State == "unfiltered" ? "Nmap.Unfiltered" : "Nmap.MaybeOpen")} {Port.Version}".TrimEnd();
    public IReadOnlyList<NmapScript> Scripts => Port.Scripts ?? [];
}

public sealed record NmapHostRow(NmapHost Host)
{
    public string Title => Host.HostName.Length > 0 ? $"{Host.Ip}  {Host.HostName}" : Host.Ip;
    public string Mac => Host.Mac.Length == 0 ? "" : Host.Vendor.Length > 0 ? $"{Host.Mac}  {Brand.Short(Host.Vendor)}" : Host.Mac;
    public string Os => Host.Os;
    public string Route => Host.Route is { Count: > 0 } r ? string.Join("  →  ", r) : "";
    public bool HasPorts => Host.Ports.Count > 0;
    public IReadOnlyList<NmapPortRow> Ports { get; } = [.. Host.Ports.Select(p => new NmapPortRow(p))];
    public IReadOnlyList<NmapScript> Scripts => Host.Scripts ?? [];

    public string ToText()
    {
        var s = new StringBuilder(Title).AppendLine();
        foreach (var line in new[] { Mac, Os, Route }) if (line.Length > 0) s.AppendLine(line);
        foreach (var p in Ports)
        {
            s.AppendLine($"{p.Number}\t{p.Service}\t{p.Details}");
            foreach (var x in p.Scripts) s.AppendLine($"  {x.Id}: {x.Output}");
        }
        foreach (var x in Scripts) s.AppendLine($"{x.Id}: {x.Output}");
        return s.ToString();
    }
}

/// <summary>An option in words, with one sentence that explains it.</summary>
public sealed partial class NmapItem(string id) : ObservableObject
{
    public string Id => id;
    public string Name => L.T($"Nmap.{id}");
    public string Hint => L.T($"Nmap.{id}.Hint");
    [ObservableProperty] public partial bool IsOn { get; set; }
    internal Action? Changed { get; set; }
    partial void OnIsOnChanged(bool value) => Changed?.Invoke();
    public void Refresh() { OnPropertyChanged(nameof(Name)); OnPropertyChanged(nameof(Hint)); }
}

public sealed partial class NmapViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly ScanViewModel _scan;
    private readonly ConcurrentQueue<NmapHost> _found = new();
    private CancellationTokenSource? _cancel;
    private string? _path;
    private double _percent = -1;
    private Func<string> _result = () => "";
    private bool _applying;

    public NmapViewModel(MainViewModel main, ScanViewModel scan)
    {
        (_main, _scan) = (main, scan);
        foreach (var x in Extras.Concat(Scripts)) x.Changed = OptionChanged;
        Apply(NmapCatalog.Profiles[0].Settings);
        Recheck();
        Hosts.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasHosts));
    }

    private static IReadOnlyList<NmapItem> Items(IEnumerable<NmapOption> options) => [.. options.Select(o => new NmapItem(o.Id))];

    /// <summary>The last one means that the user changed the options.</summary>
    public IReadOnlyList<NmapItem> Profiles { get; } = [.. NmapCatalog.Profiles.Select(p => new NmapItem(p.Id)), new NmapItem("Custom")];
    public IReadOnlyList<NmapItem> Scans { get; } = Items(NmapCatalog.Scans);
    public IReadOnlyList<NmapItem> Ports { get; } = Items(NmapCatalog.Ports);
    public IReadOnlyList<NmapItem> Discovery { get; } = Items(NmapCatalog.Discovery);
    public IReadOnlyList<NmapItem> Speeds { get; } = Items(NmapCatalog.Speeds);
    public IReadOnlyList<NmapItem> Extras { get; } = Items(NmapCatalog.Extras);
    public IReadOnlyList<NmapItem> Scripts { get; } = Items(NmapCatalog.Scripts);

    public ObservableCollection<NmapHostRow> Hosts { get; } = [];
    public bool HasHosts => Hosts.Count > 0;
    [ObservableProperty] public partial bool IsInstalled { get; set; }
    [ObservableProperty] public partial string Version { get; set; } = "";
    [ObservableProperty] public partial string Target { get; set; } = "";
    [ObservableProperty] public partial int ProfileIndex { get; set; }
    [ObservableProperty] public partial int ScanIndex { get; set; }
    [ObservableProperty] public partial int PortsIndex { get; set; }
    [ObservableProperty] public partial int DiscoveryIndex { get; set; }
    [ObservableProperty] public partial int SpeedIndex { get; set; }
    [ObservableProperty] public partial string CustomPorts { get; set; } = "";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowIntro), nameof(ShowResults))] public partial bool ShowOptions { get; set; }
    [ObservableProperty] public partial string Error { get; set; } = "";
    [ObservableProperty] public partial string Summary { get; set; } = "";
    [ObservableProperty] public partial double Progress { get; set; }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowIntro))] public partial bool IsRunning { get; set; }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowIntro))] public partial bool HasRun { get; set; }
    public bool ShowIntro => !HasRun && !IsRunning && !ShowOptions;
    public bool ShowResults => !ShowOptions;

    public NmapSettings Settings => new()
    {
        Scan = Id(Scans, ScanIndex), Ports = Id(Ports, PortsIndex), Discovery = Id(Discovery, DiscoveryIndex), Speed = Id(Speeds, SpeedIndex), CustomPorts = CustomPorts ?? "",
        Extras = Extras.Where(x => x.IsOn).Select(x => x.Id).ToHashSet(), Scripts = Scripts.Where(x => x.IsOn).Select(x => x.Id).ToHashSet(),
    };
    private static string Id(IReadOnlyList<NmapItem> items, int index) => items[Math.Max(0, index)].Id;

    public bool HasPorts => NmapArguments.HasPorts(Settings);
    public bool HasCustomPorts => HasPorts && Id(Ports, PortsIndex) == "PortsCustom";
    public bool NeedsAdmin => NmapArguments.NeedsRawPackets(Settings) && !_main.Session.Platform.Privileges.CanSendRawPackets;

    partial void OnTargetChanged(string value) => Error = "";
    partial void OnScanIndexChanged(int value) => OptionChanged();
    partial void OnPortsIndexChanged(int value) => OptionChanged();
    partial void OnDiscoveryIndexChanged(int value) => OptionChanged();
    partial void OnSpeedIndexChanged(int value) => OptionChanged();
    partial void OnCustomPortsChanged(string value) => OptionChanged();
    partial void OnProfileIndexChanged(int value) { if (!_applying && value >= 0 && value < NmapCatalog.Profiles.Length) Apply(NmapCatalog.Profiles[value].Settings); }

    private void Apply(NmapSettings s)
    {
        static int Index(IReadOnlyList<NmapItem> items, string id) => items.TakeWhile(i => i.Id != id).Count();
        _applying = true;
        (ScanIndex, PortsIndex, DiscoveryIndex, SpeedIndex) = (Index(Scans, s.Scan), Index(Ports, s.Ports), Index(Discovery, s.Discovery), Index(Speeds, s.Speed));
        foreach (var x in Extras) x.IsOn = s.Extras.Contains(x.Id);
        foreach (var x in Scripts) x.IsOn = s.Scripts.Contains(x.Id);
        _applying = false;
        OptionsShown();
    }

    private void OptionChanged()
    {
        if (_applying) return;
        _applying = true;
        ProfileIndex = Profiles.Count - 1;
        _applying = false;
        OptionsShown();
    }

    private void OptionsShown()
    {
        Error = "";
        OnPropertyChanged(nameof(HasPorts));
        OnPropertyChanged(nameof(HasCustomPorts));
        OnPropertyChanged(nameof(NeedsAdmin));
    }

    [RelayCommand]
    private void Recheck()
    {
        _path = _main.Session.Platform.Nmap.Find();
        IsInstalled = _path is not null;
        if (_path is not null) _ = ReadVersionAsync(_path);
    }

    private async Task ReadVersionAsync(string path)
    {
        Version = await NmapRunner.VersionAsync(path, CancellationToken.None) ?? "";
        _main.Settings.Refresh();
    }

    [RelayCommand] private void Install() => _main.Ui.OpenUri("https://nmap.org/download.html");
    [RelayCommand] public void Stop() => _cancel?.Cancel();

    [RelayCommand]
    private async Task Start()
    {
        if (IsRunning || _path is null) return;
        var settings = Settings;
        if (NeedsAdmin) { Error = L.T("Nmap.NeedsAdmin"); return; }
        if (HasCustomPorts && NmapArguments.ParsePorts(settings.CustomPorts) is null) { Error = L.T("Nmap.BadPorts"); ShowOptions = true; return; }
        if (string.IsNullOrWhiteSpace(Target)) Target = _scan.Network?.Cidr ?? "";
        if (!IpRange.TryParse(Target, _scan.LocalAddress, out var range, out var error)) { Error = ScanViewModel.Describe(error); return; }
        Hosts.Clear();
        _found.Clear();
        (_percent, Progress, ShowOptions, IsRunning) = (-1, 0, false, true);
        using var cancel = _cancel = new CancellationTokenSource();
        try
        {
            var r = await Task.Run(() => NmapRunner.RunAsync(_path, settings, range!, p => Volatile.Write(ref _percent, p), _found.Enqueue, cancel.Token));
            _result = () => r.Completed ? L.F("Nmap.Done", r.Hosts.Count) : L.F("Nmap.Failed", r.Error.Length > 0 ? r.Error : L.T("Nmap.UnknownError"));
        }
        catch (OperationCanceledException) { _result = () => L.F("Scan.Stopped", Hosts.Count); }
        catch (Exception e)
        {
            _main.Session.Log(e);
            _result = () => L.F("Nmap.Failed", e.Message);
        }
        _cancel = null;
        Tick();
        HasRun = true;
        IsRunning = false;
        Summary = _result();
    }

    [RelayCommand] private Task CopyHost(NmapHostRow row) => _main.CopyAsync(row.ToText());
    [RelayCommand] private Task CopyAll() => _main.CopyAsync(string.Join(Environment.NewLine, Hosts.Select(h => h.ToText())));

    public void Tick()
    {
        if (!IsRunning) return;
        while (_found.TryDequeue(out var h)) Hosts.Add(new NmapHostRow(h));
        var p = Volatile.Read(ref _percent);
        Progress = Math.Max(0, p);
        Summary = p < 0 ? L.T("Nmap.Running") : L.F("Nmap.RunningPercent", (int)p);
    }

    public void Refresh()
    {
        Error = "";
        foreach (var x in new[] { Profiles, Scans, Ports, Discovery, Speeds, Extras, Scripts }.SelectMany(l => l)) x.Refresh();
        OnPropertyChanged(nameof(NeedsAdmin));
        if (!IsRunning) Summary = _result();
    }
}
