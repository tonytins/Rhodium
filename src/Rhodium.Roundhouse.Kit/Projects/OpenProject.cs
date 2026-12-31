using Rhodium.Airo.Projects;
using Rhodium.Roundhouse.Documents;
using Rhodium.Roundhouse.Files;
using Rhodium.Roundhouse.Interfaces;

namespace Rhodium.Roundhouse.Projects;

/// <summary>
/// What someone is working on: an app's project with the files that have been opened in it, or an interface by itself. A file that's been opened
/// keeps its undo until the project is closed.
/// </summary>
public sealed class OpenProject
{
    private readonly SystemFiles system;
    private readonly Dictionary<string, OpenDocument> documents = new(StringComparer.Ordinal);

    private OpenProject(AppProject? project, SystemFiles system)
    {
        (Project, this.system) = (project, system);
        LookAtFiles();
        LookForInfo();
    }

    /// <summary>The app's project, or <see langword="null"/> for a file by itself.</summary>
    public AppProject? Project { get; }

    /// <summary>What's shown now.</summary>
    public OpenDocument Current { get; private set; } = null!;

    /// <summary>The project's files.</summary>
    public IReadOnlyList<ProjectFile> Files { get; private set; } = [];

    /// <summary>What the app is, or <see langword="null"/> when there's no project, or it has no <c>Info.xml</c> that can be opened.</summary>
    public OpenInfo? Info { get; private set; }

    /// <summary>What people call the app, or the file.</summary>
    public string Name => Project is null ? Path.GetFileName(Location) : Info?.Info?["name"] is { } name && !string.IsNullOrWhiteSpace(name) ? name.Trim() : Project.Name;

    /// <summary>Where it is: the project's folder, or the file.</summary>
    public string Location => Project?.Root ?? Current.File.Path;

    /// <summary>Every file that's been opened, with the one that's shown first.</summary>
    public IEnumerable<OpenDocument> Documents => documents.Values.OrderByDescending(document => document == Current);

    /// <summary>A mistake in a file that's been opened, which has to go before the app can be tested or run.</summary>
    public (OpenDocument Document, TextMistake Mistake)? Trouble =>
        Documents.FirstOrDefault(document => document.Mistake is not null) is { Mistake: { } mistake } document ? (document, mistake) : null;

    /// <summary>Opens a project by its folder, or a file with the project it's in.</summary>
    /// <exception cref="OpenFileException">It can't be, with why.</exception>
    public static OpenProject Open(string path, SystemFiles system)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(system);
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var folder = FolderAround(path);
        if (folder is null && Directory.Exists(path))
            throw new OpenFileException(Words.With("notProject", Path.GetFileName(path)));

        try
        {
            OpenProject opened = new(folder is null ? null : AppProject.Open(folder), system);

            // Only text is worked on, so a picture opens the project it's in.
            var file = File.Exists(path) && new ProjectFile(Path.GetFileName(path)).IsText || folder is null ? path : opened.First();
            opened.Turn(file);
            return opened;
        }
        catch (Exception exception) when (exception is ProjectException or IOException or UnauthorizedAccessException)
        {
            throw new OpenFileException(exception.Message, exception);
        }
    }

    /// <summary>Shows a file, opening it if it hasn't been.</summary>
    /// <param name="path">A full path.</param>
    /// <exception cref="OpenFileException">It can't be worked on. What was shown still is.</exception>
    public OpenDocument Turn(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (!documents.TryGetValue(path, out var document))
            documents[path] = document = OpenOne(path);
        return Current = document;
    }

    /// <summary>The full path of one of the project's files.</summary>
    public string PathOf(ProjectFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return Path.Combine(Project!.Root, file.Path.Replace('/', Path.DirectorySeparatorChar));
    }

    /// <summary>The project's file that's shown, or <see langword="null"/> when it isn't one of them any more.</summary>
    public ProjectFile? CurrentFile => Files.FirstOrDefault(file => PathOf(file) == Current.File.Path);

    /// <summary>Looks for files that have come or gone. One that's gone is let go unless it's shown or not saved, so a mistake in it stops nothing.</summary>
    /// <returns>Whether any have.</returns>
    public bool LookAtFiles()
    {
        if (Project is null)
            return false;
        foreach (var (path, _) in documents.Where(one => one.Value != Current && one.Value.File is { IsMissing: true, IsSaved: true }).ToList())
            documents.Remove(path);
        if (Info is not null && !documents.ContainsKey(Info.File.Path))
            Info = null;

        IReadOnlyList<ProjectFile> now;
        try
        {
            now = ProjectFile.In(Project);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // It's being moved about, or its drive has gone. What's open is still here, and there's another look soon.
            return false;
        }

        if (now.SequenceEqual(Files))
            return false;
        Files = now;
        LookForInfo();
        return true;
    }

    private static string? FolderAround(string path)
    {
        for (var folder = path; folder is not null; folder = Path.GetDirectoryName(folder))
        {
            if (folder.EndsWith(AppProject.Extension, StringComparison.OrdinalIgnoreCase) && Path.GetFileNameWithoutExtension(folder).Length > 0 && Directory.Exists(folder))
                return folder;
        }

        return null;
    }

    // It's kept open from the start, since a mistake in it stops everything, whatever is shown.
    private void LookForInfo()
    {
        if (Project is null || Info is not null || !File.Exists(OpenInfo.PathIn(Project)))
            return;
        try
        {
            Info = OpenInfo.Open(Project);
            documents[Info.File.Path] = Info;
        }
        catch (OpenFileException)
        {
            // Choosing it in the list says why.
        }
    }

    // What someone most likely came to see.
    private string First()
    {
        var resources = Files.Where(file => file.Folder == "App/Resources" && file.Name.EndsWith(".uix", StringComparison.OrdinalIgnoreCase)).ToList();
        var first = resources.Find(file => file.Name == "main.uix") ?? resources.FirstOrDefault()
            ?? Files.FirstOrDefault(file => file.Path == "App/Lua/main.lua") ?? Files.FirstOrDefault(file => file.IsText);
        return first is null ? throw new OpenFileException(Words.With("projectIsEmpty", Project!.Name)) : PathOf(first);
    }

    private OpenDocument OpenOne(string path)
    {
        if (Project is not null && path == OpenInfo.PathIn(Project))
            return Info = OpenInfo.Open(Project);
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".uix" => OpenInterface.Open(path, system),
            ".lua" => OpenCode.Open(path),
            _ => OpenDocument.OpenText(path),
        };
    }
}
