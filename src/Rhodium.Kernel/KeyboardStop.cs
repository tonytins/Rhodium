using Cosmos.Kernel.System.Input;

namespace Rhodium.Kernel;

/// <summary>Lets Ctrl+C or Esc stop running Lua.</summary>
internal static class KeyboardStop
{
    /// <summary>
    /// Gives a reason to stop once either key is pressed. It never waits. Other keys typed while Lua runs are dropped,
    /// since nothing else reads the keyboard then.
    /// </summary>
    public static string? Check()
    {
        if (!KeyboardManager.IsEnabled)
            return null;

        while (KeyboardManager.TryReadKey(out var key))
        {
            if (key.Type == KeyEvent.KeyEventType.Make
                && (key.Key == Key.Escape || (key.Key == Key.C && key.Modifiers.HasFlag(ConsoleModifiers.Control))))
                return "Interrupted.";
        }

        return null;
    }
}
