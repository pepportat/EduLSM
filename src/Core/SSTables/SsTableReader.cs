using Core.Common;
using Core.SSTables.IoHelpers;
using Core.SSTables.IoOperations;
using Core.SSTables.Structure;

namespace Core.SSTables;

public static class SsTableReader
{
    /// <summary>
    /// Loads every SSTable in the folder, in search order
    /// </summary>
    public static List<SsTable> ReadAll(string directoryPath) =>
        SsTableFiles.List(directoryPath).Select(f => Read(f.FullPath)).ToList();

    public static SsTable Read(string filePath)
    {
        using var reader = new BinaryReader(File.OpenRead(filePath));
        var footer = FileReader.ReadFooter(reader);

        reader.BaseStream.Position = footer.DataBlockOffset;
        var entries = FileReader.ReadDataBlock(reader, footer.SparseIndexOffset);
        var index = FileReader.ReadSparseIndex(reader, footer.BloomFilterOffset);
        var bloomFilter = FileReader.ReadBloomFilter(reader);

        return new SsTable
        {
            FileName = Path.GetFileName(filePath),
            KvpList = entries,
            Index = index,
            BloomFilter = bloomFilter,
            Footer = footer
        };
    }

    /// <summary>
    /// Streams the entries one at a time, for merging
    /// </summary>
    public static IEnumerable<Kvp> ReadEntries(string filePath)
    {
        using var iterator = new DataBlockIterator(filePath);

        while (iterator.Next(out var entry))
        {
            yield return entry!;
        }
    }
}
