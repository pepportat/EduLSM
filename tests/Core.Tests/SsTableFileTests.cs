using Core.Common;
using Core.SSTables;

namespace Core.Tests;

public class SsTableFileTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(25)]
    public void Reads_back_what_was_written(int count)
    {
        using var folder = new TempFolder();
        var entries = Enumerable.Range(0, count).Select(i => new Kvp(i * 2, $"v{i}", i % 4 == 3)).ToList();

        var written = SsTableWriter.Write(entries, folder.Path, tier: 2);
        var path = Path.Combine(folder.Path, written.FileName);
        var read = SsTableReader.Read(path);

        Assert.Equal(entries, read.KvpList);
        Assert.Equal(entries, SsTableReader.ReadEntries(path));
        Assert.Equal(written.Index.KeyOffsetPairs.Select(x => (x.Key, x.Offset)), read.Index.KeyOffsetPairs.Select(x => (x.Key, x.Offset)));
        Assert.Equal(written.Footer.BlockCount, read.Index.KeyOffsetPairs.Count);
        Assert.Equal(count, read.Footer.TotalRecordCount);
        Assert.Equal(written.FileName, Assert.Single(SsTableReader.ReadAll(folder.Path)).FileName);
    }
}
