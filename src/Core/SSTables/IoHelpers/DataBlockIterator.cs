using Core.Common;
using Core.SSTables.IoOperations;

namespace Core.SSTables.IoHelpers;

public class DataBlockIterator : IDisposable
{
    private string FilePath { get; set; }

    private long StartOffset { get; set; }
    private long EndOffset { get; set; }
    private FileStream FileStream { get; set; }
    private BinaryReader Reader { get; set; }

    /// <summary>
    /// Initializes the DataBlockIterator class.
    /// </summary>
    /// <param name="filePath">Path for Sstable file</param>
    public DataBlockIterator(string filePath)
    {
        FilePath = filePath;
        FileStream = File.OpenRead(FilePath);
        Reader = new BinaryReader(FileStream);

        var footer = FileReader.ReadFooter(Reader);

        StartOffset = footer.DataBlockOffset;
        EndOffset = footer.SparseIndexOffset;

        Reader.BaseStream.Position = StartOffset;
    }

    /// <summary>
    /// Iterates through the SsTable DataBlock segment
    /// </summary>
    /// <param name="result">Out parameter</param>
    /// <returns>True if the end of the DataBlock segment has not been reached by the </returns>
    public bool Next(out Kvp? result)
    {
        if (Reader.BaseStream.Position >= EndOffset)
        {
            result = null;
            return false;
        }

        var key = Reader.ReadInt32();
        var value = Reader.ReadString();
        var isTombstone = Reader.ReadBoolean();

        result = new(key, value, isTombstone);
        return true;
    }

    /// <summary>
    /// Streams the entries of a file one at a time, and closes the file at the end
    /// </summary>
    public static IEnumerable<Kvp> ReadEntries(string filePath)
    {
        using var iterator = new DataBlockIterator(filePath);

        while (iterator.Next(out var entry))
        {
            yield return entry!;
        }
    }

    public void Dispose()
    {
        FileStream.Dispose();
        Reader.Dispose();
    }
}