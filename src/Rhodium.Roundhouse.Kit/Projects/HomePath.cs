namespace Rhodium.Roundhouse.Projects;

/// <summary>Paths as people write them, with <c>~</c> for their own folder.</summary>
public static class HomePath
{
    private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary>A full path, shortened when it's in the person's own folder.</summary>
    public static string Short(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (Home.Length == 0 || !path.StartsWith(Home, StringComparison.Ordinal))
            return path;
        return path.Length == Home.Length ? "~" : path[Home.Length] == Path.DirectorySeparatorChar ? $"~{path[Home.Length..]}" : path;
    }

    /// <summary>The full path of what someone typed, or <see langword="null"/> when it isn't a path from the top or from <c>~</c>.</summary>
    public static string? Full(string typed)
    {
        ArgumentNullException.ThrowIfNull(typed);
        typed = typed.Trim();
        if (typed == "~" || typed.StartsWith("~/", StringComparison.Ordinal) || typed.StartsWith("~\\", StringComparison.Ordinal))
            typed = Home + typed[1..];
        try
        {
            return Path.IsPathFullyQualified(typed) ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(typed)) : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
