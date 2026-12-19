using System.ComponentModel;
using System.Diagnostics;
using Tip.Core.Net;

namespace Tip.Core.Nmap;

public static class NmapRunner
{
    /// <summary>Runs the nmap that the user installed, without a window. Cancelling stops the process.</summary>
    public static async Task<NmapResult> RunAsync(string nmapPath, NmapSettings settings, IpRange range,
        Action<double>? progress, Action<NmapHost>? found, CancellationToken ct)
    {
        var info = new ProcessStartInfo(nmapPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in NmapArguments.Build(settings, range)) info.ArgumentList.Add(a);

        using var process = Process.Start(info) ?? throw new InvalidOperationException("nmap did not start.");
        await using var stop = ct.Register(() =>
        {
            try { process.Kill(true); }
            catch (Exception e) when (e is InvalidOperationException or Win32Exception) { } // already finished
        });
        process.StandardInput.Close();
        var errors = process.StandardError.ReadToEndAsync(CancellationToken.None);
        var result = await NmapXml.ReadAsync(process.StandardOutput.BaseStream, progress, found, ct).ConfigureAwait(false);
        await process.WaitForExitAsync(ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (result.Completed || result.Error.Length > 0) return result;
        return result with { Error = (await errors.ConfigureAwait(false)).Trim() };
    }

    public static async Task<string?> VersionAsync(string nmapPath, CancellationToken ct)
    {
        try
        {
            var info = new ProcessStartInfo(nmapPath, ["--version"]) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            using var p = Process.Start(info);
            if (p is null) return null;
            var line = await p.StandardOutput.ReadLineAsync(ct).ConfigureAwait(false);
            return line?.Split(' ').SkipWhile(w => w != "version").Skip(1).FirstOrDefault();
        }
        catch (Win32Exception) { return null; }
    }
}
