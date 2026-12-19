using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Tip.Core.Net;

public interface ILocalNetwork
{
    /// <summary>True when the address is in a subnet of an adapter that is connected now.</summary>
    bool IsOnLink(string ip);
    /// <summary>True when a connected adapter has a gateway, so that other networks can be reached.</summary>
    bool HasGateway { get; }
    string? PrimaryAddress { get; }
}

public sealed class LocalNetwork : ILocalNetwork, IDisposable
{
    private readonly record struct Subnet(uint Address, uint Mask, bool HasGateway);

    private readonly Lock _lock = new();
    private Subnet[] _subnets = [];
    private long _readAt = long.MinValue;

    public LocalNetwork() => NetworkChange.NetworkAddressChanged += OnChanged;
    public void Dispose() => NetworkChange.NetworkAddressChanged -= OnChanged;

    private void OnChanged(object? sender, EventArgs e) { lock (_lock) _readAt = long.MinValue; }

    private Subnet[] Current()
    {
        lock (_lock)
        {
            var now = Environment.TickCount64;
            if (_readAt != long.MinValue && now - _readAt < 1000) return _subnets;
            try { _subnets = Read(); } catch (NetworkInformationException) { _subnets = []; }
            _readAt = now;
            return _subnets;
        }
    }

    private static Subnet[] Read()
    {
        var result = new List<Subnet>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up) continue;
            var props = nic.GetIPProperties();
            var gateway = props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && g.Address.ToString() != "0.0.0.0");
            foreach (var a in props.UnicastAddresses)
                if (a.Address.AddressFamily == AddressFamily.InterNetwork && a.PrefixLength is > 0 and <= 32 && Ipv4.TryParse(a.Address.ToString(), out var ip))
                    result.Add(new Subnet(ip, uint.MaxValue << (32 - a.PrefixLength), gateway));
        }
        return [.. result];
    }

    public bool IsOnLink(string ip) =>
        Ipv4.TryParse(ip, out var v) && Array.Exists(Current(), s => ((s.Address ^ v) & s.Mask) == 0);

    public bool HasGateway => Array.Exists(Current(), s => s.HasGateway);

    public string? PrimaryAddress
    {
        get
        {
            var all = Current();
            foreach (var s in all) if (s.HasGateway) return Ipv4.Format(s.Address);
            foreach (var s in all) if (s.Address >> 24 != 127) return Ipv4.Format(s.Address);
            return null;
        }
    }
}
