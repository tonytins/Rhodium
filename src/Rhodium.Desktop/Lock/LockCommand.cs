using Rhodium.Shell;

namespace Rhodium.Desktop.Lock;

/// <summary>Covers the desktop until someone presses Space.</summary>
public sealed class LockCommand(ScreenLock screenLock) : IShellCommand
{
    public string Name => "lock";
    public string Summary => "Lock the screen. Space unlocks it.";
    public string Usage => "lock";
    public int MinArguments => 0;
    public int MaxArguments => 0;

    public void Execute(ShellContext context, IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(context);

        // With the console to itself, a command is at the prompt, where the desktop isn't.
        if (context.HasConsole)
            context.Output.WriteWarning("lock: the desktop isn't showing, so there's nothing to lock.");
        else
            screenLock.Lock();
    }
}
