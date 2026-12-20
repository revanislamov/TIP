using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Tip.App.Controls;

/// <summary>
/// Equal tiles. With Columns = 0 it picks the number of columns that shows every tile as large as possible
/// without scrolling. With Columns = 3 the screen is divided into 3 x 3 and the rest is reached by scrolling.
/// </summary>
public sealed class FitPanel : Panel
{
    private const double MinWidth0 = 112, MinHeight0 = 54, Shape = 1.7;

    public static readonly StyledProperty<int> ColumnsProperty = AvaloniaProperty.Register<FitPanel, int>(nameof(Columns));
    /// <summary>Font sizes that match the size of the tiles.</summary>
    public static readonly StyledProperty<double> LargeFontProperty = AvaloniaProperty.Register<FitPanel, double>(nameof(LargeFont), 14);
    public static readonly StyledProperty<double> SmallFontProperty = AvaloniaProperty.Register<FitPanel, double>(nameof(SmallFont), 12);

    /// <summary>A tile has room for four lines of text.</summary>
    public static readonly StyledProperty<bool> IsRoomyProperty = AvaloniaProperty.Register<FitPanel, bool>(nameof(IsRoomy), true);

    static FitPanel() => AffectsMeasure<FitPanel>(ColumnsProperty);

    private ScrollViewer? _scroll;
    private int _columns = 1;
    private Size _tile;

    public int Columns { get => GetValue(ColumnsProperty); set => SetValue(ColumnsProperty, value); }
    public double LargeFont { get => GetValue(LargeFontProperty); private set => SetValue(LargeFontProperty, value); }
    public double SmallFont { get => GetValue(SmallFontProperty); private set => SetValue(SmallFontProperty, value); }
    public bool IsRoomy { get => GetValue(IsRoomyProperty); private set => SetValue(IsRoomyProperty, value); }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _scroll = this.FindAncestorOfType<ScrollViewer>();
        if (_scroll is not null) _scroll.SizeChanged += OnScrollSize;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_scroll is not null) _scroll.SizeChanged -= OnScrollSize;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnScrollSize(object? sender, SizeChangedEventArgs e) => InvalidateMeasure();

    /// <summary>The number of columns that gives the largest tiles when all of them have to be visible.</summary>
    public static int BestColumns(int count, double width, double height)
    {
        var (best, bestSize) = (1, 0.0);
        for (var columns = 1; columns <= count; columns++)
        {
            var rows = (count + columns - 1) / columns;
            var size = Math.Min(width / columns / Shape, height / rows);
            if (size > bestSize + 0.01) (best, bestSize) = (columns, size);
        }
        return best;
    }

    protected override Size MeasureOverride(Size available)
    {
        var count = Children.Count;
        if (count == 0) return default;
        var width = double.IsInfinity(available.Width) ? 800 : available.Width;
        var height = double.IsInfinity(available.Height) ? _scroll?.Bounds.Height ?? 0 : available.Height;
        if (height <= 0) height = 400;
        var most = Math.Max(1, (int)(width / MinWidth0));
        _columns = Math.Min(most, Columns > 0 ? Columns : BestColumns(count, width, height));
        var rows = Columns > 0 ? Columns : (count + _columns - 1) / _columns;
        // Rounded down, so that no scroll bar appears because of half a pixel.
        _tile = new Size(Math.Floor(width / _columns), Math.Max(MinHeight0, Math.Floor(height / rows)));
        var font = Math.Clamp(Math.Min(_tile.Height * 0.17, _tile.Width * 0.09), 13, 34);
        (LargeFont, SmallFont) = (Math.Round(font), Math.Max(11, Math.Round(font * 0.78)));
        IsRoomy = _tile.Height >= 84;
        foreach (var c in Children) c.Measure(_tile);
        return new Size(_tile.Width * _columns, _tile.Height * ((count + _columns - 1) / _columns));
    }

    protected override Size ArrangeOverride(Size final)
    {
        for (var i = 0; i < Children.Count; i++)
            Children[i].Arrange(new Rect(i % _columns * _tile.Width, i / _columns * _tile.Height, _tile.Width, _tile.Height));
        return final;
    }
}
