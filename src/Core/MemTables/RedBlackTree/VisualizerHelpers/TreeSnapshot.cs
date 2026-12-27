using Core.MemTables.VisualizerHelpers;

namespace Core.MemTables.RedBlackTree.VisualizerHelpers;

/// <param name="Nodes">The nodes in key order</param>
public record TreeSnapshot(IReadOnlyList<TreeNode> Nodes) : MemTableSnapshot;
