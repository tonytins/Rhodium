namespace Rhodium.Roundhouse.Projects;

/// <summary>What a new project or file may be called, so it can be kept on macOS, Linux, and Windows alike.</summary>
public static class FileNames
{
    /// <summary>The longest name given here.</summary>
    public const int Longest = 40;

    private const string Refused = "/\\:*?\"<>|";

    // Windows keeps these for itself, whatever follows a dot.
    private static readonly HashSet<string> Devices = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>Why a name that isn't empty can't be given, or <see langword="null"/>.</summary>
    public static string? WhyNot(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.FirstOrDefault(one => Refused.Contains(one, StringComparison.Ordinal)) is not '\0' and var refused)
            return Words.With("nameHas", $"{refused}");
        if (name.Any(char.IsControl))
            return Words.Of("nameHasControl");
        if (name.StartsWith('.'))
            return Words.Of("nameStartsWithDot");
        if (name.EndsWith('.'))
            return Words.Of("nameEndsWithDot");
        if (name.Length > Longest)
            return Words.With("nameTooLong", $"{Longest}");
        return Devices.Contains(name.Split('.')[0].Trim()) ? Words.With("nameIsWindows", name.Split('.')[0].Trim()) : null;
    }
}
