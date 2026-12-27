using System.Buffers.Binary;
using System.Text;
using Core.Common;

namespace Core.Wal;

public enum WalRecordState
{
    Complete,

    /// <summary>The file ends before the record does, so the app stopped while writing it</summary>
    Unfinished,

    /// <summary>The bytes cannot be a record</summary>
    Damaged
}

/// <summary>
/// The bytes of one insert or delete in the log
/// </summary>
/// <remarks>
/// type (1) | key (4) | value length (2) | value (0 to 1024)
/// </remarks>
public static class WalRecord
{
    public const int MaxValueLength = 1024;

    private const byte PutType = 1;
    private const byte DeleteType = 2;

    private const int KeyOffset = 1;
    private const int LengthOffset = 5;
    private const int ValueOffset = 7;

    public static byte[] Encode(Kvp entry)
    {
        var valueLength = Encoding.UTF8.GetByteCount(entry.Value);

        if (valueLength > MaxValueLength)
        {
            throw new ArgumentException($"The value takes {valueLength} bytes. The limit is {MaxValueLength}.", nameof(entry));
        }

        var bytes = new byte[ValueOffset + valueLength];

        bytes[0] = entry.IsTombStoned ? DeleteType : PutType;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(KeyOffset), entry.Key);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(LengthOffset), (ushort)valueLength);
        Encoding.UTF8.GetBytes(entry.Value, bytes.AsSpan(ValueOffset));

        return bytes;
    }

    /// <summary>
    /// Reads the record at the start of the bytes
    /// </summary>
    /// <param name="bytes">The rest of the log, from the start of this record to the end of the file</param>
    /// <param name="entry">The insert or delete, or null when the record is not complete</param>
    /// <param name="length">How many bytes the record takes, or 0 when it is not complete</param>
    public static WalRecordState Decode(ReadOnlySpan<byte> bytes, out Kvp? entry, out int length)
    {
        entry = null;
        length = 0;

        // After a power cut, the end of the file can be zeros that were never filled in
        if (bytes.Length < ValueOffset || !bytes.ContainsAnyExcept((byte)0))
        {
            return WalRecordState.Unfinished;
        }

        var type = bytes[0];
        var key = BinaryPrimitives.ReadInt32LittleEndian(bytes[KeyOffset..]);
        var valueLength = BinaryPrimitives.ReadUInt16LittleEndian(bytes[LengthOffset..]);

        if (type is not (PutType or DeleteType) || valueLength > MaxValueLength)
        {
            return WalRecordState.Damaged;
        }

        if (bytes.Length < ValueOffset + valueLength)
        {
            return WalRecordState.Unfinished;
        }

        var value = Encoding.UTF8.GetString(bytes.Slice(ValueOffset, valueLength));

        entry = new Kvp(key, value, type == DeleteType);
        length = ValueOffset + valueLength;
        return WalRecordState.Complete;
    }
}
