using Core.Compaction;
using Core.Engine;
using Core.MemTables.RedBlackTree;

namespace Core.Tests;

public class EngineTests
{
    private static LsmEngine Open(TempFolder folder) => new(folder.Path, memTableLimit: 10, new RedBlackTree(), new TieredStrategy());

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

                if (random.Next(5) == 0)
                {
                    engine = Open(folder); // restart
                }
            }

            var probe = random.Next(65);
            Assert.Equal(expected.GetValueOrDefault(probe), engine.Get(probe).Value);
        }
    }

    [Fact]
    public void Merge_with_no_keys_left_writes_no_file()
    {
        using var folder = new TempFolder();
        var engine = Open(folder);

        for (var i = 0; i < 3; i++)
        {
            engine.Delete(5);
            engine.Flush();
        }

        var result = engine.Compact(engine.PendingCompaction!);

        Assert.Null(result.OutputFileName);
        Assert.Empty(engine.Tables);
        Assert.Empty(Directory.GetFiles(folder.Path));
    }
}
