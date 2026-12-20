using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Tip.Core.Data;
using Tip.Core.Mac;
using Tip.Core.Net;

namespace Tip.Core.Identify;

public interface IDeviceIdentifier
{
    /// <summary>Starts one round of questions to the local network. Dispose it when the scan ends.</summary>
    IIdentifySession Start(CancellationToken ct);
}

public interface IIdentifySession : IDisposable
{
    Task<DeviceIdentity> IdentifyAsync(string ip, Vendor vendor, string hostName, CancellationToken ct);
}

/// <summary>
/// Asks devices what they are: their web page, UPnP, multicast DNS, the search questions of their makers
/// and SNMP. It only reads what a device shows to everybody. Besides the standard SNMP name "public" it
/// never sends a user name or password.
/// </summary>
public sealed partial class DeviceIdentifier(ILocalNetwork network) : IDeviceIdentifier
{
    public IIdentifySession Start(CancellationToken ct) => new Session(network, ct);

    private sealed partial class Session : IIdentifySession
    {
        private static readonly TimeSpan Listen = TimeSpan.FromSeconds(4);
        // Small routers can need 3 seconds for the first byte of their page.
        private static readonly TimeSpan ConnectLimit = TimeSpan.FromSeconds(5), ShortLimit = TimeSpan.FromSeconds(2), WebTimeout = TimeSpan.FromSeconds(10);
        private const int MaxBody = 160 * 1024, MaxRecords = 500, MaxRedirects = 3;
        private static readonly string[] Services =
        [
            "_services._dns-sd._udp.local", "_device-info._tcp.local", "_companion-link._tcp.local", "_apple-mobdev2._tcp.local", "_airplay._tcp.local",
            "_googlecast._tcp.local", "_androidtvremote2._tcp.local", "_ipp._tcp.local", "_pdl-datastream._tcp.local", "_printer._tcp.local",
            "_hap._tcp.local", "_miio._udp.local", "_smb._tcp.local", "_workstation._tcp.local", "_rtsp._tcp.local",
        ];

        private readonly ILocalNetwork _network;
        private readonly IReadOnlyList<NetworkChoice> _networks;
        private readonly CancellationTokenSource _stop;
        private readonly ConcurrentDictionary<string, Uri> _upnp = new();
        private readonly ConcurrentDictionary<string, ConcurrentQueue<MdnsRecord>> _mdns = new();
        private readonly ConcurrentDictionary<string, Told> _told = new();
        private readonly SemaphoreSlim _slots = new(32);
        private readonly Task _listening;
        private readonly HttpClient _http;

        public Session(ILocalNetwork network, CancellationToken ct)
        {
            _network = network;
            _networks = network.Networks;
            _stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
            _http = new HttpClient(new SocketsHttpHandler
            {
                AllowAutoRedirect = false, UseCookies = false, UseProxy = false, ConnectTimeout = ConnectLimit,
                // Routers and cameras use certificates that nobody signed. Nothing secret is sent to them.
                SslOptions = new SslClientAuthenticationOptions { RemoteCertificateValidationCallback = (_, _, _, _) => true },
            }) { Timeout = WebTimeout };
            _listening = Task.WhenAll(_networks.SelectMany(n => new[] { SsdpAsync(n.Address, _stop.Token), MdnsAsync(n.Address, _stop.Token) }
                .Concat(Discovery.Questions.Select(q => DiscoverAsync(n.Address, q, _stop.Token)))));
        }

        public void Dispose() { _stop.Cancel(); _http.Dispose(); }

        private static async Task AskAsync(string localAddress, IPEndPoint group, IReadOnlyList<byte[]> questions, Action<string, byte[]> answer, CancellationToken ct, int localPort = 0)
        {
            try
            {
                using var udp = new UdpClient(AddressFamily.InterNetwork) { EnableBroadcast = true };
                // Some devices answer to the port of the question, which another program such as WinBox may use too.
                if (localPort != 0) udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                udp.Client.Bind(new IPEndPoint(IPAddress.Parse(localAddress), localPort));
                if (localPort != 0 && group.Address.GetAddressBytes()[0] == 239) udp.JoinMulticastGroup(group.Address, IPAddress.Parse(localAddress));
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
                limit.CancelAfter(Listen);
                for (var round = 0; round < 2; round++) // multicast packets get lost on Wi-Fi
                    foreach (var q in questions) await udp.SendAsync(q, group, limit.Token).ConfigureAwait(false);
                while (true)
                {
                    try
                    {
                        var r = await udp.ReceiveAsync(limit.Token).ConfigureAwait(false);
                        answer(r.RemoteEndPoint.Address.ToString(), r.Buffer);
                    }
                    catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionReset) { } // somebody refused the packet
                }
            }
            catch (Exception e) when (e is SocketException or OperationCanceledException) { }
        }

        private Task SsdpAsync(string local, CancellationToken ct)
        {
            var questions = new[] { "upnp:rootdevice", "ssdp:all" }.Select(t => Encoding.ASCII.GetBytes(
                $"M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: {t}\r\n\r\n")).ToList();
            return AskAsync(local, new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900), questions, (ip, data) =>
            {
                var m = Location().Match(Encoding.UTF8.GetString(data));
                // Only an address of the device itself is opened.
                if (m.Success && Uri.TryCreate(m.Groups[1].Value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttp && uri.Host == ip) _upnp.TryAdd(ip, uri);
            }, ct);
        }

        private Task MdnsAsync(string local, CancellationToken ct) =>
            AskAsync(local, new IPEndPoint(IPAddress.Parse("224.0.0.251"), 5353), [.. Services.Chunk(8).Select(Mdns.Query)], (ip, data) =>
            {
                var records = _mdns.GetOrAdd(ip, _ => []);
                foreach (var r in Mdns.Parse(data)) if (records.Count < MaxRecords) records.Enqueue(r);
            }, ct);

        private Task DiscoverAsync(string local, Discovery.Question q, CancellationToken ct) =>
            AskAsync(local, new IPEndPoint(IPAddress.Parse(q.Group), q.Port), [q.Packet], (ip, data) =>
            {
                if (q.Read(data) is not { } told) return;
                // The answer of the maker's own protocol is better than the general one of ONVIF, which has no brand.
                _told.AddOrUpdate(ip, told, (_, old) => old.Brand.Length == 0 && told.Brand.Length > 0 ? told : old);
            }, ct, q.LocalPort);

        private static async Task<(string Description, string Printer)> SnmpAsync(string ip, CancellationToken ct)
        {
            (string Description, string Printer) result = ("", "");
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(ShortLimit);
            try
            {
                using var udp = new UdpClient();
                udp.Connect(ip, 161); // only answers of this device are received
                foreach (var old in new[] { false, true }) await udp.SendAsync(Discovery.SnmpQuestion(old), limit.Token).ConfigureAwait(false);
                while (result.Description.Length == 0) result = Discovery.SnmpAnswer((await udp.ReceiveAsync(limit.Token).ConfigureAwait(false)).Buffer);
            }
            catch (SocketException) { }
            catch (OperationCanceledException) { ct.ThrowIfCancellationRequested(); }
            return result;
        }

        private static async Task<bool> IsOpenAsync(string ip, int port, CancellationToken ct)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(ShortLimit);
            try
            {
                using var tcp = new TcpClient();
                await tcp.ConnectAsync(ip, port, limit.Token).ConfigureAwait(false);
                return true;
            }
            catch (SocketException) { return false; }
            catch (OperationCanceledException) { ct.ThrowIfCancellationRequested(); return false; }
        }

        [GeneratedRegex(@"^location:\s*(\S+)", RegexOptions.IgnoreCase | RegexOptions.Multiline)] private static partial Regex Location();
        [GeneratedRegex("<title[^>]*>([^<]{0,400})", RegexOptions.IgnoreCase)] private static partial Regex Title();

        private sealed record WebPage(string Head, string Title, string Body);

        private async Task<WebPage?> ReadPageAsync(Uri uri, CancellationToken ct)
        {
            try
            {
                for (var i = 0; i <= MaxRedirects; i++)
                {
                    using var response = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                    if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is { } to)
                    {
                        var next = new Uri(uri, to);
                        if (next.Host != uri.Host || next.Scheme is not ("http" or "https")) return null;
                        uri = next;
                        continue;
                    }
                    var body = await ReadTextAsync(response, ct).ConfigureAwait(false);
                    var title = Fingerprint.Clean(WebUtility.HtmlDecode(Title().Match(body).Groups[1].Value));
                    var server = response.Headers.TryGetValues("Server", out var s) ? string.Join(' ', s) : "";
                    return new WebPage($"{title} | {server} | {response.Headers.WwwAuthenticate}", title, body);
                }
            }
            catch (Exception e) when (e is HttpRequestException or IOException or UriFormatException or InvalidOperationException) { }
            catch (OperationCanceledException) { ct.ThrowIfCancellationRequested(); }
            return null;
        }

        private static async Task<string> ReadTextAsync(HttpResponseMessage response, CancellationToken ct)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(WebTimeout);
            await using var stream = await response.Content.ReadAsStreamAsync(limit.Token).ConfigureAwait(false);
            var buffer = new byte[MaxBody];
            var n = await stream.ReadAtLeastAsync(buffer, MaxBody, false, limit.Token).ConfigureAwait(false);
            return Encoding.UTF8.GetString(buffer, 0, n);
        }

        private static async Task<string> CertificateNameAsync(string ip, CancellationToken ct)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(ConnectLimit);
            try
            {
                using var tcp = new TcpClient();
                await tcp.ConnectAsync(ip, 443, limit.Token).ConfigureAwait(false);
                await using var tls = new SslStream(tcp.GetStream(), false, (_, _, _, _) => true);
                await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = ip }, limit.Token).ConfigureAwait(false);
                return tls.RemoteCertificate?.Subject ?? "";
            }
            catch (Exception e) when (e is SocketException or IOException or AuthenticationException) { return ""; }
            catch (OperationCanceledException) { ct.ThrowIfCancellationRequested(); return ""; }
        }

        private async Task<(string Type, string Maker, string Model)> ReadUpnpAsync(string ip, CancellationToken ct)
        {
            if (!_upnp.TryGetValue(ip, out var uri)) return ("", "", "");
            try
            {
                using var response = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                using var reader = XmlReader.Create(new StringReader(await ReadTextAsync(response, ct).ConfigureAwait(false)), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
                var device = XDocument.Load(reader).Descendants().FirstOrDefault(x => x.Name.LocalName == "device");
                string Value(string name) => device?.Elements().FirstOrDefault(x => x.Name.LocalName == name)?.Value.Trim() ?? "";
                var (model, number) = (Value("modelName"), Value("modelNumber"));
                // "Wireless Router" with the number "AC1200": both are needed.
                if (!model.Any(char.IsDigit) && number.Any(char.IsAsciiLetter)) model = $"{model} {number}".Trim();
                return (Value("deviceType"), Value("manufacturer"), model);
            }
            catch (Exception e) when (e is HttpRequestException or IOException or XmlException or InvalidOperationException) { return ("", "", ""); }
            catch (OperationCanceledException) { ct.ThrowIfCancellationRequested(); return ("", "", ""); }
        }

        public async Task<DeviceIdentity> IdentifyAsync(string ip, Vendor vendor, string hostName, CancellationToken ct)
        {
            if (_networks.FirstOrDefault(n => n.Address == ip) is { } own) return new DeviceIdentity(DeviceKind.Computer, Fingerprint.Clean(own.Adapter));
            if (_network.IsOnLink(ip)) await _listening.WaitAsync(ct).ConfigureAwait(false);
            await _slots.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                var web = ReadPageAsync(new Uri($"http://{ip}/"), ct);
                var certificate = CertificateNameAsync(ip, ct);
                var snmp = SnmpAsync(ip, ct);
                var ports = Fingerprint.Ports.Select(p => (Port: p, Open: IsOpenAsync(ip, p, ct))).ToList();
                var upnp = await ReadUpnpAsync(ip, ct).ConfigureAwait(false);
                var subject = await certificate.ConfigureAwait(false);
                var page = await web.ConfigureAwait(false);
                if (page is null && subject.Length > 0) page = await ReadPageAsync(new Uri($"https://{ip}/"), ct).ConfigureAwait(false);
                var records = _mdns.TryGetValue(ip, out var found) ? found.ToArray() : [];

                var openPorts = new List<int>();
                foreach (var (port, open) in ports) if (await open.ConfigureAwait(false)) openPorts.Add(port);

                string Text(string key) => records.SelectMany(r => r.Texts).FirstOrDefault(t => t.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase))?[(key.Length + 1)..] ?? "";
                return Fingerprint.Decide(new Evidence
                {
                    Vendor = vendor, HostName = hostName, IsGateway = _networks.Any(n => n.Gateway == ip),
                    WebHead = page is null && subject.Length == 0 ? "" : $"{page?.Head} | {subject}", WebTitle = page?.Title ?? "", WebBody = page?.Body ?? "",
                    UpnpType = upnp.Type, UpnpMaker = upnp.Maker, UpnpModel = upnp.Model,
                    Services = [.. records.SelectMany(r => new[] { r.Name, r.Target }).Select(ServiceOf).Where(s => s.Length > 0).Distinct()],
                    MdnsModel = new[] { "ty", "md", "model", "am", "rpMd" }.Select(Text).FirstOrDefault(v => v.Length > 0) ?? "",
                    Told = _told.GetValueOrDefault(ip), SnmpDescription = (await snmp.ConfigureAwait(false)).Description, SnmpPrinter = snmp.Result.Printer,
                    OpenPorts = openPorts,
                    MdnsName = records.Select(r => r.Target).FirstOrDefault(t => t.Length > 0 && t[0] != '_') ?? "",
                });
            }
            finally { _slots.Release(); }
        }

        /// <summary>"Printer._ipp._tcp.local" gives "_ipp._tcp.local".</summary>
        private static string ServiceOf(string name)
        {
            if (!name.Contains("._tcp") && !name.Contains("._udp")) return "";
            return name[0] == '_' ? name : name[(name.IndexOf("._", StringComparison.Ordinal) + 1)..];
        }
    }
}
