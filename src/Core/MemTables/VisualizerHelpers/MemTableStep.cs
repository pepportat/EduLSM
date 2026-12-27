namespace Core.MemTables.VisualizerHelpers;

/// <param name="Kind">What happened</param>
/// <param name="Description">What happened, in words</param>
/// <param name="Key">The node the step is about, or null when there is none</param>
/// <param name="Snapshot">The memtable right after the step</param>
/// <param name="Level">The skip list level the step is on. With no key, the step is at the head of that level</param>
public record MemTableStep(StepKind Kind, string Description, int? Key, MemTableSnapshot Snapshot, int? Level = null);
