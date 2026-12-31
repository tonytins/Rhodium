using Rhodium.Airo.Projects;

namespace Rhodium.Roundhouse.Projects;

/// <summary>A file in a project.</summary>
/// <param name="Path">Where it is, from the project's folder, with <c>/</c> between folders, such as <c>App/Lua/main.lua</c>.</param>
public sealed record ProjectFile(string Path)
{
    /// <summary>The most that are listed, so a project with something enormous in it can still be opened.</summary>
    public const int Most = 2000;

    private static readonly HashSet<string> NotText = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".ico", ".qoi", ".ttf", ".otf", ".wav", ".mp3", ".ogg", ".zip",
    };

    public string Folder => Path.LastIndexOf('/') is > 0 and var at ? Path[..at] : "";

    public string Name => Path[(Path.LastIndexOf('/') + 1)..];

    /// <summary>Whether it's text, which is all that can be worked on here.</summary>
    public bool IsText => !NotText.Contains(System.IO.Path.GetExtension(Name));

    /// <summary>What's in a project's <c>App</c> and <c>Tests</c>, a folder at a time. What starts with a dot is the computer's own.</summary>
    /// <exception cref="IOException">They can't be listed.</exception>
    /// <exception cref="UnauthorizedAccessException">They can't be listed.</exception>
    public static IReadOnlyList<ProjectFile> In(AppProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        List<ProjectFile> found = [];
        foreach (var folder in (ReadOnlySpan<string>)[project.AppFolder, project.TestsFolder])
        {
            DirectoryInfo top = new(folder);
            if (top.Exists)
                Add(found, top, top.Name);
        }

        return found;
    }

    private static void Add(List<ProjectFile> found, DirectoryInfo folder, string path)
    {
        foreach (var file in folder.EnumerateFiles().Where(file => !file.Name.StartsWith('.')).OrderBy(file => file.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (found.Count >= Most)
                return;
            found.Add(new ProjectFile($"{path}/{file.Name}"));
        }

        // A link to a folder could lead back up here.
        foreach (var inner in folder.EnumerateDirectories().Where(inner => !inner.Name.StartsWith('.') && inner.LinkTarget is null).OrderBy(inner => inner.Name, StringComparer.OrdinalIgnoreCase))
            Add(found, inner, $"{path}/{inner.Name}");
    }
}
