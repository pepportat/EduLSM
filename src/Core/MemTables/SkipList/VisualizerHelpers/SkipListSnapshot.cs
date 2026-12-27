using Core.MemTables.VisualizerHelpers;

namespace Core.MemTables.SkipList.VisualizerHelpers;

/// <param name="Nodes">The nodes in key order</param>
/// <param name="Levels">The keys linked on each level, bottom level first</param>
public record SkipListSnapshot(IReadOnlyList<SkipListTower> Nodes, IReadOnlyList<IReadOnlyList<int>> Levels) : MemTableSnapshot;
