using Core.Common;
using Core.SSTables.IoHelpers;
using Core.SSTables.IoOperations;
using Core.SSTables.Structure;

namespace Core.SSTables;

public static class Flush
{
    /// <summary>
    /// Writes the memTable to a file
    /// </summary>
    /// <param name="memTable">Memtable to be saved</param>
    /// <param name="directoryPath">Directory Path</param>
    /// <param name="falsePositiveRate">FalsePositivity rate of the bloom filter</param>
    /// <param name="tier">Specifies which tier the SsTable belongs in, default is t1</param>
    public static SsTable FlushMemTable(IEnumerable<Kvp> memTable, string directoryPath, double falsePositiveRate = 0.01, int tier = 1)
    {
        var memTableList = memTable.ToList();
        var keys = memTableList.Select(x => x.Key);

        var bloomFilter = BloomFilterBuilder.Create(keys, memTableList.Count, falsePositiveRate);
        var tableMetaData = new MetaData();
        tableMetaData.TotalRecordCount = memTableList.Count;
        tableMetaData.BlockCount = (int)Math.Ceiling(memTableList.Count / 10f);

        var filename = SsTableFiles.NextPath(directoryPath, tier);
        var temporaryName = filename + ".tmp";
        List<SparseIndexEntries> sparseIndex;

        using (var stream = File.Open(temporaryName, FileMode.Create))
        using (var writer = new BinaryWriter(stream))
        {
            tableMetaData.DataBlockOffset = writer.BaseStream.Position;
            sparseIndex = FileWriter.WriteDataBlock(writer, memTableList).ToList();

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
            KvpList = memTableList,
            Index = new SparseIndex(sparseIndex),
            BloomFilter = bloomFilter,
            Footer = tableMetaData
        };
    }
}