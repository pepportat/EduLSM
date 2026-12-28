using Core.SSTables.IoHelpers;

namespace Core.Tests;

public class BloomFilterTests
{
    [Fact]
    public void Key_zero_uses_more_than_one_bit()
    {
        var filter = BloomFilterBuilder.Create([0], expectedItems: 10);

        Assert.True(filter.MightContain(0));
        Assert.Equal(filter.HashCount, BloomFilterHashing.GetPositions(0, filter.HashCount, filter.Size).Distinct().Count());
    }
}
