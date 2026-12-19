using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;

namespace Tip.Core.MikroTik;

public enum RouterOsProblem { NotReachable, WrongLogin, CertificateChanged, Protocol }

public sealed class RouterOsException(RouterOsProblem problem, string details = "", Exception? inner = null) : Exception(details.Length > 0 ? details : problem.ToString(), inner)
{
    public RouterOsProblem Problem { get; } = problem;
}

/// <summary>
/// A client for the RouterOS API (port 8728, or 8729 with TLS). WinBox itself cannot be asked for data.
/// After the login it can only print lists, so it cannot change the router.
/// </summary>
public sealed class RouterOsClient : IAsyncDisposable
{
    public const int PlainPort = 8728, TlsPort = 8729;
    private const int MaxWord = 1 << 20, MaxRows = 200_000;
    private readonly TcpClient _tcp;
    private readonly Stream _stream;
    private readonly byte[] _small = new byte[4];

    private RouterOsClient(TcpClient tcp, Stream stream) => (_tcp, _stream) = (tcp, stream);

    /// <summary>SHA-256 of the router's certificate, or empty without TLS.</summary>
    public string Fingerprint { get; private init; } = "";

    /// <param name="knownFingerprint">The certificate seen before. Another one is refused before the password is sent.</param>
    public static async Task<RouterOsClient> ConnectAsync(string host, int port, bool tls, string user, string password, string? knownFingerprint, CancellationToken ct)
    {
        var tcp = new TcpClient();
        try
        {
            await tcp.ConnectAsync(host, port, ct).ConfigureAwait(false);
            Stream stream = tcp.GetStream();
            var fingerprint = "";
            if (tls)
            {
                // Routers sign their own certificates, so the first one is remembered instead of checked.
                var ssl = new SslStream(stream, false, (_, _, _, _) => true);
                await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, ct).ConfigureAwait(false);
                fingerprint = Convert.ToHexString(SHA256.HashData(ssl.RemoteCertificate!.GetRawCertData()));
                if (!string.IsNullOrEmpty(knownFingerprint) && knownFingerprint != fingerprint) throw new RouterOsException(RouterOsProblem.CertificateChanged);
                stream = ssl;
            }
            var client = new RouterOsClient(tcp, stream) { Fingerprint = fingerprint };
            await client.LoginAsync(user, password, ct).ConfigureAwait(false);
            return client;
        }
        catch (Exception e) when (e is SocketException or IOException or AuthenticationException)
        {
            tcp.Dispose();
            throw new RouterOsException(RouterOsProblem.NotReachable, e.Message, e);
        }
        catch
        {
            tcp.Dispose();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stream.DisposeAsync().ConfigureAwait(false);
        _tcp.Dispose();
    }

    private async Task LoginAsync(string user, string password, CancellationToken ct)
    {
        await WriteAsync(["/login", $"=name={user}", $"=password={password}"], ct).ConfigureAwait(false);
        var (_, done, error) = await ReadReplyAsync(ct).ConfigureAwait(false);
        if (error is not null) throw new RouterOsException(RouterOsProblem.WrongLogin, error);
        if (!done.TryGetValue("ret", out var challenge)) return;
        // RouterOS before 6.43 answers with a challenge and wants a hash of it.
        byte[] salt;
        try { salt = Convert.FromHexString(challenge); } catch (FormatException e) { throw new RouterOsException(RouterOsProblem.Protocol, "", e); }
        var hash = MD5.HashData([0, .. Encoding.UTF8.GetBytes(password), .. salt]);
        await WriteAsync(["/login", $"=name={user}", "=response=00" + Convert.ToHexStringLower(hash)], ct).ConfigureAwait(false);
        (_, _, error) = await ReadReplyAsync(ct).ConfigureAwait(false);
        if (error is not null) throw new RouterOsException(RouterOsProblem.WrongLogin, error);
    }

    /// <summary>Prints a menu such as "/ip/arp". A menu that this router does not have gives an empty list.</summary>
    public async Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> PrintAsync(string menu, CancellationToken ct)
    {
        try
        {
            await WriteAsync([menu + "/print"], ct).ConfigureAwait(false);
            return (await ReadReplyAsync(ct).ConfigureAwait(false)).Rows;
        }
        catch (IOException e) { throw new RouterOsException(RouterOsProblem.NotReachable, e.Message, e); }
    }

    private async Task<(List<IReadOnlyDictionary<string, string>> Rows, Dictionary<string, string> Done, string? Error)> ReadReplyAsync(CancellationToken ct)
    {
        var rows = new List<IReadOnlyDictionary<string, string>>();
        string? error = null;
        while (true)
        {
            var type = await ReadWordAsync(ct).ConfigureAwait(false);
            if (type.Length == 0) continue;
            var values = new Dictionary<string, string>();
            var message = "";
            while (await ReadWordAsync(ct).ConfigureAwait(false) is { Length: > 0 } word)
            {
                var equals = word[0] == '=' ? word.IndexOf('=', 1) : -1;
                if (equals > 0) values[word[1..equals]] = word[(equals + 1)..]; else message = word;
            }
            switch (type)
            {
                case "!re" when rows.Count < MaxRows: rows.Add(values); break;
                case "!done": return (rows, values, error);
                case "!trap": error ??= values.GetValueOrDefault("message", "error"); break;
                case "!empty": break;
                case "!fatal": throw new RouterOsException(RouterOsProblem.WrongLogin, message);
                default: throw new RouterOsException(RouterOsProblem.Protocol);
            }
        }
    }

    private async Task WriteAsync(string[] words, CancellationToken ct)
    {
        using var s = new MemoryStream();
        foreach (var w in words)
        {
            var b = Encoding.UTF8.GetBytes(w);
            s.Write(EncodeLength(b.Length));
            s.Write(b);
        }
        s.WriteByte(0);
        await _stream.WriteAsync(s.ToArray(), ct).ConfigureAwait(false);
        await _stream.FlushAsync(ct).ConfigureAwait(false);
    }

    /// <summary>The first bits of a word length tell how many bytes follow.</summary>
    public static byte[] EncodeLength(int n) => n switch
    {
        < 0x80 => [(byte)n],
        < 0x4000 => [(byte)(n >> 8 | 0x80), (byte)n],
        < 0x200000 => [(byte)(n >> 16 | 0xC0), (byte)(n >> 8), (byte)n],
        < 0x10000000 => [(byte)(n >> 24 | 0xE0), (byte)(n >> 16), (byte)(n >> 8), (byte)n],
        _ => [0xF0, (byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n],
    };

    private async Task<string> ReadWordAsync(CancellationToken ct)
    {
        await _stream.ReadExactlyAsync(_small.AsMemory(0, 1), ct).ConfigureAwait(false);
        int first = _small[0];
        var (more, length) = first switch { < 0x80 => (0, first), < 0xC0 => (1, first & 0x3F), < 0xE0 => (2, first & 0x1F), < 0xF0 => (3, first & 0x0F), _ => (4, 0) };
        await _stream.ReadExactlyAsync(_small.AsMemory(0, more), ct).ConfigureAwait(false);
        for (var i = 0; i < more; i++) length = length << 8 | _small[i];
        if (length is < 0 or > MaxWord) throw new RouterOsException(RouterOsProblem.Protocol);
        var word = new byte[length];
        await _stream.ReadExactlyAsync(word, ct).ConfigureAwait(false);
        return Encoding.UTF8.GetString(word);
    }
}
