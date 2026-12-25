using Core.Common;
using Core.Compaction;
using Core.MemTables;
using Core.MemTables.RedBlackTree.VisualizerHelpers;
using Core.SSTables;
using Core.SSTables.IoHelpers;
using Core.SSTables.Structure;
using Core.SSTables.VisualizerHelpers;

namespace Core.Engine;

/// <summary>
/// The database: owns the memtable, the list of live SSTables and the order of operations
/// </summary>
public sealed class LsmEngine
{
    private readonly string _dataPath;
    private readonly IMemTable _memTable;
    private readonly ICompactionStrategy _strategy;

    public LsmEngine(string dataPath, int memTableLimit, IMemTable memTable, ICompactionStrategy strategy)
    {
        _dataPath = dataPath;
        _memTable = memTable;
        _strategy = strategy;
        MemTableLimit = memTableLimit;

        Directory.CreateDirectory(dataPath);
        Refresh();
    }

    public int MemTableLimit { get; }
    public int MemTableCount => _memTable.Count;
    public bool MemTableFull => _memTable.Count >= MemTableLimit;

    /// <summary>Live SSTables in search order, newest data first</summary>
    public IReadOnlyList<SsTable> Tables { get; private set; } = [];

    /// <summary>The next merge, or null when there is nothing to do</summary>
    public CompactionPlan? PendingCompaction { get; private set; }

    public List<MemTableStep> Put(int key, string value)
    {
        ThrowIfFull();
        return _memTable.Add(key, value).steps;
    }

    public List<MemTableStep> Delete(int key)
    {
        ThrowIfFull();
        return _memTable.Remove(key).steps;
    }

    public LookupResult Get(int key)
    {
        var (entry, steps) = _memTable.Get(key);
        var probes = Search.SearchKey(key, _dataPath).ToList();

        // The memtable is newer than any file, and the files are searched newest first
        var newest = entry ?? probes.Select(p => p.KeyValuePair).FirstOrDefault(kvp => kvp is not null);
        var value = newest is null || newest.IsTombStoned ? null : newest.Value;

        return new LookupResult(value, probes, steps);
    }

    public SsTable Flush()
    {
        if (_memTable.Count == 0)
        {
            throw new InvalidOperationException("The memtable is empty.");
        }

        var table = SSTables.Flush.FlushMemTable(_memTable.GetSorted(), _dataPath);
        _memTable.Clear();
        Refresh();
        return table;
    }

    public CompactionResult Compact(CompactionPlan plan)
    {
        var runs = plan.Inputs.Select(t => DataBlockIterator.ReadEntries(PathOf(t))).ToList();
        var merged = Merger.Merge(runs, plan.KeepTombstones);

        // Write first, delete after: a crash in between leaves extra files, never missing data
        var output = merged.Count == 0
            ? null
            : SSTables.Flush.FlushMemTable(merged.Select(m => m.Entry), _dataPath, tier: plan.OutputTier);

        // Oldest first, so a crash halfway never leaves an old value without the newer one that hides it
        foreach (var input in plan.Inputs.Reverse())
        {
            File.Delete(PathOf(input));
        }

        Refresh();
        var keySources = merged.ToDictionary(m => m.Entry.Key, m => plan.Inputs[m.Run].FileName);
        return new CompactionResult(plan.Inputs, output?.FileName, keySources);
    }

    private string PathOf(SsTable table) => Path.Combine(_dataPath, table.FileName);

    private void Refresh()
    {
        Tables = ReadAllSsTables.ReadAllTables(_dataPath);
        PendingCompaction = _strategy.Plan(Tables);
    }

    private void ThrowIfFull()
    {
        if (MemTableFull)
        {
            throw new InvalidOperationException("The memtable is full. Flush it first.");
        }
    }
}
