namespace Tip.Core.Monitoring;

public enum DeviceStatus { Unknown, Online, Offline }
public enum ChangeKind { None, Dropped, Returned }

public readonly record struct StatusChange(ChangeKind Kind, DateTimeOffset DroppedAt);

/// <summary>Turns ping results of one device into Online and Offline. Not thread safe.</summary>
public sealed class DeviceTracker
{
    public const int HistoryLength = 30;
    private const int MissesForOffline = 2;

    private readonly int?[] _history = new int?[HistoryLength];
    private int _count, _next, _misses;
    private bool _dropReported;
    private DateTimeOffset _firstMiss;

    public DeviceStatus Status { get; private set; }
    public int? LastMs { get; private set; }
    public DateTimeOffset OfflineSince { get; private set; }

    /// <param name="ms">Round trip, or null for a missed ping.</param>
    /// <param name="at">When the ping was sent.</param>
    public StatusChange Report(int? ms, DateTimeOffset at)
    {
        _history[_next] = ms;
        _next = (_next + 1) % HistoryLength;
        _count = Math.Min(_count + 1, HistoryLength);
        LastMs = ms;

        if (ms is not null)
        {
            var returned = _dropReported;
            Status = DeviceStatus.Online;
            _misses = 0;
            _dropReported = false;
            return returned ? new(ChangeKind.Returned, OfflineSince) : default;
        }

        if (Status == DeviceStatus.Offline) return default;
        if (_misses++ == 0) _firstMiss = at;
        if (_misses < MissesForOffline) return default;
        _dropReported = Status == DeviceStatus.Online; // a device that never answered did not "drop"
        Status = DeviceStatus.Offline;
        OfflineSince = _firstMiss;
        return _dropReported ? new(ChangeKind.Dropped, _firstMiss) : default;
    }

    /// <summary>Forgets misses that are not yet an outage, for example after sleep.</summary>
    public void ResetMisses() => _misses = 0;

    /// <summary>Oldest first. Null is a missed ping.</summary>
    public int?[] History()
    {
        var result = new int?[_count];
        for (var i = 0; i < _count; i++) result[i] = _history[(_next - _count + i + HistoryLength) % HistoryLength];
        return result;
    }
}
