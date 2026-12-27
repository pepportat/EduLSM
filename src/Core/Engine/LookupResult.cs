using Core.Common;
using Core.SSTables;

namespace Core.Engine;

/// <param name="Key">The key that was searched</param>
/// <param name="InMemTable">The memtable's entry for the key, or null when it has none</param>
/// <param name="Probes">What the search found in each SSTable, newest first</param>
public record LookupResult(int Key, Kvp? InMemTable, List<SearchResult> Probes)
{
    /// <summary>The SSTable with the current entry, or null when the memtable has it or nothing does</summary>
    public SearchResult? FoundIn => InMemTable is null ? Probes.FirstOrDefault(p => p.KeyValuePair is not null) : null;

    /// <summary>The current entry, which can be a tombstone, or null when the key is nowhere</summary>
    public Kvp? Newest => InMemTable ?? FoundIn?.KeyValuePair;

    /// <summary>The current value, or null when the key is missing or deleted</summary>
    public string? Value => Newest is { IsTombStoned: false } entry ? entry.Value : null;
}
