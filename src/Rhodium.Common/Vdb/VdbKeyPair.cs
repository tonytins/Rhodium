using Rhodium.Cryptography;

namespace Rhodium.Vdb;

/// <summary>An X25519 key pair. The private half never leaves it, and is never written anywhere.</summary>
public sealed class VdbKeyPair
{
    /// <summary>How long a public key is as text.</summary>
    public const int TextLength = X25519.KeySize * 2;

    private readonly byte[] privateKey;

    /// <summary>Makes the pair a private key belongs to.</summary>
    /// <exception cref="ArgumentException">The key is the wrong size.</exception>
    public VdbKeyPair(ReadOnlySpan<byte> privateKey)
    {
        this.privateKey = privateKey.ToArray();
        var made = new byte[X25519.KeySize];
        X25519.MakePublicKey(privateKey, made);
        Public = Hex.Encode(made);
    }

    /// <summary>The public half, in lowercase hexadecimal, as it's sent and kept.</summary>
    public string Public { get; }

    /// <summary>Makes a new pair.</summary>
    public static VdbKeyPair Make(RandomFill random)
    {
        ArgumentNullException.ThrowIfNull(random);
        Span<byte> key = stackalloc byte[X25519.KeySize];
        random(key);
        VdbKeyPair made = new(key);
        key.Clear();
        return made;
    }

    /// <summary>Whether a text could be a public key.</summary>
    public static bool IsPublicKey(string? text) => Hex.IsLowercase(text, TextLength);

    /// <summary>Works out the secret shared with another key's owner.</summary>
    /// <returns>Whether it can be used; see <see cref="X25519.TryAgree"/>.</returns>
    internal bool TryAgree(string publicKey, Span<byte> secret)
    {
        Span<byte> theirs = stackalloc byte[X25519.KeySize];
        Hex.Decode(publicKey, theirs);
        return X25519.TryAgree(privateKey, theirs, secret);
    }

    /// <summary>Wipes the private half, once a conversation's keys have been made from it.</summary>
    internal void Forget() => Array.Clear(privateKey);
}
