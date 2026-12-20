using System.Text.Json;
using System.Text.Json.Serialization;
using Tip.Core.Net;

namespace Tip.Core.Data;

public enum BackupProblem { Damaged, Newer }

public sealed class BackupException(BackupProblem problem) : Exception(problem.ToString())
{
    public BackupProblem Problem { get; } = problem;
}

public static class Backup
{
    private const string FormatName = "tip-backup";
    private const int CurrentVersion = 1;

    internal sealed record Entry(string? Ip, string? Name, string? Group, string? Note, string? Location, string? Mac, string? Model, string? Kind, bool Ignored = false);
    internal sealed record Document(string? Format, int Version, List<Entry?>? Devices, Dictionary<string, string?>? Settings);

    public static void Export(TipDatabase db, Stream stream) =>
        JsonSerializer.Serialize(stream, new Document(FormatName, CurrentVersion,
            [.. db.GetDevices().Select(d => new Entry(d.Ip, d.Name, d.Group, d.Note, d.Location, d.Mac, d.Model, d.Kind.ToString(), d.Ignored))],
            db.GetSettings().ToDictionary(s => s.Key, s => (string?)s.Value)), BackupJson.Default.Document);

    /// <summary>Checks the whole file first, so a bad file changes nothing.</summary>
    /// <returns>The number of devices in the file.</returns>
    public static int Import(TipDatabase db, Stream stream)
    {
        Document? doc;
        try { doc = JsonSerializer.Deserialize(stream, BackupJson.Default.Document); }
        catch (JsonException) { throw new BackupException(BackupProblem.Damaged); }
        if (doc?.Format != FormatName) throw new BackupException(BackupProblem.Damaged);
        if (doc.Version > CurrentVersion) throw new BackupException(BackupProblem.Newer);
        if (doc.Devices is null || doc.Devices.Any(d => d is null || !Ipv4.TryParse(d.Ip, out _))) throw new BackupException(BackupProblem.Damaged);
        db.Merge(doc.Devices.Select(d => new Device
        {
            Ip = d!.Ip!, Name = d.Name ?? "", Group = d.Group ?? "", Note = d.Note ?? "",
            Location = d.Location ?? "", Mac = Mac.MacAddress.Format(d.Mac),
            Model = d.Model ?? "", Kind = Enum.TryParse<DeviceKind>(d.Kind, out var kind) ? kind : DeviceKind.Unknown, Ignored = d.Ignored,
        }), (doc.Settings ?? []).Where(s => s.Value is not null).Select(s => KeyValuePair.Create(s.Key, s.Value!)));
        return doc.Devices.Count;
    }
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, WriteIndented = true)]
[JsonSerializable(typeof(Backup.Document))]
internal sealed partial class BackupJson : JsonSerializerContext;
