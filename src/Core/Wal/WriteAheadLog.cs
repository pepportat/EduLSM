using Core.Common;

namespace Core.Wal;

/// <summary>
/// The log of inserts and deletes that are not in an SSTable yet. After a crash, it is used to rebuild the memtable.
/// </summary>
public sealed class WriteAheadLog : IDisposable
{
    public const string FileName = "wal.log";

    private readonly FileStream _stream;
    private readonly List<Kvp> _records = [];

    /// <summary>
    /// Opens the log in the folder, or creates it, and reads its records
    /// </summary>
    /// <exception cref="IOException">Another copy of the app has the log open</exception>
    /// <exception cref="InvalidDataException">The log is damaged. The file is left as it was.</exception>
    public WriteAheadLog(string directoryPath)
    {
        var path = Path.Combine(directoryPath, FileName);

        // FileShare.None: two apps writing to the same log would overwrite each other's records
        // No buffer: each record goes to disk at once, and a failed one must not be tried again when the file closes
        _stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, bufferSize: 0);

        try
        {
            Load();
        }
        catch
        {
            _stream.Dispose();
            throw;
        }
    }

    // The last byte is the version of the format
    private static ReadOnlySpan<byte> Header => [(byte)'E', (byte)'W', (byte)'A', (byte)'L', 0, 0, 0, 1];

    /// <summary>
    /// The inserts and deletes in the log, oldest first. A key is in here once for every time it was written.
    /// </summary>
    public IReadOnlyList<Kvp> Records => _records;

    /// <summary>
    /// True when opening the log found an unfinished last record and removed it
    /// </summary>
    public bool DroppedUnfinishedRecord { get; private set; }

    /// <summary>
    /// Adds a record. When this returns, the record is on disk.
    /// </summary>
    public void Append(Kvp entry)
    {
        _stream.Write(WalRecord.Encode(entry));
        _stream.Flush(flushToDisk: true);
        _records.Add(entry);
    }

    /// <summary>
    /// Removes all records. Call it only when they are safe in an SSTable.
    /// </summary>
    public void Clear()
    {
        _stream.SetLength(Header.Length);
        _stream.Flush(flushToDisk: true);
        _records.Clear();
    }

    public void Dispose() => _stream.Dispose();

    private void Load()
    {
        var bytes = new byte[_stream.Length];
        _stream.ReadExactly(bytes);

        if (IsUnfinishedHeader(bytes))
        {
            _stream.SetLength(0);
            _stream.Write(Header);
            _stream.Flush(flushToDisk: true);
            return;
        }

        if (!bytes.AsSpan().StartsWith(Header))
        {
            throw new InvalidDataException($"{_stream.Name} is not a log that this version can read.");
        }

        var offset = Header.Length;

        while (offset < bytes.Length)
        {
            var state = WalRecord.Decode(bytes.AsSpan(offset), out var entry, out var length);

            if (state == WalRecordState.Damaged)
            {
                throw new InvalidDataException($"{_stream.Name} is damaged at byte {offset}.");
            }

            if (state == WalRecordState.Unfinished)
            {
                // Its write never returned, so nobody was told that it was saved
                _stream.SetLength(offset);
                _stream.Flush(flushToDisk: true);
                DroppedUnfinishedRecord = true;
                return;
            }

            _records.Add(entry!);
            offset += length;
        }
    }

    /// <summary>
    /// True for a new file, and for one where the app stopped before the whole header was written
    /// </summary>
    private static bool IsUnfinishedHeader(ReadOnlySpan<byte> bytes) =>
        !bytes.ContainsAnyExcept((byte)0) || (bytes.Length < Header.Length && Header.StartsWith(bytes));
}
