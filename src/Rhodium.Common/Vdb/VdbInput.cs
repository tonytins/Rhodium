using System.Buffers.Binary;
using Rhodium.Storage;

namespace Rhodium.Vdb;

/// <summary>
/// The bytes a computer has sent that haven't been used, however they were cut up on the way. It never holds more than one
/// sealed message and what was read along with it.
/// </summary>
internal sealed class VdbInput
{
    private const int Capacity = (VdbChannel.LengthSize + VdbChannel.MostSealed) * 2;

    private readonly byte[] buffer = LargeArray.Of<byte>(Capacity);
    private int start;
    private int end;

    /// <summary>What was found at the front.</summary>
    public enum Found
    {
        /// <summary>It hasn't all arrived.</summary>
        NotYet,

        /// <summary>It's all here.</summary>
        Whole,

        /// <summary>It's longer than anything can be.</summary>
        TooLong,
    }

    /// <summary>How many bytes can be added now.</summary>
    public int Room => Capacity - (end - start);

    /// <summary>Adds what arrived.</summary>
    /// <exception cref="ArgumentException">There's more than there's <see cref="Room"/> for.</exception>
    public void Add(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > Room)
            throw new ArgumentException("There's no room for that much.", nameof(bytes));
        if (end + bytes.Length > Capacity)
        {
            buffer.AsSpan(start..end).CopyTo(buffer);
            (start, end) = (0, end - start);
        }

        bytes.CopyTo(buffer.AsSpan(end));
        end += bytes.Length;
    }

    /// <summary>Takes a line, without its line break. It's only good until more is added.</summary>
    public Found TakeLine(out ReadOnlySpan<byte> line)
    {
        var waiting = buffer.AsSpan(start..end);
        var length = waiting.IndexOf((byte)'\n');
        line = [];
        if (length > VdbProtocol.MostLine || (length < 0 && waiting.Length > VdbProtocol.MostLine))
            return Found.TooLong;
        if (length < 0)
            return Found.NotYet;
        line = waiting[..length];
        start += length + 1;
        return Found.Whole;
    }

    /// <summary>Takes a sealed message, without its length. It's only good until more is added.</summary>
    public Found TakeSealed(out ReadOnlySpan<byte> sealedBytes)
    {
        sealedBytes = [];
        var waiting = buffer.AsSpan(start..end);
        if (waiting.Length < VdbChannel.LengthSize)
            return Found.NotYet;
        var length = BinaryPrimitives.ReadUInt16LittleEndian(waiting);
        if (length > VdbChannel.MostSealed)
            return Found.TooLong;
        if (waiting.Length < VdbChannel.LengthSize + length)
            return Found.NotYet;
        sealedBytes = waiting.Slice(VdbChannel.LengthSize, length);
        start += VdbChannel.LengthSize + length;
        return Found.Whole;
    }
}
