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
}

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
