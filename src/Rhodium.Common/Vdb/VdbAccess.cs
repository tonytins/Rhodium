namespace Rhodium.Vdb;

/// <summary>A computer that can connect.</summary>
/// <param name="Name">What Rhodium calls it. A name it chose for itself could say anything.</param>
/// <param name="Key">Its public key.</param>
/// <param name="IsBuiltIn">Whether it was trusted as the kernel was built, rather than by pairing.</param>
public sealed record TrustedComputer(string Name, string Key, bool IsBuiltIn);

/// <summary>A pairing that's waiting for someone here to compare the codes.</summary>
/// <param name="Code">The six digits the computer should be showing too.</param>
public sealed class VdbPairing(string code)
{
    /// <summary>The six digits, in two groups.</summary>
    public string Code { get; } = $"{code[..3]} {code[3..]}";

    /// <summary>What was chosen, or <see langword="null"/> until something is.</summary>
    public bool? Answer { get; private set; }

    /// <summary>Answers it. Only the first answer counts.</summary>
    public void Choose(bool isTrusted) => Answer ??= isTrusted;
}

/// <summary>
/// Whether computers can connect, and which ones. The command, the menu bar, the alert, and the connection all ask it. Nothing
/// here is kept after a restart.
/// </summary>
/// <param name="random">Where Rhodium's own keys come from.</param>
public sealed class VdbAccess(RandomFill random)
{
    private readonly RandomFill random = random ?? throw new ArgumentNullException(nameof(random));
    private readonly List<TrustedComputer> computers = [];
    private VdbKeyPair? own;
    private int named;

    /// <summary>Whether to listen while the desktop shows.</summary>
    public bool IsOn { get; private set; }

    /// <summary>Why it turned itself off, or <see langword="null"/>.</summary>
    public string? Problem { get; private set; }

    /// <summary>The computers that can connect.</summary>
    public IReadOnlyList<TrustedComputer> Computers => computers;

    /// <summary>The one that's connected, once it has proven which it is.</summary>
    public TrustedComputer? Connected { get; internal set; }

    /// <summary>The pairing that's waiting for an answer.</summary>
    public VdbPairing? Pairing { get; internal set; }

    /// <summary>Rhodium's own keys, which are made the first time they're needed, and again after a restart.</summary>
    internal VdbKeyPair Own => own ??= VdbKeyPair.Make(random);

    internal RandomFill Random => random;

    /// <summary>When the next pairing can start, on the clock connections are given.</summary>
    internal TimeSpan NextPairing { get; set; }

    /// <summary>Lets computers connect.</summary>
    public void TurnOn() => (IsOn, Problem) = (true, null);

    /// <summary>Stops them. Any that's connected is let go.</summary>
    /// <param name="problem">Why, when nobody asked for it.</param>
    public void TurnOff(string? problem = null) => (IsOn, Problem) = (false, problem);

    /// <summary>Trusts a computer. One that's trusted already keeps its name.</summary>
    /// <exception cref="ArgumentException">That isn't a public key.</exception>
    public TrustedComputer Trust(string key, bool isBuiltIn = false)
    {
        if (!VdbKeyPair.IsPublicKey(key))
            throw new ArgumentException("That isn't a public key.", nameof(key));
        if (Find(key) is { } known)
            return known;
        TrustedComputer added = new($"Computer {++named}", key, isBuiltIn);
        computers.Add(added);
        return added;
    }

    /// <summary>Stops trusting a computer. If it's connected, it's let go.</summary>
    /// <returns>Whether it was trusted.</returns>
    public bool Forget(TrustedComputer computer) => computers.Remove(computer);

    /// <summary>The trusted computer with a key, or <see langword="null"/>.</summary>
    internal TrustedComputer? Find(string key) => computers.Find(computer => computer.Key == key);

    /// <summary>Asks for whichever computer is connected to be let go.</summary>
    public void Disconnect() => IsDisconnecting = Connected is not null;

    internal bool IsDisconnecting { get; set; }

    /// <summary>
    /// Trusts the computers in a <c>developer.local</c> file: a public key to a line, with comments after <c>#</c>. All of them,
    /// or none when a line is wrong.
    /// </summary>
    /// <returns>Why not, or <see langword="null"/>.</returns>
    public string? TrustInAdvance(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        List<string> keys = [];
        var lines = text.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;
            if (!VdbKeyPair.IsPublicKey(line))
                return $"developer.local, line {index + 1}: that isn't a public key, as vdb key prints it.";
            keys.Add(line);
        }

        if (keys.Count == 0)
            return "developer.local has no public key in it.";
        foreach (var key in keys)
            Trust(key, isBuiltIn: true);
        return null;
    }
}
