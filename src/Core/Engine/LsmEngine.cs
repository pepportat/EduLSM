using Core.Common;
using Core.Compaction;
using Core.MemTables;
using Core.MemTables.RedBlackTree.VisualizerHelpers;
using Core.SSTables;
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

    public LsmEngine(string dataPath, int memTableLimit, IMemTable memTable)
    {
        _dataPath = dataPath;
        _memTable = memTable;
        MemTableLimit = memTableLimit;

        Directory.CreateDirectory(dataPath);
        Refresh();
    }

    public int MemTableLimit { get; }
    public int MemTableCount => _memTable.Count;
    public bool MemTableFull => _memTable.Count >= MemTableLimit;

    /// <summary>Live SSTables in search order, newest data first</summary>
    public IReadOnlyList<SsTable> Tables { get; private set; } = [];

    /// <summary>The next tier to compact, or null when there is nothing to do</summary>
    public int? PendingCompaction { get; private set; }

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

    public CompactionResult Compact(int tier)
    {
        // The three oldest, the same ones the compacter picks. Their files are gone afterwards, so keep them for the UI.
        var inputs = Tables.Where(t => t.Tier == tier).TakeLast(3).ToList();
        var (output, keySources) = SsTableCompacter.CompactFiles(_dataPath, tier);

        Refresh();
        return new CompactionResult(inputs, output.FileName, keySources);
    }

    private void Refresh()
    {
        Tables = ReadAllSsTables.ReadAllTables(_dataPath);
        PendingCompaction = TierMonitor.NeedsCompaction(_dataPath).Cast<int?>().FirstOrDefault();
    }

    private void ThrowIfFull()
    {
        if (MemTableFull)
        {
            throw new InvalidOperationException("The memtable is full. Flush it first.");
        }
    }
}
