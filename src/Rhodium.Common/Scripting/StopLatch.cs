namespace Rhodium.Scripting;

/// <summary>
/// Remembers that code was told to stop, and why. A key press is read only once, and a script can catch the error it
/// causes, so the answer has to stay the same until the next run.
/// </summary>
/// <param name="check">Gives a reason to stop, or <see langword="null"/> to go on; see <see cref="ScriptStop"/>.</param>
internal sealed class StopLatch(Func<string?> check)
{
    /// <summary>Why the code was stopped, or <see langword="null"/> when it wasn't.</summary>
    public string? Reason { get; private set; }

    /// <summary>Asks whether to stop, unless it's already known.</summary>
    public string? Check() => Reason ??= check();

    /// <summary>Lets the next run start, as the Lua prompt does between lines.</summary>
    public void Reset() => Reason = null;
}
