namespace Rhodium.Kernel;

/// <summary>
/// Writes the system's own messages to the serial port and the console, so a boot with no screen can be checked.
/// </summary>
/// <remarks>A command's output belongs on the console alone.</remarks>
internal static class KernelLog
{
    // Tells Rhodium's lines from Cosmos' own.
    private const string SerialPrefix = "[Rhodium] ";

    /// <summary>Writes a message to serial, then to the console, in case the console is what's broken.</summary>
    public static void WriteLine(string message)
    {
        WriteSerialLine(message);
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
