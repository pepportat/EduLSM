using Core.Common;
using Core.Compaction;
using Core.SSTables;

namespace Core.Tests;

public class CompactionTests
{
    [Fact]
    public void Newest_value_wins()
    {
        using var folder = new TempFolder();
        foreach (var value in new[] { "old", "middle", "new" })
        {
            Flush.FlushMemTable([new Kvp(5, value, false)], folder.Path);
        }

        SsTableCompacter.CompactFiles(folder.Path, 1);

        Assert.Equal("new", Search.SearchKey(5, folder.Path).Single().KeyValuePair!.Value);
    }

    [Fact]
    public void Delete_marker_survives_while_a_deeper_tier_exists()
    {
        using var folder = new TempFolder();
        Flush.FlushMemTable([new Kvp(5, "old", false)], folder.Path, tier: 2);
        Flush.FlushMemTable([new Kvp(5, "", true)], folder.Path);
        Flush.FlushMemTable([new Kvp(6, "x", false)], folder.Path);
        Flush.FlushMemTable([new Kvp(7, "x", false)], folder.Path);

        SsTableCompacter.CompactFiles(folder.Path, 1);

        Assert.True(Search.SearchKey(5, folder.Path).First().KeyValuePair!.IsTombStoned);
    }
}
