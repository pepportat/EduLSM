using Core.Compaction;
using Core.Engine;
using Core.MemTables;
using Core.MemTables.RedBlackTree;
using Core.MemTables.SkipList;
using Core.Wal;

namespace Core.Tests;

public class EngineTests
{
    private static LsmEngine Open(TempFolder folder, int memTableLimit = 10, IMemTable? memTable = null) =>
        new(folder.Path, memTableLimit, memTable ?? new RedBlackTree(), new TieredStrategy());

    /// <summary>
    /// Random writes, deletes, flushes, compactions and restarts must never change what a lookup returns
    /// </summary>
    [Theory]
    [InlineData(1, 0.35)]
    [InlineData(2, 0.35)]
    [InlineData(3, 0.9)]
    [InlineData(4, 0.9)]
    public void Behaves_like_a_dictionary(int seed, double deleteShare)
    {
        using var folder = new TempFolder();
        var random = new Random(seed);
        var expected = new Dictionary<int, string>();
        var engine = Open(folder);

        for (var i = 0; i < 1500; i++)
        {
            var key = random.Next(60);
            if (random.NextDouble() < deleteShare)
            {
                engine.Delete(key);
                expected.Remove(key);
            }
            else
            {
                engine.Put(key, $"v{i}");
                expected[key] = $"v{i}";
            }

            if (engine.MemTableFull)
            {
                engine.Flush();

                while (engine.PendingCompaction is { } pending)
                {
                    engine.Compact(pending);
                }
            }

            if (random.Next(20) == 0) // restart, usually with unflushed keys
            {
                engine.Dispose();
                engine = Open(folder);
            }

            var probe = random.Next(65);
            Assert.Equal(expected.GetValueOrDefault(probe), engine.Get(probe).Value);
        }

        engine.Dispose();
    }

    [Fact]
    public void Merge_with_no_keys_left_writes_no_file()
    {
        using var folder = new TempFolder();
        using var engine = Open(folder);

        for (var i = 0; i < 3; i++)
        {
            engine.Delete(5);
            engine.Flush();
        }

        var result = engine.Compact(engine.PendingCompaction!);

        Assert.Null(result.OutputFileName);
        Assert.Empty(engine.Tables);
        Assert.Equal([WriteAheadLog.FileName], Directory.GetFiles(folder.Path).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Unflushed_keys_survive_a_restart(bool useSkipList)
    {
        IMemTable NewMemTable() => useSkipList ? new SkipList() : new RedBlackTree();
        using var folder = new TempFolder();

        using (var engine = Open(folder, memTable: NewMemTable()))
        {
            engine.Put(1, "old");
            engine.Put(2, "b");
            engine.Put(1, "new");
            engine.Delete(2);
            engine.Delete(3);
        }

        using var reopened = Open(folder, memTable: NewMemTable());

        Assert.Equal(3, reopened.MemTableCount);
        Assert.Equal("new", reopened.Get(1).Value);
        Assert.Null(reopened.Get(2).Value);
    }

    [Fact]
    public void A_flush_empties_the_log()
    {
        using var folder = new TempFolder();

        using (var engine = Open(folder))
        {
            engine.Put(1, "a");
            engine.Flush();
        }

        using var reopened = Open(folder);

        Assert.Equal(0, reopened.MemTableCount);
        Assert.Equal("a", reopened.Get(1).Value);
    }

    /// <summary>
    /// A crash between writing the SSTable and emptying the log leaves the keys in both
    /// </summary>
    [Fact]
    public void A_crash_in_the_middle_of_a_flush_changes_nothing()
    {
        using var folder = new TempFolder();
        var logPath = Path.Combine(folder.Path, WriteAheadLog.FileName);

        using (var engine = Open(folder))
        {
            engine.Put(1, "a");
            engine.Put(2, "b");
            engine.Flush();
            engine.Put(1, "new");
            engine.Delete(2);
        }

        var log = File.ReadAllBytes(logPath);
        using (var engine = Open(folder)) engine.Flush();
        File.WriteAllBytes(logPath, log);

        using var reopened = Open(folder);

        Assert.Equal(2, reopened.MemTableCount);
        Assert.Equal("new", reopened.Get(1).Value);
        Assert.Null(reopened.Get(2).Value);

        reopened.Flush();
        Assert.Equal("new", reopened.Get(1).Value);
        Assert.Null(reopened.Get(2).Value);
    }

    [Fact]
    public void Opens_with_more_keys_than_a_lowered_limit()
    {
        using var folder = new TempFolder();

        using (var engine = Open(folder, memTableLimit: 5))
        {
            for (var key = 0; key < 5; key++) engine.Put(key, "a");
        }

        using var reopened = Open(folder, memTableLimit: 3);

        Assert.Equal(5, reopened.MemTableCount);
        Assert.Throws<InvalidOperationException>(() => reopened.Put(9, "a"));
        reopened.Flush();
        reopened.Put(9, "a");
    }

    [Fact]
    public void A_value_the_log_refuses_does_not_reach_the_memtable()
    {
        using var folder = new TempFolder();
        using var engine = Open(folder);

        Assert.Throws<ArgumentException>(() => engine.Put(1, new string('a', WalRecord.MaxValueLength + 1)));

        Assert.Equal(0, engine.MemTableCount);
    }

    [Fact]
    public void A_lookup_says_where_the_key_was_found()
    {
        using var folder = new TempFolder();
        using var engine = Open(folder);

        engine.Put(1, "old");
        engine.Put(2, "b");
        engine.Put(3, "c");
        engine.Flush();
        engine.Put(1, "new");
        engine.Delete(2);
        engine.Flush();
        engine.Put(3, "newest");

        var inNewestTable = engine.Get(1);
        Assert.Null(inNewestTable.InMemTable);
        Assert.Same(inNewestTable.Probes[0], inNewestTable.FoundIn);
        Assert.Equal("old", inNewestTable.Probes[1].KeyValuePair?.Value);
        Assert.Equal("new", inNewestTable.Value);

        var deleted = engine.Get(2);
        Assert.Same(deleted.Probes[0], deleted.FoundIn);
        Assert.True(deleted.Newest?.IsTombStoned);
        Assert.Null(deleted.Value);

        var inMemTable = engine.Get(3);
        Assert.Null(inMemTable.FoundIn);
        Assert.Equal("newest", inMemTable.InMemTable?.Value);
        Assert.Equal("newest", inMemTable.Value);

        var missing = engine.Get(4);
        Assert.Null(missing.FoundIn);
        Assert.Null(missing.Newest);
    }
}
