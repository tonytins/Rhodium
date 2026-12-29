using Rhodium.Shell;

namespace Rhodium.Kernel;

/// <summary>
/// Writes the system's own messages to the serial port and the console, so a boot with no screen can be checked.
/// </summary>
/// <remarks>A command's output belongs on the console alone.</remarks>
internal static class KernelLog
{
    // Tells Rhodium's lines from Cosmos' own.
    private const string SerialPrefix = "[Rhodium] ";

    /// <summary>
    /// Where messages for the console go while the desktop has the screen, or <see langword="null"/> when the console has it. The
    /// two draw on the same one.
    /// </summary>
    public static IShellOutput? InPlaceOfConsole { get; set; }

    /// <summary>Writes a message to serial, then to the console, in case the console is what's broken.</summary>
    public static void WriteLine(string message)
    {
        WriteSerialLine(message);
        if (InPlaceOfConsole is { } output)
            output.WriteLine(message);
        else
            Console.WriteLine(message);
    }

    /// <summary>Writes a message to serial alone, for details nobody at the console asked for.</summary>
    public static void WriteSerialLine(string message)
    {
        foreach (var line in message.Split('\n'))
        {
            Log.WriteString(SerialPrefix);
            Log.WriteString(line);
            Log.WriteString("\n");
        }
    }
}
