using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Rhodium.Cryptography;

namespace Rhodium.Vdb;

/// <summary>
/// What both sides work out from what they said before anything was sealed: the conversation's keys, and, when pairing, the
/// code to compare.
/// </summary>
/// <remarks>
/// The keys come from three exchanges, as in Signal's X3DH: between the pairs made for this conversation, and between each
/// side's own pair and the other's new one. The code follows Bluetooth's numeric comparison. docs/vdb/protocol.md has both
/// written out.
/// </remarks>
internal static class VdbHandshake
{
    /// <summary>How long each side's number for a pairing is, in bytes. It's sent as twice as many characters.</summary>
    public const int NumberSize = 32;

    private const string CommitmentLabel = "vdb/2 commitment";
    private const string CodeLabel = "vdb/2 code";

    /// <summary>The four public keys of a conversation, in the order they're always hashed.</summary>
    /// <param name="Computer">The computer's own.</param>
    /// <param name="ComputerOnce">The one it made for this conversation.</param>
    /// <param name="Rhodium">Rhodium's own.</param>
    /// <param name="RhodiumOnce">The one it made for this conversation.</param>
    public sealed record Keys(string Computer, string ComputerOnce, string Rhodium, string RhodiumOnce)
    {
        public override string ToString() => $"{Computer} {ComputerOnce} {Rhodium} {RhodiumOnce}";
    }

    /// <summary>What Rhodium sends before its number, which then can't be changed to suit the computer's.</summary>
    public static string Commit(Keys keys, string rhodiumNumber) => Hex.Encode(Digest($"{CommitmentLabel} {keys} {rhodiumNumber}"));

    /// <summary>The six digits to compare.</summary>
    public static string Code(Keys keys, string computerNumber, string rhodiumNumber)
    {
        var digest = Digest($"{CodeLabel} {keys} {computerNumber} {rhodiumNumber}");
        return (BinaryPrimitives.ReadUInt64BigEndian(digest) % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    /// <summary>Makes Rhodium's side of the sealed conversation.</summary>
    /// <param name="own">Rhodium's own pair.</param>
    /// <param name="once">The pair it made for this conversation.</param>
    /// <param name="transcript">Every line both sides have sent, each with its line break.</param>
    /// <returns><see langword="null"/> when one of the computer's keys can't be used.</returns>
    public static VdbChannel? Open(VdbKeyPair own, VdbKeyPair once, Keys keys, string transcript)
    {
        Span<byte> secrets = stackalloc byte[X25519.KeySize * 3];
        var isUsable = once.TryAgree(keys.ComputerOnce, secrets[..32]);
        isUsable &= once.TryAgree(keys.Computer, secrets[32..64]);
        isUsable &= own.TryAgree(keys.ComputerOnce, secrets[64..]);
        var channel = isUsable ? VdbChannel.ForRhodium(secrets, Digest(transcript)) : null;
        secrets.Clear();
        return channel;
    }

    /// <summary>Makes the computer's side of it, for Roundhouse, and for the tests that play it.</summary>
    /// <param name="own">The computer's own pair.</param>
    /// <param name="once">The pair it made for this conversation.</param>
    /// <param name="transcript">Every line both sides have sent, each with its line break.</param>
    /// <returns><see langword="null"/> when one of Rhodium's keys can't be used.</returns>
    public static VdbChannel? OpenAsComputer(VdbKeyPair own, VdbKeyPair once, Keys keys, string transcript)
    {
        Span<byte> secrets = stackalloc byte[X25519.KeySize * 3];
        var isUsable = once.TryAgree(keys.RhodiumOnce, secrets[..32]);
        isUsable &= own.TryAgree(keys.RhodiumOnce, secrets[32..64]);
        isUsable &= once.TryAgree(keys.Rhodium, secrets[64..]);
        var channel = isUsable ? VdbChannel.ForComputer(secrets, Digest(transcript)) : null;
        secrets.Clear();
        return channel;
    }

    private static byte[] Digest(string text) => Sha256.Hash(Encoding.UTF8.GetBytes(text));
}
