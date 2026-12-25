namespace Core.MemTables.RedBlackTree.VisualizerHelpers;

public record MemTableStep(StepKind Kind, string Description, int? Key, IReadOnlyList<TreeNode> Tree);
