using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Tip.Core.Data;

namespace Tip.App.Services;

/// <summary>Keeps the main window on the screen and remembers its size, its place and whether it was maximized.</summary>
public sealed class WindowPlacement
{
    private const string Key = "window";
    /// <summary>Title bar and frame, which Width and Height do not include.</summary>
    private const double FrameWidth = 16, FrameHeight = 40;
    private readonly Window _window;
    private readonly TipDatabase _db;
    private PixelPoint _place;
    private Size _size;
    private bool _maximized;

    public WindowPlacement(Window window, TipDatabase db)
    {
        (_window, _db) = (window, db);
        Restore();
        window.Opened += (_, _) => Remember();
        window.Resized += (_, _) => Later();
        window.PositionChanged += (_, _) => Later();
        window.PropertyChanged += (_, e) =>
        {
            if (e.Property == Window.WindowStateProperty) Later();
        };
    }

    /// <summary>The largest size and the place that keep the whole window inside the free part of a screen.</summary>
    public static (Size Size, PixelPoint Place) Fit(Size wanted, PixelPoint? place, PixelRect area, double scale)
    {
        var size = new Size(Math.Min(wanted.Width, area.Width / scale - FrameWidth), Math.Min(wanted.Height, area.Height / scale - FrameHeight));
        var (w, h) = ((int)Math.Ceiling((size.Width + FrameWidth) * scale), (int)Math.Ceiling((size.Height + FrameHeight) * scale));
        var p = place ?? new PixelPoint(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2);
        return (size, new PixelPoint(Math.Clamp(p.X, area.X, Math.Max(area.X, area.Right - w)), Math.Clamp(p.Y, area.Y, Math.Max(area.Y, area.Bottom - h))));
    }

    private void Restore()
    {
        (_size, PixelPoint? saved) = (new Size(_window.Width, _window.Height), null);
        var n = (_db.GetSetting(Key) ?? "").Split(',').Select(t => int.TryParse(t, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v) ? v : (int?)null).ToArray();
        if (n is [int x, int y, int w and > 0, int h and > 0, int max]) (saved, _size, _maximized) = (new PixelPoint(x, y), new Size(w, h), max == 1);

        // The saved screen may be gone, for example after a laptop left its monitor.
        var screen = (saved is { } s ? _window.Screens.ScreenFromPoint(s + new PixelVector(40, 40)) : null) ?? _window.Screens.Primary ?? _window.Screens.All.FirstOrDefault();
        if (screen is null) return;
        (_size, _place) = Fit(_size, saved, screen.WorkingArea, screen.Scaling);
        (_window.MinWidth, _window.MinHeight) = (Math.Min(_window.MinWidth, _size.Width), Math.Min(_window.MinHeight, _size.Height));
        _window.WindowStartupLocation = WindowStartupLocation.Manual;
        (_window.Width, _window.Height, _window.Position) = (_size.Width, _size.Height, _place);
        if (_maximized) _window.WindowState = WindowState.Maximized;
    }

    // Size and place change before the state does when the window is maximized.
    private void Later() => Dispatcher.UIThread.Post(Remember, DispatcherPriority.Background);

    private void Remember()
    {
        if (!_window.IsVisible || _window.WindowState == WindowState.Minimized) return;
        _maximized = _window.WindowState is WindowState.Maximized or WindowState.FullScreen;
        if (!_maximized) (_size, _place) = (_window.ClientSize, _window.Position);
    }

    public void Show()
    {
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = _maximized ? WindowState.Maximized : WindowState.Normal;
        _window.Activate();
    }

    public void Save()
    {
        Remember();
        _db.SetSetting(Key, string.Create(CultureInfo.InvariantCulture, $"{_place.X},{_place.Y},{(int)_size.Width},{(int)_size.Height},{(_maximized ? 1 : 0)}"));
    }
}
