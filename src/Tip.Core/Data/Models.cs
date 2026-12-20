namespace Tip.Core.Data;

public sealed record Device
{
    public long Id { get; init; }
    public required string Ip { get; init; }
    public string Name { get; init; } = "";
    public string Group { get; init; } = "";
    public string Note { get; init; } = "";
    public string Location { get; init; } = "";
    public string Mac { get; init; } = "";
    /// <summary>What the device says about itself, for example brand and model.</summary>
    public string Model { get; init; } = "";
    public DeviceKind Kind { get; init; }
    /// <summary>No alert in cable mode when it disconnects. It is still checked and its outages are in the history.</summary>
    public bool Ignored { get; init; }
}

/// <summary>The names are stored in the database and in backups.</summary>
public enum DeviceKind { Unknown, Router, Switch, AccessPoint, Computer, Phone, Printer, Camera, Tv, Storage, Voip, SmartHome, Recorder, Firewall, AccessControl }

public sealed record OutageEvent
{
    public long Id { get; init; }
    public long DeviceId { get; init; }
    public required string Ip { get; init; }
    public string Name { get; init; } = "";
    public DateTimeOffset DroppedAt { get; init; }
    public DateTimeOffset? ReturnedAt { get; init; }
    public string? AlertId { get; init; }

    /// <summary>TIP was closed before the device came back, so the return time is not known.</summary>
    public bool Interrupted { get; init; }

    public TimeSpan? Duration => ReturnedAt - DroppedAt;
}
