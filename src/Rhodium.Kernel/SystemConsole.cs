using Cosmos.Kernel.System.Input;
using Rhodium.Shell;

namespace Rhodium.Kernel;

/// <summary>The machine's own screen and keyboard. What commands write goes here alone, not to the serial port.</summary>
internal sealed class SystemConsole : IShellConsole
{
    public ScreenSize Size => new(Console.WindowWidth, Console.WindowHeight);

    public void WriteLine(string text) => Console.WriteLine(text);

    public void Clear() => Console.Clear();

    public string? ReadLine(string prompt)
    {
        Console.Write(prompt);
        return Console.ReadLine();
    }

    /// <summary>
    /// Ctrl+C or Esc interrupts. Other keys typed while something runs are dropped, since nothing else reads the keyboard
    /// then.
    /// </summary>
    public string? Interruption()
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

/// <summary>What the system itself says through the shell, which goes to the serial port too.</summary>
internal sealed class LogOutput : IShellOutput
{
    public void WriteLine(string text) => KernelLog.WriteLine(text);

    public void Clear() => Console.Clear();
}
