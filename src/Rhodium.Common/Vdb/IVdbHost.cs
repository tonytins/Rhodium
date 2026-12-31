namespace Rhodium.Vdb;

/// <summary>What a trusted computer can reach. The desktop has the real one, and tests have their own.</summary>
public interface IVdbHost
{
    /// <summary>Why nothing can be asked for now, and no computer can pair, or <see langword="null"/>.</summary>
    string? Refusal { get; }

    /// <summary>Where an app's files go until all of them have arrived. It's on the same disk as <see cref="AppsFolder"/>.</summary>
    string IncomingFolder { get; }

    /// <summary>Where apps are installed.</summary>
    string AppsFolder { get; }

    /// <summary>Whether an identifier is one of the system's own apps.</summary>
    bool IsSystemApp(string identifier);

    /// <summary>Closes an app, if it's open, so that it can be replaced.</summary>
    /// <returns>Why it couldn't, or <see langword="null"/> when it isn't open now.</returns>
    string? CloseApp(string identifier);

    /// <summary>Opens an app by its folder's name, or brings it forward.</summary>
    /// <returns>Why it couldn't, or <see langword="null"/>.</returns>
    string? Launch(string app);

    /// <summary>
    /// The commands <see cref="Do"/> knows, each one word. They're told to a computer as it connects, so it can tell what this Rhodium
    /// can do without trying it.
    /// </summary>
    IReadOnlyList<string> Commands { get; }

    /// <summary>Does something about the desktop that isn't an app to install or open.</summary>
    /// <param name="command">One of <see cref="Commands"/>.</param>
    /// <param name="argument">The rest of its line.</param>
    /// <param name="text">What came after its line, which can be anything.</param>
    VdbAnswer Do(string command, string argument, string text);
}
