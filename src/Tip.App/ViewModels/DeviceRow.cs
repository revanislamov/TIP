using CommunityToolkit.Mvvm.ComponentModel;
using Tip.App.Services;
using Tip.Core.Data;
using Tip.Core.Identify;
using Tip.Core.Mac;
using Tip.Core.Monitoring;
using Tip.Core.Net;

namespace Tip.App.ViewModels;

/// <summary>One device in the table.</summary>
public sealed class DeviceRow : CheckRow
{
    private readonly TipSession _session;
    private string _statusText = "", _pingText = "", _company = "";

    public DeviceRow(TipSession session, Device device)
    {
        _session = session;
        Device = device;
        Refresh();
    }

    public Device Device { get; private set; }
    public long Id => Device.Id;
    public string Ip => Device.Ip;
    public uint IpValue { get; private set; }
    public string Name => Device.Name;
    public string Title => Device.Name.Length > 0 ? Device.Name : Device.Ip;
    public string Group => Device.Group;
    public string Note => Device.Note;
    /// <summary>The switch and the port, for example "SW-1, port 3".</summary>
    public string Uplink { get; private set; } = "";
    public bool HasUplink => Uplink.Length > 0;
    /// <summary>The switch, where the cable goes and the note, in one line.</summary>
    public string Remark => string.Join(" · ", new[] { Uplink, Device.Location, Device.Note }.Where(t => t.Length > 0)).ReplaceLineEndings(" ");
    public bool HasRemark => Remark.Length > 0;
    public bool IsIgnored => Device.Ignored;
    /// <summary>Offline and not ignored, so it is shown in red.</summary>
    public bool IsAlarm => IsOffline && !IsIgnored;
    public string IgnoreText => L.T(IsIgnored ? "Menu.Unignore" : "Menu.Ignore");
    public string Mac => Device.Mac;
    public string MacText => Device.Mac.Length > 0 ? Device.Mac : L.T("Mac.None");
    public string Vendor { get; private set; } = "";
    public bool HasName => Device.Name.Length > 0;
    /// <summary>Brand and model when known, otherwise the maker of the network card.</summary>
    public string Product { get; private set; } = "";
    /// <summary>The kind that is known, or what the maker of the network card mostly makes.</summary>
    public DeviceKind ShownKind { get; private set; }
    public string TileText => IsOffline ? StatusText : PingText.Length > 0 ? PingText : StatusText;
    public bool IsWaiting => Status == DeviceStatus.Unknown;

    public string Location
    {
        get => Device.Location;
        set { if (value != Device.Location) Save(Device with { Location = value ?? "" }); }
    }

    public DeviceStatus Status { get; private set; }
    public bool IsOnline => Status == DeviceStatus.Online;
    public bool IsOffline => Status == DeviceStatus.Offline;
    public int PingValue { get; private set; } = int.MaxValue;
    public DateTimeOffset OfflineSince { get; private set; }
    public int?[] History { get; private set; } = [];
    public string StatusText { get => _statusText; private set { if (SetProperty(ref _statusText, value)) OnPropertyChanged(nameof(TileText)); } }
    public string PingText { get => _pingText; private set { if (SetProperty(ref _pingText, value)) OnPropertyChanged(nameof(TileText)); } }

    public void Save(Device changed)
    {
        _session.Update(changed);
        Show(changed);
    }

    /// <summary>Shows data that is already stored, for example after an import.</summary>
    public void Show(Device changed)
    {
        if (changed.Ip != Device.Ip) { Status = DeviceStatus.Unknown; History = []; PingValue = int.MaxValue; }
        Device = changed;
        Refresh();
    }

    /// <summary>Applies new data or a new language.</summary>
    public void Refresh()
    {
        if (Ipv4.TryParse(Device.Ip, out var ip)) IpValue = ip;
        var v = _session.Vendors.Lookup(Device.Mac);
        ShownKind = Device.Kind != DeviceKind.Unknown ? Device.Kind : Fingerprint.KindOf(v);
        (Vendor, _company) = (Describe.Vendor(v), v.Name ?? "");
        Product = Describe.Product(Device.Kind, Device.Model, v) is { Length: > 0 } p ? p : Vendor;
        Uplink = Describe.Uplink(_session, Device.Parent, Device.Port);
        UpdateTexts(DateTimeOffset.UtcNow);
        OnPropertyChanged(string.Empty);
    }

    /// <returns>True when the device went online or offline.</returns>
    public bool Apply(DeviceUpdate u, DateTimeOffset now)
    {
        var changed = Status != u.Status;
        Status = u.Status;
        OfflineSince = u.OfflineSince;
        History = u.History;
        PingValue = u.Ms ?? int.MaxValue;
        UpdateTexts(now);
        OnPropertyChanged(nameof(History));
        if (!changed) return false;
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(IsOnline));
        OnPropertyChanged(nameof(IsOffline));
        OnPropertyChanged(nameof(IsAlarm));
        OnPropertyChanged(nameof(IsWaiting));
        OnPropertyChanged(nameof(TileText));
        return true;
    }

    public void UpdateTexts(DateTimeOffset now)
    {
        StatusText = Status switch
        {
            DeviceStatus.Online => L.T("Status.Online"),
            DeviceStatus.Offline => L.F("Status.OfflineFor", L.Duration(now - OfflineSince)),
            _ => L.T("Status.Unknown"),
        };
        PingText = PingValue == int.MaxValue ? "" : PingValue == 0 ? "<1 ms" : $"{PingValue} ms";
    }

    public bool Matches(string search) =>
        search.Length == 0 || new[] { Ip, Name, Group, Note, Location, Mac, Vendor, _company, Product, Uplink }
            // Azerbaijani rules do not match I with i, so both comparisons are needed.
            .Any(t => t.Contains(search, StringComparison.CurrentCultureIgnoreCase) || t.Contains(search, StringComparison.OrdinalIgnoreCase))
        || (search.Length >= 4 && Mac.Length > 0 && Mac.Replace(":", "").Contains(search.Replace("-", "").Replace(":", "").Replace(".", ""), StringComparison.OrdinalIgnoreCase));
}
