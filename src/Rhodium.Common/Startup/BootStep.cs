namespace Rhodium.Startup;

/// <summary>One thing the system does as it starts.</summary>
/// <param name="Name">What it sets up, as a boot failure names it, such as <c>file system</c>.</param>
/// <param name="IsCritical">Whether the system can't do its job without it, so a failure stops the boot.</param>
/// <param name="Run">Does it, and gives why it failed, or <see langword="null"/> when it worked.</param>
public sealed record BootStep(string Name, bool IsCritical, Func<string?> Run);

/// <summary>Why the boot can't go on.</summary>
/// <param name="Step">The critical step that failed.</param>
/// <param name="Reason">What went wrong, for a person to read and report.</param>
public sealed record BootFailure(string Step, string Reason);
