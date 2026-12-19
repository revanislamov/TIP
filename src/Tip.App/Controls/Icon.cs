using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Tip.App.Controls;

/// <summary>A 24x24 outline icon drawn in the text colour of its parent.</summary>
public sealed class Icon : Control
{
    private const double Grid = 24, Thickness = 1.75;

    public static readonly StyledProperty<Geometry?> DataProperty = AvaloniaProperty.Register<Icon, Geometry?>(nameof(Data));

    static Icon() => AffectsRender<Icon>(DataProperty, TextElement.ForegroundProperty);

    public Geometry? Data { get => GetValue(DataProperty); set => SetValue(DataProperty, value); }

    protected override Size MeasureOverride(Size available) => new(22, 22);

    public override void Render(DrawingContext g)
    {
        if (Data is null) return;
        using (g.PushTransform(Matrix.CreateScale(Bounds.Width / Grid, Bounds.Height / Grid)))
            g.DrawGeometry(null, new Pen(TextElement.GetForeground(this), Thickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Data);
    }
}
