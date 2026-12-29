using Rhodium.Shell;

namespace Rhodium.Kernel;

/// <summary>What commands write, which belongs on the console alone.</summary>
internal sealed class ConsoleOutput : IShellOutput
{
    public void WriteLine(string text) => Console.WriteLine(text);

    public void Clear() => Console.Clear();
}

/// <summary>What the system itself says through the shell, which goes to the serial port too.</summary>
internal sealed class LogOutput : IShellOutput
{
    public void WriteLine(string text) => KernelLog.WriteLine(text);

    public void Clear() => Console.Clear();
}
