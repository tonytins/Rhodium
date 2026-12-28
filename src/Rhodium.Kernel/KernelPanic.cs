using System.Diagnostics.CodeAnalysis;
using Rhodium.Startup;

namespace Rhodium.Kernel;

/// <summary>Stops the machine when the system can't start, after saying why. Only the boot may use it.</summary>
internal static class KernelPanic
{
    /// <summary>Reports the failure on the serial port and the console, then halts for good.</summary>
    [DoesNotReturn]
    public static void Halt(BootFailure failure)
    {
        KernelLog.WriteLine($"{RhodiumKernel.Version} can't start.");
        KernelLog.WriteLine($"Failed step: {failure.Step}");
        KernelLog.WriteLine($"Reason: {failure.Reason}");
        KernelLog.WriteLine("System halted.");

        // An interrupt wakes the processor and returns from Halt.
        while (true)
            Sys.Power.Halt();
    }
}
