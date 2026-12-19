using System.Net;
using System.Runtime.InteropServices;
using Tip.Core.Mac;
using Tip.Core.Platform;

namespace Tip.Platform.Windows;

public sealed partial class NeighborResolver : INeighborResolver
{
    [LibraryImport("iphlpapi.dll")]
    private static partial int SendARP(uint destination, uint source, Span<byte> mac, ref int length);

    // SendARP blocks for seconds when nobody answers, so it must not use thread pool threads.
    public async Task<string?> ResolveAsync(string ip, CancellationToken ct)
    {
        var address = BitConverter.ToUInt32(IPAddress.Parse(ip).GetAddressBytes());
        return await Task.Factory.StartNew(() =>
        {
            Span<byte> mac = stackalloc byte[8];
            var length = mac.Length;
            return SendARP(address, 0, mac, ref length) == 0 && length == 6 && mac[..6].ContainsAnyExcept((byte)0)
                ? MacAddress.Format(Convert.ToHexString(mac[..6]))
                : null;
        }, ct, TaskCreationOptions.LongRunning, TaskScheduler.Default).WaitAsync(ct).ConfigureAwait(false);
    }
}
