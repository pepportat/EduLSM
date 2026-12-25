using Core.Common;
using Core.Compaction;
using Core.SSTables.Structure;

namespace Core.Tests;

public class CompactionTests
{
    private static SsTable Table(int tier, string name) => new() { FileName = $"t{tier}_{name}" };

    [Fact]
    public void Plan_takes_the_three_oldest_tables()
    {
        var plan = new TieredStrategy().Plan([Table(1, "d"), Table(1, "c"), Table(1, "b"), Table(1, "a")]);

        Assert.Equal(["t1_c", "t1_b", "t1_a"], plan!.Inputs.Select(t => t.FileName));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void Tombstones_stay_while_a_deeper_tier_exists(int oldestTier, bool expected)
    {
        var plan = new TieredStrategy().Plan([Table(1, "c"), Table(1, "b"), Table(1, "a"), Table(oldestTier, "0")]);

        Assert.Equal(expected, plan!.KeepTombstones);
    }

    [Fact]
    public void Nothing_to_do_below_three_tables() =>
        Assert.Null(new TieredStrategy().Plan([Table(1, "b"), Table(1, "a"), Table(2, "0")]));

    [Fact]
    public void Newest_run_wins_and_tombstones_follow_the_plan()
    {
        Kvp[] newest = [new(1, "", true), new(2, "new", false)];
        Kvp[] oldest = [new(1, "old", false), new(2, "old", false), new(3, "old", false)];

        var dropped = Merger.Merge([newest, oldest], keepTombstones: false);
        var kept = Merger.Merge([newest, oldest], keepTombstones: true);

        Assert.Equal([(2, "new", 0), (3, "old", 1)], dropped.Select(m => (m.Entry.Key, m.Entry.Value, m.Run)));
        Assert.Equal([1, 2, 3], kept.Select(m => m.Entry.Key));
    }
}
