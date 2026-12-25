namespace Core.MemTables.RedBlackTree.VisualizerHelpers;

public record TreeNode(int Key, string Value, NodeColor Color, bool IsTombstone, int? ParentKey, int Depth);
