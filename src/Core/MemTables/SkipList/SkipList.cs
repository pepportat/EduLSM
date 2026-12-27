using Core.Common;
using Core.MemTables.SkipList.VisualizerHelpers;
using Core.MemTables.VisualizerHelpers;

namespace Core.MemTables.SkipList;

/// <summary>
/// Sorted linked lists stacked on top of each other. Level 0 has every key, and each level above
/// has about half the keys of the one below, so a search skips ahead on top and gets exact at the bottom.
/// </summary>
public class SkipList : IMemTable
{
    /// <summary>
    /// Enough for about 2^5 keys, more than the memtable holds
    /// </summary>
    public const int MaxHeight = 5;

    private readonly IMemTableTrace? _trace;
    private readonly Random _random;
    private readonly SkipListNode _head = new(-1, "", false, MaxHeight);

    // Levels in use. The head has all of them from the start.
    private int _height = 1;

    public int Count { get; private set; }

    /// <param name="trace">Told about every step, or null when nobody is watching</param>
    /// <param name="random">Flips the coins that decide how tall a node is</param>
    public SkipList(IMemTableTrace? trace = null, Random? random = null)
    {
        _trace = trace;
        _random = random ?? new Random();
    }

    public void Add(int key, string value)
    {
        _trace?.OnStep(new MemTableStep(StepKind.InsertStart, $"Begin insert for [{key}]", null, Snapshot()));

        AddInternal(key, value);
    }

    public void Remove(int key)
    {
        _trace?.OnStep(new MemTableStep(StepKind.DeleteStart, $"Begin remove for [{key}]", null, Snapshot()));

        var node = FindNode(key);

        //key not found
        if (node is null)
        {
            _trace?.OnStep(new MemTableStep(StepKind.DeleteNotFound, $"[{key}] not in the memtable", null, Snapshot()));
            _trace?.OnStep(new MemTableStep(StepKind.InsertStart, $"Begin insert for [{key}]", null, Snapshot()));
            AddInternal(key, "", true);
            return;
        }

        //already deleted
        if (node.IsTombstone)
        {
            _trace?.OnStep(new MemTableStep(StepKind.DeleteAlreadyTombstoned, $"[{key}] already tombstoned", key, Snapshot()));
            return;
        }

        //mark as tombstone
        node.IsTombstone = true;
        node.Value = "";
        _trace?.OnStep(new MemTableStep(StepKind.DeleteTombstone, $"Mark [{key}] as tombstone", key, Snapshot()));
    }

    public Kvp? Get(int key)
    {
        _trace?.OnStep(new MemTableStep(StepKind.SearchStart, $"Begin search for [{key}]", null, Snapshot()));

        var node = FindNode(key);

        if (node is null)
        {
            _trace?.OnStep(new MemTableStep(StepKind.SearchMiss, $"[{key}] not in the memtable", null, Snapshot()));
            return null;
        }

        var found = node.IsTombstone ? "found as tombstone" : "found";
        _trace?.OnStep(new MemTableStep(StepKind.SearchHit, $"[{key}] {found} - value: {node.Value}", key, Snapshot()));
        return ToKvp(node);
    }

    public IEnumerable<Kvp> GetSorted() => NodesOn(level: 0).Select(ToKvp).ToList();

    public void Clear()
    {
        Array.Clear(_head.Next);
        _height = 1;
        Count = 0;
    }

    private static Kvp ToKvp(SkipListNode node) => new(node.Key, node.Value, node.IsTombstone);

    private void AddInternal(int key, string value, bool tombstone = false)
    {
        var previous = FindPrevious(key, StepKind.InsertTraverse);

        if (previous[0].Next[0] is { } existing && existing.Key == key)
        {
            var description = existing.IsTombstone ? "tombstone cleared" : "updated in place";
            existing.IsTombstone = tombstone;
            existing.Value = value;
            _trace?.OnStep(new MemTableStep(StepKind.InsertDuplicateUpdate, $"[{key}] {description}", key, Snapshot()));
            return;
        }

        var node = new SkipListNode(key, value, tombstone, ChooseHeight());
        _trace?.OnStep(new MemTableStep(StepKind.ChooseHeight, $"Flip coins: [{key}] gets height {node.Height}", null, Snapshot()));

        _height = Math.Max(_height, node.Height);

        // The new node points ahead on every level before anything points to it
        for (var level = 0; level < node.Height; level++)
        {
            node.Next[level] = previous[level].Next[level];
        }

        for (var level = 0; level < node.Height; level++)
        {
            previous[level].Next[level] = node;
            _trace?.OnStep(new MemTableStep(StepKind.InsertAttach, $"L{level}: link {NameOf(previous[level])} to [{key}]", key, Snapshot(), level));
        }

        Count++;
    }

    /// <summary>
    /// Every coin that lands on heads makes the node one level taller
    /// </summary>
    private int ChooseHeight()
    {
        var height = 1;
        while (height < MaxHeight && _random.Next(2) == 0)
        {
            height++;
        }

        return height;
    }

    private SkipListNode? FindNode(int key)
    {
        var candidate = FindPrevious(key, StepKind.SearchCompare)[0].Next[0];
        return candidate?.Key == key ? candidate : null;
    }

    /// <summary>
    /// Finds the last node before the key on each level, which is where a new node gets linked
    /// </summary>
    private SkipListNode[] FindPrevious(int key, StepKind stepKind)
    {
        var previous = new SkipListNode[MaxHeight];
        Array.Fill(previous, _head);

        var node = _head;
        for (var level = _height - 1; level >= 0; level--)
        {
            while (node.Next[level] is { } next && next.Key < key)
            {
                node = next;
                _trace?.OnStep(new MemTableStep(stepKind, $"L{level}: {key} > {next.Key} -> Go right", next.Key, Snapshot(), level));
            }

            previous[level] = node;
            _trace?.OnStep(new MemTableStep(stepKind, $"L{level}: {DescribeStop(key, node.Next[level])} -> {(level > 0 ? "Go down" : "Stop")}",
                node == _head ? null : node.Key, Snapshot(), level));
        }

        return previous;
    }

    private static string DescribeStop(int key, SkipListNode? next)
    {
        if (next is null)
        {
            return "end of level";
        }

        return next.Key == key ? $"next is {key}" : $"{key} < {next.Key}";
    }

    private string NameOf(SkipListNode node) => node == _head ? "head" : $"[{node.Key}]";

    private IEnumerable<SkipListNode> NodesOn(int level)
    {
        for (var node = _head.Next[level]; node is not null; node = node.Next[level])
        {
            yield return node;
        }
    }

    private SkipListSnapshot Snapshot()
    {
        var nodes = NodesOn(level: 0).Select(n => new SkipListTower(n.Key, n.Value, n.IsTombstone, n.Height)).ToList();
        var levels = Enumerable.Range(0, _height).Select(level => NodesOn(level).Select(n => n.Key).ToList()).ToList();

        return new SkipListSnapshot(nodes, levels);
    }
}
