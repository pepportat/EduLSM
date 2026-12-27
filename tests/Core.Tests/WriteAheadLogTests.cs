using Core.Common;
using Core.Wal;

namespace Core.Tests;

public class WriteAheadLogTests
{
    private const int HeaderLength = 8;

    // The same key twice, a delete, an empty value and one with characters that take more than one byte
    private static readonly Kvp[] Entries =
    [
        new(5, "apple", false), new(-7, "", false), new(5, "", true), new(5, "ვაშლი", false)
    ];

    private static string PathOf(TempFolder folder) => Path.Combine(folder.Path, WriteAheadLog.FileName);

    /// <summary>
    /// Writes the entries and returns the bytes of the file
    /// </summary>
    private static byte[] WriteLog(TempFolder folder)
    {
        using (var log = new WriteAheadLog(folder.Path))
        {
            foreach (var entry in Entries) log.Append(entry);
            Assert.Equal(Entries, log.Records);
        }

        return File.ReadAllBytes(PathOf(folder));
    }

    [Fact]
    public void Reads_back_what_was_written()
    {
        using var folder = new TempFolder();
        WriteLog(folder);

        using (var log = new WriteAheadLog(folder.Path))
        {
            Assert.Equal(Entries, log.Records);
            Assert.False(log.DroppedUnfinishedRecord);
            log.Append(new Kvp(8, "pear", false));
        }

        using var reopened = new WriteAheadLog(folder.Path);
        Assert.Equal([.. Entries, new Kvp(8, "pear", false)], reopened.Records);
    }

    [Fact]
    public void Is_empty_after_a_clear()
    {
        using var folder = new TempFolder();
        WriteLog(folder);

        using (var log = new WriteAheadLog(folder.Path))
        {
            log.Clear();
            Assert.Empty(log.Records);
            log.Append(new Kvp(8, "pear", false));
        }

        using var reopened = new WriteAheadLog(folder.Path);
        Assert.Equal([new Kvp(8, "pear", false)], reopened.Records);
    }

    /// <summary>
    /// Wherever a crash cuts the file, the records before the cut survive and new ones can be added
    /// </summary>
    [Fact]
    public void Drops_only_the_unfinished_record()
    {
        using var folder = new TempFolder();
        var bytes = WriteLog(folder);
        var ends = new List<int> { HeaderLength };
        foreach (var entry in Entries) ends.Add(ends.Last() + WalRecord.Encode(entry).Length);
        Assert.Equal(bytes.Length, ends.Last());

        for (var cut = 0; cut < bytes.Length; cut++)
        {
            File.WriteAllBytes(PathOf(folder), bytes[..cut]);
            var expected = Entries.Take(ends.Count(end => end <= cut) - 1).ToList();

            using (var log = new WriteAheadLog(folder.Path))
            {
                Assert.Equal(expected, log.Records);
                Assert.Equal(cut > HeaderLength && !ends.Contains(cut), log.DroppedUnfinishedRecord);
                log.Append(new Kvp(8, "pear", false));
            }

            using var reopened = new WriteAheadLog(folder.Path);
            Assert.Equal([.. expected, new Kvp(8, "pear", false)], reopened.Records);
        }
    }

    [Fact]
    public void Drops_zeros_left_at_the_end_by_a_power_cut()
    {
        using var folder = new TempFolder();
        File.WriteAllBytes(PathOf(folder), [.. WriteLog(folder), .. new byte[12]]);

        using var log = new WriteAheadLog(folder.Path);

        Assert.Equal(Entries, log.Records);
        Assert.True(log.DroppedUnfinishedRecord);
    }

    [Theory]
    [InlineData(0)] // the header
    [InlineData(HeaderLength)] // the type of the first record
    public void Refuses_to_open_a_file_it_cannot_read(int position)
    {
        using var folder = new TempFolder();
        var bytes = WriteLog(folder);
        bytes[position] = 0xFF;
        File.WriteAllBytes(PathOf(folder), bytes);

        Assert.Throws<InvalidDataException>(() => new WriteAheadLog(folder.Path));
        Assert.Equal(bytes, File.ReadAllBytes(PathOf(folder)));
    }

    [Fact]
    public void Refuses_a_second_copy_on_the_same_folder()
    {
        using var folder = new TempFolder();
        using var log = new WriteAheadLog(folder.Path);

        Assert.Throws<IOException>(() => new WriteAheadLog(folder.Path));
    }

    [Fact]
    public void Refuses_a_value_that_is_too_long_and_keeps_working()
    {
        using var folder = new TempFolder();
        var longest = new Kvp(1, new string('a', WalRecord.MaxValueLength), false);

        using (var log = new WriteAheadLog(folder.Path))
        {
            Assert.Throws<ArgumentException>(() => log.Append(longest with { Value = longest.Value + "a" }));
            log.Append(longest);
        }

        using var reopened = new WriteAheadLog(folder.Path);
        Assert.Equal([longest], reopened.Records);
    }
}
