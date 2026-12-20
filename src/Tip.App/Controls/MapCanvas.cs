using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Tip.App.Services;
using Tip.App.ViewModels;
using Tip.Core.Data;
using Tip.Core.Topology;

namespace Tip.App.Controls;

/// <summary>
/// Draws the topology itself instead of making a control for every node, so 500 devices stay quick.
/// Drag the background to move, turn the wheel to zoom, drop a node on a switch to connect it.
/// </summary>
public sealed class MapCanvas : Control
{
    private const double MinScale = 0.2, MaxScale = 2, Space = 40, DragStart = 5, KnobSize = 10, DetailScale = 0.45;
    private readonly Dictionary<(string, double, IBrush, bool), FormattedText> _texts = [];
    private MapViewModel? _map;
    private double _scale = 1;
    private Vector _offset;
    private bool _fitted;
    private Point _pressed, _pointer;
    private long _pressedNode;
    private enum Drag { None, Wait, Pan, Node, Box }
    private Drag _drag;
    private static readonly Cursor Hand = new(StandardCursorType.Hand);

    public MapCanvas()
    {
        ClipToBounds = true;
        Focusable = true;
        ActualThemeVariantChanged += (_, _) => { _texts.Clear(); InvalidateVisual(); };
        DataContextChanged += (_, _) => Watch(DataContext as MapViewModel);
    }

    private void Watch(MapViewModel? map)
    {
        if (_map == map) return;
        if (_map is not null) _map.Changed -= InvalidateVisual;
        _map = map;
        if (map is not null) map.Changed += InvalidateVisual;
        _fitted = false;
        InvalidateVisual();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { Watch(null); base.OnDetachedFromVisualTree(e); }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Watch(DataContext as MapViewModel); }
    protected override void OnSizeChanged(SizeChangedEventArgs e) { base.OnSizeChanged(e); if (!_fitted) Fit(); }

    // View

    public void Fit()
    {
        if (_map is null || Bounds.Width <= 0) return;
        var l = _map.Layout;
        _scale = Math.Clamp(Math.Min(Bounds.Width / (l.TotalWidth + 2 * Space), Bounds.Height / (l.TotalHeight + 2 * Space)), MinScale, 1);
        _offset = new Vector(Math.Max(Space * _scale, (Bounds.Width - l.TotalWidth * _scale) / 2), Math.Max(Space * _scale, Math.Min(Space, (Bounds.Height - l.TotalHeight * _scale) / 2)));
        _fitted = true;
        InvalidateVisual();
    }

    public void Zoom(double factor) => Zoom(factor, new Point(Bounds.Width / 2, Bounds.Height / 2));

    private void Zoom(double factor, Point at)
    {
        var scale = Math.Clamp(_scale * factor, MinScale, MaxScale);
        _offset = at - (at - _offset) * (scale / _scale);
        _scale = scale;
        _fitted = true;
        InvalidateVisual();
    }

    /// <summary>Moves a node to the middle.</summary>
    public void Show(long id)
    {
        if (_map?.Layout.Nodes.FirstOrDefault(n => n.Node.Id == id) is not { } n) return;
        _scale = Math.Max(_scale, 0.8);
        _offset = new Vector(Bounds.Width / 2 - (n.X + MapLayout.Width / 2) * _scale, Bounds.Height / 2 - (n.Y + MapLayout.Height / 2) * _scale);
        InvalidateVisual();
    }

    private Point ToMap(Point p) => new((p.X - _offset.X) / _scale, (p.Y - _offset.Y) / _scale);
    private static Rect RectOf(PlacedNode n) => new(n.X, n.Y, MapLayout.Width, MapLayout.Height);
    private static Point KnobOf(PlacedNode n) => new(n.X + MapLayout.Width / 2, n.Y + MapLayout.Height);
    private PlacedNode? NodeAt(Point p) { var at = ToMap(p); return _map?.Layout.Nodes.FirstOrDefault(n => RectOf(n).Contains(at)); }
    private bool HasKnob(PlacedNode n) => _map!.Network.ChildrenOf(n.Node.Id).Any();

    /// <summary>Where a node is on the control, for tests.</summary>
    public Point CentreOf(long id)
    {
        var n = _map!.Layout.Nodes.First(x => x.Node.Id == id);
        return new Point((n.X + MapLayout.Width / 2) * _scale + _offset.X, (n.Y + MapLayout.Height / 2) * _scale + _offset.Y);
    }

    // Pointer

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        Zoom(Math.Pow(1.15, e.Delta.Y), e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_map is null) return;
        Focus();
        (_pressed, _pointer) = (e.GetPosition(this), e.GetPosition(this));
        var at = ToMap(_pressed);
        var point = e.GetCurrentPoint(this).Properties;
        if (point.IsLeftButtonPressed && _map.Layout.Nodes.FirstOrDefault(n => HasKnob(n) && Distance(KnobOf(n), at) <= KnobSize + 3) is { } knob) { _map.Toggle(knob.Node.Id); return; }
        var node = NodeAt(_pressed);
        var add = (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Shift)) != 0;
        _pressedNode = node?.Node.Id ?? 0;
        if (point.IsRightButtonPressed) { if (node is not null && !_map.Selection.Contains(node.Node.Id)) _map.Select(node.Node.Id, false); return; }
        if (!point.IsLeftButtonPressed && !point.IsMiddleButtonPressed) return;
        if (node is not null && point.IsLeftButtonPressed)
        {
            if (e.ClickCount == 2) { _map.SelectMany([node.Node.Id]); _map.EditCommand.Execute(null); return; }
            if (add || !_map.Selection.Contains(node.Node.Id)) _map.Select(node.Node.Id, add);
            _drag = Drag.Wait;
        }
        else _drag = add ? Drag.Box : Drag.Pan;
        e.Pointer.Capture(this);
    }

    private static double Distance(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var now = e.GetPosition(this);
        if (_drag == Drag.Wait && Distance(now, _pressed) > DragStart) _drag = Drag.Node;
        if (_drag == Drag.Pan) { _offset += now - _pointer; _fitted = true; }
        _pointer = now;
        if (_drag is Drag.Pan or Drag.Node or Drag.Box) InvalidateVisual();
        else Cursor = NodeAt(now) is null ? null : Hand;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var drag = _drag;
        _drag = Drag.None;
        e.Pointer.Capture(null);
        if (_map is null) return;
        if (drag == Drag.Node) { if (NodeAt(_pointer) is { } target && !_map.Selection.Contains(target.Node.Id)) _map.Drop(target.Node.Id); }
        else if (drag == Drag.Box) { var box = new Rect(ToMap(_pressed), ToMap(_pointer)).Normalize(); _map.SelectMany(_map.Layout.Nodes.Where(n => RectOf(n).Intersects(box)).Select(n => n.Node.Id).ToList()); }
        else if (drag == Drag.Pan && Distance(_pressed, _pointer) < DragStart) _map.SelectMany([]);
        else if (drag == Drag.Wait && e.KeyModifiers == KeyModifiers.None) _map.Select(_pressedNode, false);
        InvalidateVisual();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { base.OnPointerCaptureLost(e); _drag = Drag.None; InvalidateVisual(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key is Key.Add or Key.OemPlus) Zoom(1.2);
        else if (e.Key is Key.Subtract or Key.OemMinus) Zoom(1 / 1.2);
        else if (e.Key is Key.D0 or Key.Home) Fit();
        else if (e.Key == Key.Escape && _drag != Drag.None) { _drag = Drag.None; InvalidateVisual(); }
        else if (e.Key == Key.Escape) _map?.SelectMany([]);
        else if (e.Key == Key.Enter && _map is { HasSelection: true }) _map.EditCommand.Execute(null);
        else return;
        e.Handled = true;
    }

    // Drawing

    private IBrush Brush(string key) => this.TryFindResource(key, ActualThemeVariant, out var b) && b is IBrush brush ? brush : Brushes.Gray;

    private FormattedText Text(string text, double size, IBrush brush, bool bold, double width)
    {
        if (_texts.Count > 4000) _texts.Clear();
        var key = ($"{text}|{width}", size, brush, bold);
        if (_texts.TryGetValue(key, out var known)) return known;
        var family = this.TryFindResource("AppFont", out var f) && f is FontFamily font ? font : FontFamily.Default;
        return _texts[key] = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(family, weight: bold ? FontWeight.SemiBold : FontWeight.Normal), size, brush)
        { MaxTextWidth = Math.Max(1, width), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
    }

    public override void Render(DrawingContext g)
    {
        g.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size)); // receives the pointer everywhere
        if (_map is null) return;
        var view = new Rect(ToMap(default), ToMap(new Point(Bounds.Width, Bounds.Height)));
        using (g.PushTransform(Matrix.CreateScale(_scale, _scale) * Matrix.CreateTranslation(_offset.X, _offset.Y))) Draw(g, view, _scale >= DetailScale, true);
        if (_drag == Drag.Box) g.DrawRectangle(Brush("Selected"), new Pen(Brush("Accent")), new Rect(_pressed, _pointer).Normalize());
        if (_drag != Drag.Node) return;
        var text = Text(_map.SelectionTitle, 13, Brush("OnAccent"), true, 220);
        var box = new Rect(_pointer.X + 14, _pointer.Y + 10, text.Width + 20, 28);
        g.DrawRectangle(Brush("Accent"), null, new RoundedRect(box, 8));
        g.DrawText(text, new Point(box.X + 10, box.Y + (28 - text.Height) / 2));
    }

    private void Draw(DrawingContext g, Rect view, bool details, bool live)
    {
        var map = _map!;
        var target = live && _drag == Drag.Node ? NodeAt(_pointer) : null;
        var (line, accent, bad) = (new Pen(Brush("FieldLine"), 1.5), new Pen(Brush("Accent"), 2.5), new Pen(Brush("Bad"), 1.5, new DashStyle([4, 3], 0)));
        var labels = map.Layout.Nodes.ToDictionary(n => n.Node.Id, n => map.LabelOf(n.Node.Id));
        foreach (var pass in new[] { false, true }) // chosen cables are on top
            foreach (var n in map.Layout.Nodes)
            {
                if (n.Line.Length == 0 || (live && map.Selection.Contains(n.Node.Id)) != pass) continue;
                var pen = pass ? accent : labels[n.Node.Id].State == MapState.Offline ? bad : line;
                for (var i = 0; i + 3 < n.Line.Length; i += 2) g.DrawLine(pen, new Point(n.Line[i], n.Line[i + 1]), new Point(n.Line[i + 2], n.Line[i + 3]));
            }
        if (map.Layout.HasLoose && details)
            g.DrawText(Text(L.T("Map.Loose"), 14, Brush("Text2"), true, 600), new Point(0, map.Layout.LooseTop - 30));
        foreach (var n in map.Layout.Nodes)
            if (view.Intersects(RectOf(n).Inflate(KnobSize))) DrawNode(g, n, labels[n.Node.Id], details, live && map.Selection.Contains(n.Node.Id), target == n);
    }

    private void DrawNode(DrawingContext g, PlacedNode n, MapLabel label, bool details, bool selected, bool target)
    {
        var r = RectOf(n);
        // Red is for the place of the fault. Devices that are only behind it have a red frame.
        var behind = label.State == MapState.Offline && _map!.Network.ParentOf(n.Node.Id) is var p and not 0 && _map.LabelOf(p).State == MapState.Offline;
        var red = label.State == MapState.Offline && !behind;
        var (text, soft) = red ? (Brush("OnCard"), Brush("OnCard")) : label.State is MapState.Ignored || behind ? (Brush("Text2"), Brush("Text2")) : (Brush("Text"), Brush("Text2"));
        var frame = target || selected ? new Pen(Brush("Accent"), 2.5) : behind ? new Pen(Brush("Bad"), 1.5) : new Pen(Brush(red ? "CardBad" : "FieldLine"), 1, label.IsHub ? new DashStyle([4, 3], 0) : null);
        g.DrawRectangle(Brush(red ? "CardBad" : target ? "Selected" : "Field"), frame, new RoundedRect(r, 10));

        var branch = _map!.Network.IsBranch(n.Node);
        var plate = new Rect(r.X + 10, r.Y + 11, 36, 36);
        if (!red) g.DrawRectangle(Brush(branch ? "Accent" : "Selected"), null, new RoundedRect(plate, 9));
        if (Icon(label.Kind) is { } icon)
            using (g.PushTransform(Matrix.CreateTranslation(plate.X + 7, plate.Y + 7) is var m ? Matrix.CreateScale(22 / 24.0, 22 / 24.0) * m : default))
                g.DrawGeometry(null, new Pen(red ? Brush("OnCard") : branch ? Brush("OnAccent") : Brush("Text"), 1.75, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), icon);

        var status = new Point(plate.Right - 1, plate.Bottom - 1);
        if (label.State == MapState.Online) g.DrawEllipse(Brush("Good"), new Pen(Brush("Field"), 2), status, 5.5, 5.5);
        else if (label.State is MapState.Offline or MapState.Ignored)
        {
            var pen = new Pen(red ? Brush("OnCard") : label.State == MapState.Ignored ? Brush("Text2") : Brush("Bad"), 2.2, lineCap: PenLineCap.Round);
            if (!red) g.DrawEllipse(Brush("Field"), null, status, 7, 7);
            g.DrawLine(pen, status + new Vector(-4, -4), status + new Vector(4, 4));
            g.DrawLine(pen, status + new Vector(4, -4), status + new Vector(-4, 4));
        }

        var left = plate.Right + 10;
        var width = r.Right - 10 - left;
        var title = Text(label.Title, details ? 14 : 18, text, true, width);
        if (!details) { g.DrawText(title, new Point(left, r.Center.Y - title.Height / 2)); }
        else
        {
            g.DrawText(title, new Point(left, r.Y + 9));
            var second = label.Port.Length > 0 ? $"{L.F("Map.Port", label.Port)} · {label.Line}" : label.Line;
            g.DrawText(Text(second, 12, soft, false, width), new Point(left, r.Y + 31));
        }

        if (!HasKnob(n)) return;
        var knob = KnobOf(n);
        if (n.Hidden > 0)
        {
            var count = Text($"+{n.Hidden}", 11, Brush("OnAccent"), true, 60);
            var pill = new Rect(knob.X - count.Width / 2 - 8, knob.Y - KnobSize, count.Width + 16, 2 * KnobSize);
            g.DrawRectangle(Brush("Accent"), null, new RoundedRect(pill, KnobSize));
            g.DrawText(count, new Point(knob.X - count.Width / 2, knob.Y - count.Height / 2));
            return;
        }
        g.DrawEllipse(Brush("Field"), new Pen(Brush("FieldLine"), 1), knob, KnobSize - 1, KnobSize - 1);
        g.DrawLine(new Pen(Brush("Text"), 1.75, lineCap: PenLineCap.Round), knob - new Vector(4, 0), knob + new Vector(4, 0));
    }

    private Geometry? Icon(DeviceKind kind)
    {
        var key = kind switch { DeviceKind.Dvr => "Recorder", _ => kind.ToString() };
        return this.TryFindResource($"Kind.{key}.Icon", out var g) ? g as Geometry : null;
    }

    /// <summary>The whole map as a PNG picture.</summary>
    public void Save(Stream stream)
    {
        if (_map is null) return;
        var l = _map.Layout;
        var scale = Math.Min(1.5, 8000 / Math.Max(l.TotalWidth + 2 * Space, l.TotalHeight + 2 * Space));
        using var bitmap = new RenderTargetBitmap(new PixelSize((int)((l.TotalWidth + 2 * Space) * scale), (int)((l.TotalHeight + 2 * Space) * scale)));
        using (var g = bitmap.CreateDrawingContext())
        {
            g.FillRectangle(Brush("Bg"), new Rect(bitmap.Size));
            using (g.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(Space * scale, Space * scale)))
                Draw(g, new Rect(-Space, -Space, l.TotalWidth + 2 * Space, l.TotalHeight + 2 * Space), true, false);
        }
        bitmap.Save(stream, new PngBitmapEncoderOptions());
    }
}
