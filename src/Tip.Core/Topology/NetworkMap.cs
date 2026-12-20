using System.Globalization;
using Tip.Core.Data;

namespace Tip.Core.Topology;

/// <param name="Id">Id of a device, or the negative id of a <see cref="Hub"/>.</param>
/// <param name="Parent">The node that the cable goes to, or 0.</param>
public sealed record MapNode(long Id, long Parent, DeviceKind Kind, string Title);

/// <summary>The cables of the network as a tree. Has no user interface code.</summary>
public sealed class NetworkMap
{
    private readonly Dictionary<long, MapNode> _nodes;
    private readonly Dictionary<long, long> _parents = [];
    private readonly ILookup<long, MapNode> _children;

    /// <summary>"Camera 2" comes before "Camera 10".</summary>
    private static StringComparer Natural => StringComparer.Create(CultureInfo.CurrentCulture, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);

    public NetworkMap(IEnumerable<MapNode> nodes)
    {
        _nodes = nodes.ToDictionary(n => n.Id);
        foreach (var n in _nodes.Values)
        {
            // A parent that does not exist, or that closes a loop, counts as none.
            if (!_nodes.ContainsKey(n.Parent) || Above(n.Parent).Contains(n.Id)) continue;
            _parents[n.Id] = n.Parent;
        }
        _children = _nodes.Values.OrderBy(n => n.Title, Natural).ToLookup(n => _parents.GetValueOrDefault(n.Id));
    }

    public static bool IsNetworkGear(DeviceKind k) => k is DeviceKind.Router or DeviceKind.Switch or DeviceKind.Firewall or DeviceKind.AccessPoint;

    public IReadOnlyCollection<MapNode> Nodes => _nodes.Values;
    public long ParentOf(long id) => _parents.GetValueOrDefault(id);
    public IEnumerable<MapNode> ChildrenOf(long id) => id == 0 ? [] : _children[id];
    /// <summary>Nodes that start a tree: they have children or are network equipment.</summary>
    public IEnumerable<MapNode> Roots => _children[0].Where(IsBranch);
    /// <summary>Devices of which nobody has told where they are connected.</summary>
    public IEnumerable<MapNode> Loose => _children[0].Where(n => !IsBranch(n));
    public bool IsBranch(MapNode n) => _children[n.Id].Any() || IsNetworkGear(n.Kind) || n.Id < 0;

    /// <summary>The node itself and everything that it is connected through.</summary>
    private IEnumerable<long> Above(long id)
    {
        for (var steps = 0; id != 0 && steps <= _nodes.Count; steps++, id = _parents.GetValueOrDefault(id)) yield return id;
    }

    /// <summary>Everything behind a node, without the node.</summary>
    public IEnumerable<long> Below(long id) => _children[id].SelectMany(c => Below(c.Id).Prepend(c.Id));

    /// <summary>False when the parent is the node itself or behind it.</summary>
    public bool CanAttach(long id, long parent) => parent == 0 || (_nodes.ContainsKey(parent) && !Above(parent).Contains(id));

    /// <summary>The highest node of an unbroken row of offline nodes, so the place where the fault probably is.</summary>
    public long CauseOf(long id, Func<long, bool> isDown)
    {
        var cause = id;
        foreach (var n in Above(id)) { if (!isDown(n)) break; cause = n; }
        return cause;
    }

    /// <summary>The nearest node through which all the given nodes are connected, or 0. It can be one of them.</summary>
    public long CommonParent(IReadOnlyCollection<long> ids)
    {
        if (ids.Count < 2) return 0;
        IEnumerable<long> shared = Above(ids.First()).ToList();
        foreach (var id in ids.Skip(1)) { var other = Above(id).ToHashSet(); shared = shared.Where(other.Contains).ToList(); }
        return shared.FirstOrDefault();
    }
}
