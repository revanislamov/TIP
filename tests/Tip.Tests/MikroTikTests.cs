using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Tip.Core.MikroTik;

namespace Tip.Tests;

public class MikroTikTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>A small RouterOS that answers each sentence with words from a table.</summary>
    private static async Task<(int Port, Task<List<string[]>> Seen)> ServeAsync(Func<string[], string[][]> answer, int sentences)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var seen = Task.Run(async () =>
        {
            using var _ = listener;
            using var tcp = await listener.AcceptTcpClientAsync(Ct);
            var s = tcp.GetStream();
            var all = new List<string[]>();
            while (all.Count < sentences)
            {
                var words = new List<string>();
                while (true)
                {
                    var n = s.ReadByte();
                    if (n >= 0x80) n = (n & 0x3F) << 8 | s.ReadByte();
                    if (n <= 0) break;
                    var b = new byte[n];
                    await s.ReadExactlyAsync(b, Ct);
                    words.Add(Encoding.UTF8.GetString(b));
                }
                if (words.Count == 0) break;
                all.Add([.. words]);
                foreach (var sentence in answer([.. words]))
                {
                    foreach (var w in sentence)
                    {
                        var b = Encoding.UTF8.GetBytes(w);
                        s.Write(RouterOsClient.EncodeLength(b.Length));
                        s.Write(b);
                    }
                    s.WriteByte(0);
                }
            }
            return all;
        }, Ct);
        await Task.Yield();
        return (((IPEndPoint)listener.LocalEndpoint).Port, seen);
    }

    private static Task<RouterOsClient> Connect(int port) => RouterOsClient.ConnectAsync("127.0.0.1", port, false, "admin", "secret", null, Ct);

    [Fact]
    public async Task Logs_in_and_prints()
    {
        var longName = new string('ə', 300); // needs a length of two bytes
        var (port, seen) = await ServeAsync(w => w[0] switch
        {
            "/login" => [["!done"]],
            "/ip/arp/print" => [["!re", "=address=192.0.2.5", "=comment=" + longName], ["!re", "=address=192.0.2.6"], ["!done"]],
            _ => [["!trap", "=message=no such command"], ["!done"]],
        }, 3);
        await using var c = await Connect(port);
        var rows = await c.PrintAsync("/ip/arp", Ct);
        Assert.Equal([("192.0.2.5", longName), ("192.0.2.6", null)], rows.Select(r => (r["address"], r.GetValueOrDefault("comment"))));
        Assert.Empty(await c.PrintAsync("/caps-man/registration-table", Ct)); // this router does not have the menu
        Assert.Equal(["/login", "=name=admin", "=password=secret"], (await seen)[0]);
    }

    [Fact]
    public async Task Old_routers_get_a_hash()
    {
        var (port, seen) = await ServeAsync(w => w.Any(x => x.StartsWith("=response=")) ? [["!done"]] : [["!done", "=ret=00ff"]], 2);
        await using var c = await Connect(port);
        Assert.Equal("=response=00" + Convert.ToHexStringLower(MD5.HashData([0, .. "secret"u8, 0, 0xFF])), (await seen)[1][2]);
    }

    [Fact]
    public async Task Wrong_password_and_closed_port()
    {
        var (port, _) = await ServeAsync(_ => [["!trap", "=message=invalid user name or password"], ["!done"]], 1);
        var e = await Assert.ThrowsAsync<RouterOsException>(() => Connect(port));
        Assert.Equal((RouterOsProblem.WrongLogin, "invalid user name or password"), (e.Problem, e.Message));
        using var free = new TcpListener(IPAddress.Loopback, 0);
        free.Start();
        var closed = ((IPEndPoint)free.LocalEndpoint).Port;
        free.Stop();
        Assert.Equal(RouterOsProblem.NotReachable, (await Assert.ThrowsAsync<RouterOsException>(() => Connect(closed))).Problem);
    }

    [Fact]
    public async Task Another_service_on_the_port_is_no_router()
    {
        var (port, _) = await ServeAsync(_ => [["HTTP/1.1 400"]], 1);
        Assert.Equal(RouterOsProblem.Protocol, (await Assert.ThrowsAsync<RouterOsException>(() => Connect(port))).Problem);
    }

    [Theory]
    [InlineData(0x7F, "7F")]
    [InlineData(0x80, "8080")]
    [InlineData(0x3FFF, "BFFF")]
    [InlineData(0x4000, "C04000")]
    [InlineData(0x200000, "E0200000")]
    public void Word_lengths(int n, string hex) => Assert.Equal(hex, Convert.ToHexString(RouterOsClient.EncodeLength(n)));

    private static IReadOnlyDictionary<string, string> Row(string text) => text.Split(';').Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => p[1]);

    [Fact]
    public void Joins_the_tables_by_mac()
    {
        var s = RouterReader.Join(new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, string>>>
        {
            ["/system/identity"] = [Row("name=Office")],
            ["/system/resource"] = [Row("board-name=hEX;version=7.16;uptime=1d")],
            ["/interface"] = [Row("name=ether2;type=ether;running=true;mac-address=00:11:22:00:00:FF"), Row("name=cameras;type=vlan;running=true")],
            ["/interface/vlan"] = [Row("name=cameras;vlan-id=20;interface=bridge")],
            ["/interface/bridge/vlan"] = [Row("bridge=bridge;vlan-ids=20;tagged=bridge;untagged=ether2"), Row("bridge=bridge;vlan-ids=30;untagged=ether3")],
            ["/interface/bridge/host"] = [Row("mac-address=00:11:22:00:00:01;on-interface=ether2;vid=20"), Row("mac-address=00:11:22:00:00:FF;on-interface=ether2;local=true")],
            ["/ip/address"] = [Row("address=192.0.2.1/24;interface=cameras")],
            ["/ip/arp"] = [Row("address=192.0.2.20;mac-address=00:11:22:00:00:01;interface=cameras"), Row("address=192.0.2.21;interface=cameras")],
            ["/ip/dhcp-server/lease"] = [Row("address=192.0.2.20;mac-address=00:11:22:00:00:01;host-name=cam-1"), Row("address=192.0.2.9;mac-address=00:11:22:00:00:02;host-name=x;comment=Kassa")],
        });
        Assert.Equal(("Office", "hEX", "7.16"), (s.Identity, s.Board, s.Version));
        Assert.Equal(new[] { new RouterClient("192.0.2.9", "00:11:22:00:00:02", "Kassa", "", "", ""), new RouterClient("192.0.2.20", "00:11:22:00:00:01", "cam-1", "ether2", "20", "") }, s.Clients);
        Assert.Equal(new[] { new RouterVlan("20", "cameras", "bridge", "bridge (T), ether2", "192.0.2.1/24", "192.0.2.0/24"), new RouterVlan("30", "", "bridge", "ether3", "", "") }, s.Vlans);
        Assert.Equal(1, s.Ports[0].Devices);
    }
}
