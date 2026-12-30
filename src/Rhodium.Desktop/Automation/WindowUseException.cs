namespace Rhodium.Desktop.Automation;

/// <summary>Something was asked of a window that a person couldn't have done or read there, and why.</summary>
public sealed class WindowUseException(string message) : Exception(message);
