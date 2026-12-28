namespace Rhodium.Startup;

/// <summary>
/// Decides what a failed boot step means. Stopping the machine is left to the kernel, so the rule can be tested
/// without one.
/// </summary>
public static class BootSequence
{
    /// <summary>
    /// Runs the steps in order. An optional step's failure is reported and the boot goes on; a critical step's ends it,
    /// and the steps after it don't run.
    /// </summary>
    /// <param name="steps">The steps, in the order they depend on each other.</param>
    /// <param name="report">Takes a line for each optional step that failed.</param>
    /// <returns>The critical failure, or <see langword="null"/> when the system can start.</returns>
    public static BootFailure? Run(IReadOnlyList<BootStep> steps, Action<string> report)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(report);

        foreach (var step in steps)
        {
            if (Try(step) is not { } reason)
                continue;
            if (step.IsCritical)
                return new BootFailure(step.Name, reason);

            report($"Starting without {step.Name}: {reason}");
        }

        return null;
    }

    // Nothing is underneath to catch what a step throws, so everything is caught here, at the step's edge.
    private static string? Try(BootStep step)
    {
        try
        {
            return step.Run();
        }
        catch (Exception exception)
        {
            return $"{exception.GetType().Name}: {exception.Message}";
        }
    }
}
