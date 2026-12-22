using System.Net.Sockets;
using System.Text;

namespace Tip.Desktop.Linux;

/// <summary>
/// One copy per data folder. A locked file says that a copy runs; a Unix socket next to it takes the messages "show" and "quit".
/// Named events, which the Windows version uses, do not exist on Linux.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private const string Prefix = "TIP-";
    private readonly FileStream _lock;
    private readonly Socket _socket;
    private readonly string _socketPath;

    private SingleInstance(FileStream lockFile, Socket socket, string socketPath) => (_lock, _socket, _socketPath) = (lockFile, socket, socketPath);

    /// <summary>The lock and the socket of this data folder, or null when another copy holds them.</summary>
    public static SingleInstance? TryStart(string dataFolder)
    {
        var (lockPath, socketPath) = Paths(dataFolder);
        FileStream lockFile;
        // .NET locks the whole file with flock for FileShare.None, and the kernel frees it when the process ends.
        try { lockFile = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { return null; }
        try
        {
            File.Delete(socketPath); // left by a copy that crashed
            var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            socket.Bind(new UnixDomainSocketEndPoint(socketPath));
            socket.Listen(4);
            return new SingleInstance(lockFile, socket, socketPath);
        }
        catch
        {
            lockFile.Dispose();
            throw;
        }
    }

    /// <summary>Accepts messages until the program ends. A message that came before this call is handled now.</summary>
    public void Listen(Action show, Action quit)
    {
        var thread = new Thread(() =>
        {
            while (true)
            {
                try
                {
                    using var client = _socket.Accept();
                    client.ReceiveTimeout = 2000;
                    var buffer = new byte[16];
                    var n = client.Receive(buffer);
                    var message = Encoding.ASCII.GetString(buffer, 0, n).Trim();
                    if (message == "show") show();
                    else if (message == "quit") { quit(); return; }
                }
                catch (SocketException) { }
                catch (ObjectDisposedException) { return; }
            }
        }) { IsBackground = true, Name = "TIP messages" };
        thread.Start();
    }

    /// <summary>Asks the copy that runs with this data folder to show its window. It may still be starting.</summary>
    public static bool ShowOther(string dataFolder)
    {
        var (_, socketPath) = Paths(dataFolder);
        for (var i = 0; i < 50; i++)
        {
            if (Send(socketPath, "show")) return true;
            Thread.Sleep(100);
        }
        return false;
    }

    /// <summary>Closes every running copy of this user. Exit code 1 means that one is still running after 10 seconds.</summary>
    public static int QuitAll()
    {
        var folder = RuntimeFolder();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (clock.Elapsed < TimeSpan.FromSeconds(10))
        {
            var running = Directory.EnumerateFiles(folder, Prefix + "*.lock").Where(IsLocked).ToList();
            if (running.Count == 0) return 0;
            foreach (var l in running) Send(Path.ChangeExtension(l, ".sock"), "quit"); // repeated, because a copy that is still starting has no socket yet
            Thread.Sleep(100);
        }
        return 1;
    }

    private static bool IsLocked(string lockPath)
    {
        try { using var _ = new FileStream(lockPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None); return false; }
        catch (FileNotFoundException) { return false; }
        catch (IOException) { return true; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static bool Send(string socketPath, string message)
    {
        try
        {
            using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            socket.Connect(new UnixDomainSocketEndPoint(socketPath));
            socket.Send(Encoding.ASCII.GetBytes(message));
            return true;
        }
        catch (SocketException) { return false; }
    }

    private static (string Lock, string Socket) Paths(string dataFolder)
    {
        // Linux file names are case-sensitive, so the folder is hashed as it is. FNV-1a, because .NET's SHA-256 needs OpenSSL,
        // and starting should not depend on it.
        var hash = 14695981039346656037UL;
        foreach (var b in Encoding.UTF8.GetBytes(dataFolder)) hash = (hash ^ b) * 1099511628211UL;
        var id = Prefix + hash.ToString("X16");
        var folder = RuntimeFolder();
        return (Path.Combine(folder, id + ".lock"), Path.Combine(folder, id + ".sock"));
    }

    /// <summary>$XDG_RUNTIME_DIR belongs to the user alone. Without it a private folder in /tmp is made.</summary>
    private static string RuntimeFolder()
    {
        if (Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } run && Path.IsPathFullyQualified(run) && Directory.Exists(run)) return run;
        var folder = Path.Combine(Path.GetTempPath(), $"tip-{Environment.UserName}");
        Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return folder;
    }

    public void Dispose()
    {
        _socket.Dispose();
        try { File.Delete(_socketPath); } catch (IOException) { }
        _lock.Dispose();
    }
}
