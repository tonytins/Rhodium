using System.Buffers.Binary;
using System.Text;
using Rhodium.Cryptography;

namespace Rhodium.Vdb;

/// <summary>
/// The sealed part of a connection. Each message is its length, in two bytes, and ChaCha20-Poly1305 over what it says.
/// </summary>
/// <remarks>
/// Each direction has a key of its own, and counts its messages for the nonce, which is never sent. So a message that was
/// changed, dropped, repeated, or moved doesn't open. The length isn't secret: changing it changes what's opened.
/// </remarks>
public sealed class VdbChannel
{
    /// <summary>How many bytes a message's length takes.</summary>
    public const int LengthSize = 2;

    /// <summary>The most bytes a sealed message can be, without its length.</summary>
    public const int MostSealed = VdbProtocol.MostMessage + ChaCha20Poly1305.TagSize;

    private readonly byte[] sendKey = new byte[ChaCha20Poly1305.KeySize];
    private readonly byte[] receiveKey = new byte[ChaCha20Poly1305.KeySize];
    private ulong sent;
    private ulong received;

    private VdbChannel(ReadOnlySpan<byte> secrets, ReadOnlySpan<byte> salt, string sendLabel, string receiveLabel)
    {
        HkdfSha256.DeriveKey(secrets, salt, Encoding.UTF8.GetBytes(sendLabel), sendKey);
        HkdfSha256.DeriveKey(secrets, salt, Encoding.UTF8.GetBytes(receiveLabel), receiveKey);
    }

    /// <summary>Rhodium's side.</summary>
    /// <param name="secrets">What the exchanges of keys gave.</param>
    /// <param name="salt">The hash of everything said before.</param>
    public static VdbChannel ForRhodium(ReadOnlySpan<byte> secrets, ReadOnlySpan<byte> salt) =>
        new(secrets, salt, "vdb/2 to computer", "vdb/2 to rhodium");

    /// <summary>The computer's side, for Roundhouse, and for the tests that play it.</summary>
    public static VdbChannel ForComputer(ReadOnlySpan<byte> secrets, ReadOnlySpan<byte> salt) =>
        new(secrets, salt, "vdb/2 to rhodium", "vdb/2 to computer");

    /// <summary>Seals the next message this side sends, with its length in front.</summary>
    /// <exception cref="ArgumentException">It's too long.</exception>
    public byte[] Seal(ReadOnlySpan<byte> message)
    {
        if (message.Length > VdbProtocol.MostMessage)
            throw new ArgumentException($"A message is at most {VdbProtocol.MostMessage} bytes.", nameof(message));

        var framed = new byte[LengthSize + message.Length + ChaCha20Poly1305.TagSize];
        BinaryPrimitives.WriteUInt16LittleEndian(framed, (ushort)(framed.Length - LengthSize));
        Span<byte> nonce = stackalloc byte[ChaCha20Poly1305.NonceSize];
        WriteNonce(sent++, nonce);
        ChaCha20Poly1305.Seal(sendKey, nonce, message, [], framed.AsSpan(LengthSize, message.Length), framed.AsSpan(LengthSize + message.Length));
        return framed;
    }

    /// <summary>Opens the next message the other side sent, which comes without its length.</summary>
    /// <param name="message">Where it goes, with room for <see cref="VdbProtocol.MostMessage"/> bytes.</param>
    /// <returns>
    /// How long it is, or <see langword="null"/> when it isn't the next message from the other side. End the connection then.
    /// </returns>
    public int? Open(ReadOnlySpan<byte> sealedBytes, Span<byte> message)
    {
        if (sealedBytes.Length is < ChaCha20Poly1305.TagSize or > MostSealed)
            return null;

        var length = sealedBytes.Length - ChaCha20Poly1305.TagSize;
        Span<byte> nonce = stackalloc byte[ChaCha20Poly1305.NonceSize];
        WriteNonce(received, nonce);
        if (!ChaCha20Poly1305.Open(receiveKey, nonce, sealedBytes[..length], [], sealedBytes[length..], message[..length]))
            return null;
        received++;
        return length;
    }

    // At a million messages a second, the count would take half a million years to come round again.
    private static void WriteNonce(ulong count, Span<byte> nonce)
    {
        nonce[..4].Clear();
        BinaryPrimitives.WriteUInt64LittleEndian(nonce[4..], count);
    }
}
