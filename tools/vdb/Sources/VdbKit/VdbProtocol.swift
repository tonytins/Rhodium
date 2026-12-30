/// The numbers and words both sides of a vdb connection agree on. Rhodium has its own copy in `VdbProtocol.cs`, and
/// docs/vdb/protocol.md says what they mean.
public enum VdbProtocol {
    /// The version, which is the first thing either side says.
    public static let version = "vdb/2"

    /// The port Rhodium listens on.
    public static let port = 28455

    /// The longest message, before it's sealed.
    public static let mostMessage = 16 * 1024

    /// The most an answer can give, in bytes. A picture of the largest screen is far less.
    public static let mostAnswer = 64 * 1024 * 1024

    /// The most that can be typed with one message, in UTF-16 units, as Rhodium counts.
    public static let mostTyped = 200

    /// The longest line before anything is sealed.
    public static let mostLine = 512

    /// The most files an app can have.
    public static let mostFiles = 256

    /// The largest an app can be, in bytes.
    public static let mostBytes = 16 * 1024 * 1024

    /// The longest path inside an app, and the longest name for one.
    public static let mostPath = 255

    /// How long Rhodium waits, in seconds, before letting go of a computer that says nothing.
    public static let silenceLimit = 30.0

    /// How long there is to compare the codes, in seconds.
    public static let pairingLimit = 60.0
}
