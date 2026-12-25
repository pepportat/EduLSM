using Core.Common;
using Core.SSTables.IoHelpers;
using Core.SSTables.IoOperations;
using Core.SSTables.Structure;

namespace Core.SSTables;

public static class SsTableWriter
{
    /// <summary>
    /// Writes sorted entries to a new SSTable file
    /// </summary>
    /// <param name="entries">Entries sorted by key</param>
    /// <param name="directoryPath">Directory Path</param>
    /// <param name="falsePositiveRate">FalsePositivity rate of the bloom filter</param>
    /// <param name="tier">Specifies which tier the SsTable belongs in</param>
    public static SsTable Write(IEnumerable<Kvp> entries, string directoryPath, int tier, double falsePositiveRate = 0.01)
    {
        var entryList = entries.ToList();
        var keys = entryList.Select(x => x.Key);

        var bloomFilter = BloomFilterBuilder.Create(keys, entryList.Count, falsePositiveRate);
        var tableMetaData = new MetaData();
        tableMetaData.TotalRecordCount = entryList.Count;
        tableMetaData.BlockCount = (entryList.Count + MetaData.EntriesPerBlock - 1) / MetaData.EntriesPerBlock;

        var filename = SsTableFiles.NextPath(directoryPath, tier);
        var temporaryName = filename + ".tmp";
        List<SparseIndexEntries> sparseIndex;

        using (var stream = File.Open(temporaryName, FileMode.Create))
        using (var writer = new BinaryWriter(stream))
        {
            tableMetaData.DataBlockOffset = writer.BaseStream.Position;
            sparseIndex = FileWriter.WriteDataBlock(writer, entryList).ToList();

            tableMetaData.SparseIndexOffset = writer.BaseStream.Position;
            FileWriter.WriteSparseIndex(writer, sparseIndex);

            tableMetaData.BloomFilterOffset = writer.BaseStream.Position;
            FileWriter.WriteBloomFilter(writer, bloomFilter);

            FileWriter.WriteFooter(writer, tableMetaData);
        }

        // The file gets its real name only once it is complete. Move throws if the name is taken.
        File.Move(temporaryName, filename);

        return new SsTable
        {
            FileName = Path.GetFileName(filename),
            KvpList = entryList,
            Index = new SparseIndex(sparseIndex),
            BloomFilter = bloomFilter,
            Footer = tableMetaData
        };
    }
}