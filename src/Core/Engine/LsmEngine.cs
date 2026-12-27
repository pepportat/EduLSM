using Core.Common;
using Core.Compaction;
using Core.MemTables;
using Core.SSTables;
using Core.SSTables.Structure;
using Core.Wal;

namespace Core.Engine;

/// <summary>
/// The database: owns the memtable, its log, the list of live SSTables and the order of operations
/// </summary>
public sealed class LsmEngine : IDisposable
{
    private readonly string _dataPath;
    private readonly IMemTable _memTable;
    private readonly ICompactionStrategy _strategy;
    private readonly WriteAheadLog _log;

    public LsmEngine(string dataPath, int memTableLimit, IMemTable memTable, ICompactionStrategy strategy)
    {
        _dataPath = dataPath;
        _memTable = memTable;
        _strategy = strategy;
        MemTableLimit = memTableLimit;

        Directory.CreateDirectory(dataPath);
        Refresh();

        _log = new WriteAheadLog(dataPath);
        ReplayLog();
    }

    public int MemTableLimit { get; }
    public int MemTableCount => _memTable.Count;
    public bool MemTableFull => _memTable.Count >= MemTableLimit;

    /// <summary>The writes that are in the memtable but not in an SSTable yet, oldest first</summary>
    public IReadOnlyList<Kvp> LogRecords => _log.Records;

    /// <summary>Live SSTables in search order, newest data first</summary>
    public IReadOnlyList<SsTable> Tables { get; private set; } = [];

    /// <summary>The next merge, or null when there is nothing to do</summary>
    public CompactionPlan? PendingCompaction { get; private set; }

    public void Put(int key, string value)
    {
        ThrowIfFull();
        _log.Append(new Kvp(key, value, IsTombStoned: false));
        _memTable.Add(key, value);
    }

    public void Delete(int key)
    {
        ThrowIfFull();
        _log.Append(new Kvp(key, "", IsTombStoned: true));
        _memTable.Remove(key);
    }

    public LookupResult Get(int key)
    {
        var entry = _memTable.Get(key);
        var probes = Search.SearchKey(key, _dataPath).ToList();

        // The memtable is newer than any file, and the files are searched newest first
        var newest = entry ?? probes.Select(p => p.KeyValuePair).FirstOrDefault(kvp => kvp is not null);
        var value = newest is null || newest.IsTombStoned ? null : newest.Value;

        return new LookupResult(value, probes);
    }

    public SsTable Flush()
    {
        if (_memTable.Count == 0)
        {
            throw new InvalidOperationException("The memtable is empty.");
        }

        var table = SsTableWriter.Write(_memTable.GetSorted(), _dataPath, tier: 1);
        Refresh();

        // Only now, with the new file written and read back, are the log and the memtable no longer needed.
        // A crash before this line replays keys that are also in the file, with the same values.
        _log.Clear();
        _memTable.Clear();
        return table;
    }

    public CompactionResult Compact(CompactionPlan plan)
    {
        var runs = plan.Inputs.Select(t => SsTableReader.ReadEntries(PathOf(t))).ToList();
        var merged = Merger.Merge(runs, plan.KeepTombstones);

        // Write first, delete after: a crash in between leaves extra files, never missing data
        var output = merged.Count == 0
            ? null
            : SsTableWriter.Write(merged.Select(m => m.Entry), _dataPath, tier: plan.OutputTier);

        // Oldest first, so a crash halfway never leaves an old value without the newer one that hides it
        foreach (var input in plan.Inputs.Reverse())
        {
            File.Delete(PathOf(input));
        }

        Refresh();
        var keySources = merged.ToDictionary(m => m.Entry.Key, m => plan.Inputs[m.Run].FileName);
        return new CompactionResult(plan.Inputs, output?.FileName, keySources);
    }

    /// <summary>
    /// Closes the log. Nothing is flushed, because the log already has every key of the memtable.
    /// </summary>
    public void Dispose() => _log.Dispose();

    /// <summary>
    /// Puts the memtable back as it was when the app stopped
    /// </summary>
    private void ReplayLog()
    {
        // No limit check: these writes were already accepted, maybe with a higher limit than today's
        foreach (var record in _log.Records)
        {
            if (record.IsTombStoned) _memTable.Remove(record.Key);
            else _memTable.Add(record.Key, record.Value);
        }
    }

    private string PathOf(SsTable table) => Path.Combine(_dataPath, table.FileName);

    private void Refresh()
    {
        Tables = SsTableReader.ReadAll(_dataPath);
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
