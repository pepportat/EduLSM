using Core.SSTables.Structure;

namespace Core.Compaction;

/// <summary>
/// Merges a tier into the next one as soon as it holds three tables
/// </summary>
public sealed class TieredStrategy : ICompactionStrategy
{
    private const int TablesPerMerge = 3;
    private const int DeepestTier = 3;

    public CompactionPlan? Plan(IReadOnlyList<SsTable> tables)
    {
        for (var tier = 1; tier < DeepestTier; tier++)
        {
            // The oldest three. Newer tables stay behind, so a tier never holds older data than the one below it.
            var inputs = tables.Where(t => t.Tier == tier).TakeLast(TablesPerMerge).ToList();
            if (inputs.Count < TablesPerMerge)
            {
                continue;
            }

            // A tombstone can go only when no deeper tier could still hold an older value for its key
            var keepTombstones = tables.Any(t => t.Tier > tier);
            return new CompactionPlan(inputs, tier + 1, keepTombstones);
        }

        return null;
    }
}
