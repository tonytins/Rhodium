using Rhodium.Interface.Documents;

namespace Rhodium.Shell;

/// <summary>Some of what a command prints, and what it's for, which decides its colour.</summary>
/// <param name="Role">What it's for, or <see langword="null"/> for ordinary text.</param>
public readonly record struct OutputPart(string Text, ColorRole? Role = null);

/// <summary>Output that can show what a command's text is for. Anywhere else, the text is written plain.</summary>
public interface IColoredOutput : IShellOutput
{
    /// <summary>Writes the parts as one line, followed by a line break.</summary>
    void WriteLine(IReadOnlyList<OutputPart> parts);
}

/// <summary>Writes parts to any output, whether or not it has colours.</summary>
public static class ShellOutputExtensions
{
    /// <summary>Writes the parts as one line.</summary>
    public static void WriteParts(this IShellOutput output, params IReadOnlyList<OutputPart> parts)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(parts);
        if (output is IColoredOutput colored)
            colored.WriteLine(parts);
        else
            output.WriteLine(string.Concat(parts.Select(part => part.Text)));
    }

    /// <summary>Writes a line about something that went wrong.</summary>
    public static void WriteWarning(this IShellOutput output, string text) =>
        output.WriteParts(new OutputPart(text, ColorRole.Warning));
}
