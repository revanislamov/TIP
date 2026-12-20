namespace Tip.Core.Topology;

/// <param name="Line">Points of the cable to the parent, in the order x, y, x, y. Empty without a parent.</param>
public sealed record PlacedNode(MapNode Node, double X, double Y, int Hidden, double[] Line);

/// <summary>
/// Places the nodes. Switches are beside each other under their parent; devices at the end of a cable are in columns,
/// so a switch with 48 devices does not become 48 tiles wide. Lines never cross a tile.
/// </summary>
public sealed class MapLayout
{
    public const double Width = 196, Height = 58, GapX = 28, GapY = 12, Drop = 52;
    private const int LooseColumns = 6;
    private readonly NetworkMap _map;
    private readonly IReadOnlySet<long> _collapsed;
    private readonly List<PlacedNode> _placed = [];
    private readonly Dictionary<long, double> _widths = [];

    public MapLayout(NetworkMap map, IReadOnlySet<long> collapsed)
    {
        (_map, _collapsed) = (map, collapsed);
        double x = 0;
        foreach (var r in map.Roots)
        {
            Place(r, x, 0, []);
            x += WidthOf(r) + 2 * GapX;
        }
        var loose = map.Loose.ToList();
        Bottom = _placed.Count == 0 ? 0 : _placed.Max(p => p.Y) + Height;
        LooseTop = _placed.Count == 0 ? 0 : Bottom + Drop + GapX;
        var columns = Math.Max(LooseColumns, (int)(x / (Width + GapY)));
        for (var i = 0; i < loose.Count; i++)
            _placed.Add(new PlacedNode(loose[i], i % columns * (Width + GapY), LooseTop + i / columns * (Height + GapY), 0, []));
        HasLoose = loose.Count > 0;
        TotalWidth = _placed.Count == 0 ? 0 : _placed.Max(p => p.X) + Width;
        TotalHeight = _placed.Count == 0 ? 0 : _placed.Max(p => p.Y) + Height;
    }

    public IReadOnlyList<PlacedNode> Nodes => _placed;
    public double TotalWidth { get; }
    public double TotalHeight { get; }
    /// <summary>Where the devices without a connection start.</summary>
    public double LooseTop { get; }
    public bool HasLoose { get; }
    private double Bottom { get; }

    private static int RowsFor(int leaves) => Math.Clamp((int)Math.Ceiling(Math.Sqrt(leaves * 2.0)), 4, 12);

    private (List<MapNode> Leaves, List<MapNode> Branches) Split(MapNode n)
    {
        if (_collapsed.Contains(n.Id)) return ([], []);
        var children = _map.ChildrenOf(n.Id).ToList();
        return ([.. children.Where(c => !_map.ChildrenOf(c.Id).Any())], [.. children.Where(c => _map.ChildrenOf(c.Id).Any())]);
    }

    private static int ColumnsFor(int leaves) => leaves == 0 ? 0 : (leaves + RowsFor(leaves) - 1) / RowsFor(leaves);

    private double WidthOf(MapNode n)
    {
        if (_widths.TryGetValue(n.Id, out var known)) return known;
        var (leaves, branches) = Split(n);
        var parts = ColumnsFor(leaves.Count) + branches.Count;
        var width = Math.Max(Width, ColumnsFor(leaves.Count) * Width + branches.Sum(WidthOf) + Math.Max(0, parts - 1) * GapX);
        return _widths[n.Id] = width;
    }

    private void Place(MapNode n, double left, double top, double[] line)
    {
        var (leaves, branches) = Split(n);
        var x = left + (WidthOf(n) - Width) / 2;
        _placed.Add(new PlacedNode(n, x, top, _collapsed.Contains(n.Id) ? _map.Below(n.Id).Count() : 0, line));
        var (middle, bottom, below) = (x + Width / 2, top + Height, top + Height + Drop);
        var bus = bottom + Drop / 2;
        // A single column under a parent is as wide as the parent, so it starts at the same left edge.
        var at = left;
        if (ColumnsFor(leaves.Count) + branches.Count == 1 && branches.Count == 0) at = x;
        var rows = RowsFor(leaves.Count);
        for (var i = 0; i < leaves.Count; i++)
        {
            var (cx, cy) = (at + i / rows * (Width + GapX), below + i % rows * (Height + GapY));
            var side = cx - GapX / 2;
            _placed.Add(new PlacedNode(leaves[i], cx, cy, 0, [middle, bottom, middle, bus, side, bus, side, cy + Height / 2, cx, cy + Height / 2]));
        }
        at += ColumnsFor(leaves.Count) * (Width + GapX);
        foreach (var b in branches)
        {
            var target = at + WidthOf(b) / 2;
            Place(b, at, below, [middle, bottom, middle, bus, target, bus, target, below]);
            at += WidthOf(b) + GapX;
        }
    }
}
