using Core.Common;

namespace Core.MemTables;

public interface IMemTable
{
    int Count { get; }
    void Add(int key, string value);
    void Remove(int key);

    /// <summary>
    /// Returns the entry, which may be a tombstone, or null when the memtable has never seen the key
    /// </summary>
    Kvp? Get(int key);

    IEnumerable<Kvp> GetSorted();
    void Clear();
}
