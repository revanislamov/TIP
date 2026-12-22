using Tmds.DBus.Protocol;

namespace Tip.Desktop.Linux;

/// <summary>
/// Avalonia shows the tray icon with the StatusNotifierItem protocol. KDE, Xfce, Cinnamon, MATE and Ubuntu's GNOME
/// have a host for it; plain GNOME (Fedora, Debian) has none without an extension.
/// </summary>
internal static class Tray
{
    public static bool IsAvailable()
    {
        var check = Task.Run(HasWatcherAsync);
        try { return check.Wait(TimeSpan.FromSeconds(2)) && check.Result; }
        catch (AggregateException) { return false; }
    }

    private static async Task<bool> HasWatcherAsync()
    {
        if (DBusAddress.Session is not { } address) return false;
        using var connection = new DBusConnection(address);
        await connection.ConnectAsync().ConfigureAwait(false);
        MessageBuffer message;
        using (var writer = connection.GetMessageWriter())
        {
            writer.WriteMethodCallHeader("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "NameHasOwner", "s", MessageFlags.None);
            writer.WriteString("org.kde.StatusNotifierWatcher");
            message = writer.CreateMessage();
        }
        return await connection.CallMethodAsync(message, static (Message m, object? _) => m.GetBodyReader().ReadBool(), null).ConfigureAwait(false);
    }
}
