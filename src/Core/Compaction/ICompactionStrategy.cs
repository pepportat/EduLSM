using Core.SSTables.Structure;

namespace Core.Compaction;

public interface ICompactionStrategy
{
    /// <summary>Picks the next merge, or returns null when nothing needs compacting</summary>
    /// <param name="tables">Live tables in search order, newest data first</param>
    CompactionPlan? Plan(IReadOnlyList<SsTable> tables);
}
