namespace Tip.Core.Monitoring;

public sealed record AlertMember(long DeviceId, DateTimeOffset DroppedAt, DateTimeOffset? ReturnedAt);

/// <summary>An immutable picture of one alert card.</summary>
public sealed record CableAlert(string Id, IReadOnlyList<AlertMember> Members)
{
    public DateTimeOffset DroppedAt => Members.Count == 0 ? default : Members.Min(m => m.DroppedAt);
    public bool IsSwitch => Members.Count > 1;
    public bool IsResolved => Members.All(m => m.ReturnedAt is not null);
    public TimeSpan Duration(DateTimeOffset now) =>
        Members.Count == 0 ? TimeSpan.Zero : (IsResolved ? Members.Max(m => m.ReturnedAt!.Value) : now) - DroppedAt;
}

/// <summary>Groups drops into alerts: devices that disappear together are probably behind one switch.</summary>
public sealed class CableWatcher
{
    /// <summary>Drops this close together belong to one alert.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(2);
    /// <summary>A device that drops again this soon after returning reuses its card.</summary>
    public static readonly TimeSpan FlapWindow = TimeSpan.FromSeconds(15);

    private sealed class Group(DateTimeOffset droppedAt, DateTimeOffset showAt)
    {
        public readonly string Id = Guid.NewGuid().ToString("N");
        public readonly DateTimeOffset DroppedAt = droppedAt, ShowAt = showAt;
        public readonly List<AlertMember> Members = [];
        public bool Shown, Changed = true;
    }

    private readonly Lock _lock = new();
    private readonly List<Group> _groups = [];

    /// <returns>The alert id, for the event history.</returns>
    public string Dropped(long deviceId, DateTimeOffset droppedAt, DateTimeOffset now)
    {
        lock (_lock)
        {
            var group = _groups.FindLast(g => g.Members.Exists(m => m.DeviceId == deviceId && m.ReturnedAt is { } r && droppedAt - r < FlapWindow))
                ?? _groups.FindLast(g => (g.DroppedAt - droppedAt).Duration() <= Window);
            if (group is null) _groups.Add(group = new Group(droppedAt, now + Window));
            var i = group.Members.FindIndex(m => m.DeviceId == deviceId);
            if (i >= 0) group.Members[i] = group.Members[i] with { ReturnedAt = null };
            else group.Members.Add(new AlertMember(deviceId, droppedAt, null));
            group.Changed = true;
            return group.Id;
        }
    }

    public void Returned(long deviceId, DateTimeOffset now)
    {
        lock (_lock)
            foreach (var g in _groups)
            {
                var i = g.Members.FindIndex(m => m.DeviceId == deviceId && m.ReturnedAt is null);
                if (i < 0) continue;
                g.Members[i] = g.Members[i] with { ReturnedAt = now };
                g.Changed = true;
            }
    }

    /// <summary>Removes a deleted device.</summary>
    public void Forget(long deviceId)
    {
        lock (_lock)
            foreach (var g in _groups)
                if (g.Members.RemoveAll(m => m.DeviceId == deviceId) > 0) g.Changed = true;
    }

    public void Clear() { lock (_lock) _groups.Clear(); }

    /// <summary>Alerts that are new or changed since the last call.</summary>
    public IReadOnlyList<CableAlert> Tick(DateTimeOffset now)
    {
        lock (_lock)
        {
            var result = new List<CableAlert>();
            foreach (var g in _groups)
            {
                if (!g.Changed || (!g.Shown && now < g.ShowAt)) continue;
                g.Shown = true;
                g.Changed = false;
                result.Add(new CableAlert(g.Id, [.. g.Members]));
            }
            _groups.RemoveAll(g => g.Shown && g.Members.TrueForAll(m => m.ReturnedAt is { } r && now - r > FlapWindow));
            return result;
        }
    }
}
