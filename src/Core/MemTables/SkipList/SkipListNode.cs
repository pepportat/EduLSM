namespace Core.MemTables.SkipList;

public class SkipListNode(int key, string value, bool isTombstone, int height)
{
    public int Key { get; } = key;
    public string Value { get; set; } = value;
    public bool IsTombstone { get; set; } = isTombstone;

    /// <summary>
    /// The next node on each level this node is part of, null at the end of a level
    /// </summary>
    public SkipListNode?[] Next { get; } = new SkipListNode?[height];

    public int Height => Next.Length;
}
