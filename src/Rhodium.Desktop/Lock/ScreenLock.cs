namespace Rhodium.Desktop.Lock;

/// <summary>
/// Whether the lock screen is up. The desktop, the <c>lock</c> command, and whoever is connected over vdb all ask it. It's a cover
/// rather than a lock: Space opens it, for anyone.
/// </summary>
/// <param name="document">Where its document is. Left out, or when it can't be read, there's a plain one.</param>
/// <param name="log">Told why the document couldn't be read.</param>
public sealed class ScreenLock(string? document = null, Action<string>? log = null)
{
    /// <summary>Why nothing can be done with the desktop while it's up, for a computer that asks.</summary>
    public const string Refusal = "the screen is locked";

    /// <summary>Whether it's up, or will be with the next frame.</summary>
    public bool IsLocked { get; private set; }

    /// <summary>Where its document is, or <see langword="null"/>.</summary>
    internal string? Document => document;

    /// <summary>Puts it up. It can be asked for at any time, and shows with the desktop's next frame.</summary>
    public void Lock() => IsLocked = true;

    internal void Open() => IsLocked = false;

    internal void Report(string problem) => log?.Invoke(problem);
}
