using System.Runtime.CompilerServices;

namespace Rhodium.Storage;

/// <summary>Makes arrays of more than a few kilobytes, such as pictures, and says so when there's no room for one.</summary>
/// <remarks>
/// Cosmos needs the memory for an array in one piece, and never moves what's in the way. A system that has run for a while can have
/// plenty free and no piece that long. Its <c>new</c> then gives back <see langword="null"/>, and writing to that stops the machine. What's
/// made often should be kept and used again, since asking less often is what keeps there being room.
/// </remarks>
public static class LargeArray
{
    /// <exception cref="OutOfMemoryException">No piece of memory is long enough.</exception>
    public static T[] Of<T>(int length) => Checked(Make<T>(length), length);

    /// <summary>Everything in a file. <see cref="File.ReadAllBytes(string)"/> doesn't check that it has room.</summary>
    /// <exception cref="OutOfMemoryException">No piece of memory is long enough.</exception>
    /// <exception cref="IOException">It can't be read, or it's too long for an array.</exception>
    public static byte[] OfFile(string path)
    {
        using FileStream stream = new(path, FileMode.Open, FileAccess.Read);
        if (stream.Length > Array.MaxLength)
            throw new IOException($"{path} is too long to read at once.");
        var bytes = Of<byte>((int)stream.Length);
        stream.ReadExactly(bytes);
        return bytes;
    }

    internal static T[] Checked<T>(T[]? made, int length) =>
        made ?? throw new OutOfMemoryException($"There's no room in one piece for {length} of {typeof(T).Name}.");

    // On its own, or the compiler would leave the check out: it takes for granted that new never gives null.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static T[]? Make<T>(int length) => new T[length];
}
