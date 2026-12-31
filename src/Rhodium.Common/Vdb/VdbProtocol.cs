namespace Rhodium.Vdb;

/// <summary>Fills bytes with random ones, as .NET's <c>RandomNumberGenerator.Fill</c> does. Tests hand in their own.</summary>
public delegate void RandomFill(Span<byte> bytes);

/// <summary>
/// The numbers and words both sides of a vdb connection agree on. The Swift tool has its own copy in <c>VdbProtocol.swift</c>,
/// and docs/vdb/protocol.md says what they mean.
/// </summary>
public static class VdbProtocol
{
    /// <summary>The version, which is the first thing either side says.</summary>
    public const string Version = "vdb/2";

    /// <summary>The port Rhodium listens on.</summary>
    public const int Port = 28455;

    /// <summary>What Rhodium says it can do once a computer is connected, before what its desktop can.</summary>
    public const string Features = "install launch log listen";

    /// <summary>How many can be connected at once, such as someone's tools and an agent.</summary>
    public const int MostConnections = 2;

    /// <summary>The longest line before anything is sealed, without its line break.</summary>
    public const int MostLine = 512;

    /// <summary>The longest message, before it's sealed.</summary>
    public const int MostMessage = 16 * 1024;

    /// <summary>The most files an app can have.</summary>
    public const int MostFiles = 256;

    /// <summary>The largest an app can be, in bytes.</summary>
    public const int MostBytes = 16 * 1024 * 1024;

    /// <summary>The longest path inside an app, and the longest name for one.</summary>
    public const int MostPath = 255;

    /// <summary>How long a connection can take to prove which computer it is.</summary>
    public static readonly TimeSpan HelloLimit = TimeSpan.FromSeconds(10);

    /// <summary>How long a computer can say nothing. It sends an empty message to stay.</summary>
    public static readonly TimeSpan SilenceLimit = TimeSpan.FromSeconds(30);

    /// <summary>How long there is to compare the codes and answer, on both sides.</summary>
    public static readonly TimeSpan PairingLimit = TimeSpan.FromSeconds(60);

    /// <summary>How long after a pairing that came to nothing before there can be another.</summary>
    public static readonly TimeSpan PairingWait = TimeSpan.FromSeconds(30);
}
