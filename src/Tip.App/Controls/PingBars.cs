using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Tip.Core.Monitoring;

namespace Tip.App.Controls;

/// <summary>The last 30 pings. An answer is a tall bar, a missed ping is a short one, so colour is not the only sign.</summary>
public sealed class PingBars : Control
{
    private const double Bar = 3, Step = 4.5;

    public static readonly StyledProperty<int?[]?> HistoryProperty = AvaloniaProperty.Register<PingBars, int?[]?>(nameof(History));
    public static readonly StyledProperty<IBrush?> GoodProperty = AvaloniaProperty.Register<PingBars, IBrush?>(nameof(Good));
    public static readonly StyledProperty<IBrush?> BadProperty = AvaloniaProperty.Register<PingBars, IBrush?>(nameof(Bad));
    public static readonly StyledProperty<IBrush?> NoneProperty = AvaloniaProperty.Register<PingBars, IBrush?>(nameof(None));

    static PingBars() => AffectsRender<PingBars>(HistoryProperty, GoodProperty, BadProperty, NoneProperty);

    public int?[]? History { get => GetValue(HistoryProperty); set => SetValue(HistoryProperty, value); }
    public IBrush? Good { get => GetValue(GoodProperty); set => SetValue(GoodProperty, value); }
    public IBrush? Bad { get => GetValue(BadProperty); set => SetValue(BadProperty, value); }
    public IBrush? None { get => GetValue(NoneProperty); set => SetValue(NoneProperty, value); }

    protected override Size MeasureOverride(Size available) => new(DeviceTracker.HistoryLength * Step - (Step - Bar), 16);

    public override void Render(DrawingContext g)
    {
        var h = Bounds.Height;
        var history = History ?? [];
        var empty = DeviceTracker.HistoryLength - history.Length;
        for (var i = 0; i < DeviceTracker.HistoryLength; i++)
        {
            var (brush, height) = i < empty ? (None, 2.0) : history[i - empty] is null ? (Bad, h * 0.4) : (Good, h);
            if (brush is not null) g.DrawRectangle(brush, null, new Rect(i * Step, h - height, Bar, height), 1, 1);
        }
    }
}
