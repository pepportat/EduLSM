using Core.SSTables.Structure;

namespace Core.Compaction;

/// <param name="Inputs">Tables to merge, newest first</param>
public record CompactionPlan(IReadOnlyList<SsTable> Inputs, int OutputTier, bool KeepTombstones);
