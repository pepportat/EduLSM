using System.Numerics;
using Core.MemTables.RedBlackTree.VisualizerHelpers;

namespace Main.Helpers;

public static class TreeLayout
{
    private const float SiblingDistance = 30f;
    private const float LevelDistance = 80f;

    /// <summary>
    /// Places each node by its order and depth, with the root at x = 0
    /// </summary>
    /// <param name="nodes">Nodes in key order, so a node's index is its column</param>
    public static Dictionary<int, NodeSnapshot> Place(IReadOnlyList<TreeNode> nodes)
    {
        var rootColumn = nodes.TakeWhile(n => n.ParentKey is not null).Count();

        return nodes.Select((n, column) => new NodeSnapshot(
                n.Key, n.Value, n.Color,
                new Vector2((column - rootColumn) * SiblingDistance, (n.Depth + 1) * LevelDistance),
                n.IsTombstone, n.ParentKey))
            .ToDictionary(n => n.Key);
    }
}
