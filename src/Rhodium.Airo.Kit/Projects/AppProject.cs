using System.Text.RegularExpressions;
using Rhodium.Bundles;

namespace Rhodium.Airo.Projects;

/// <summary>Why a project can't be opened or built, in words for whoever is making the app.</summary>
public sealed class ProjectException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// The folder an app is made in, <c>Name.rproj</c>. Its <c>App/</c> becomes the <c>Contents/</c> of <c>Name.app</c>, and
/// its <c>Tests/</c> stays behind.
/// </summary>
/// <remarks>The kernel's <c>SystemFiles.targets</c> names the built-in apps' bundles after their folders in the same way.</remarks>
public sealed partial class AppProject
{
    /// <summary>What a project's folder ends with.</summary>
    public const string Extension = ".rproj";

    private AppProject(string root) => Root = root;

    /// <summary>The project's folder, as a full path.</summary>
    public string Root { get; }

    /// <summary>The folder's name without its extension, which the bundle gets too.</summary>
    public string Name => Path.GetFileNameWithoutExtension(Root);

    /// <summary>Where the app's files are.</summary>
    public string AppFolder => Path.Combine(Root, "App");

    /// <summary>Where its tests are, if it has any.</summary>
    public string TestsFolder => Path.Combine(Root, "Tests");

    /// <summary>Opens the project in a folder.</summary>
    /// <exception cref="ProjectException">It isn't a project with an app in it.</exception>
    public static AppProject Open(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        AppProject project = new(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)));
        if (!Directory.Exists(project.Root))
            throw new ProjectException($"There's no project at {project.Root}.");
        if (!project.Root.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) || project.Name.Length == 0)
            throw new ProjectException($"{project.Root} isn't a project. A project's folder is named like Dice{Extension}.");
        if (!Directory.Exists(project.AppFolder))
            throw new ProjectException($"{Path.GetFileName(project.Root)} has no App folder.");
        return project;
    }

    /// <summary>Builds the app into <c>Name.app</c>, and reads it back as the system would.</summary>
    /// <param name="folder">The folder to put it in, which is made if it isn't there.</param>
    /// <param name="replace">Whether an app that's there already is replaced. It's left alone if the new one can't be built.</param>
    /// <exception cref="ProjectException">There's one there already, or the system couldn't read the result.</exception>
    /// <exception cref="IOException">It couldn't be written.</exception>
    /// <exception cref="UnauthorizedAccessException">It couldn't be written.</exception>
    public Bundle Build(string folder, bool replace = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        folder = Path.GetFullPath(folder);
        var fileName = Name + Bundle.Extension;
        var target = Path.Combine(folder, fileName);
        if (IsWithin(folder, AppFolder))
            throw new ProjectException($"{fileName} can't be built inside the project's own App folder.");
        if (File.Exists(target))
            throw new ProjectException($"{target} is a file.");
        if (Directory.Exists(target) && !replace)
            throw new ProjectException($"There's already a {fileName} in {folder}.");

        // It's built beside where it goes, so it only appears there whole.
        var scratch = Path.Combine(folder, $".{Name}-{Guid.NewGuid():N}");
        try
        {
            var built = Path.Combine(scratch, fileName);
            FolderCopy.Copy(AppFolder, Path.Combine(built, "Contents"));
            Read(built);
            Swap(built, target, Path.Combine(scratch, "previous"));
            return Read(target);
        }
        finally
        {
            if (Directory.Exists(scratch))
                Directory.Delete(scratch, recursive: true);
        }
    }

    /// <summary>Copies the app and its tests, so what happens to these files from now on doesn't change what's done with the copy.</summary>
    /// <param name="folder">The folder to put the project's copy in.</param>
    /// <exception cref="IOException">It couldn't be copied.</exception>
    /// <exception cref="UnauthorizedAccessException">It couldn't be copied.</exception>
    public AppProject CopyTo(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        AppProject copy = new(Path.Combine(Path.GetFullPath(folder), Path.GetFileName(Root)));
        FolderCopy.Copy(AppFolder, copy.AppFolder);
        if (Directory.Exists(TestsFolder))
            FolderCopy.Copy(TestsFolder, copy.TestsFolder);
        return copy;
    }

    /// <summary>
    /// What the system said about the app, with the app's files named as they are in the project: <c>App/Lua/main.lua</c>
    /// for <c>Dice.app/Contents/Lua/main.lua</c>.
    /// </summary>
    public string WithFilesNamed(string words)
    {
        ArgumentNullException.ThrowIfNull(words);
        return CutName.Replace(words.Replace($"{Name}{Bundle.Extension}/Contents/", "App/", StringComparison.Ordinal), "App/");
    }

    // The start of a long name is lost, since Lua only keeps the last of it.
    [GeneratedRegex(@"\.\.\.[^:\n]{0,60}?/Contents/")]
    private static partial Regex CutName { get; }

    private static void Swap(string built, string target, string previous)
    {
        var hadOne = Directory.Exists(target);
        if (hadOne)
            Directory.Move(target, previous);
        try
        {
            Directory.Move(built, target);
        }
        catch when (hadOne)
        {
            Directory.Move(previous, target);
            throw;
        }
    }

    private static Bundle Read(string app)
    {
        try
        {
            return Bundle.Read(app.Replace('\\', '/'));
        }
        catch (BundleException exception)
        {
            throw new ProjectException(exception.Message, exception);
        }
    }

    private static bool IsWithin(string path, string folder)
    {
        var relative = Path.GetRelativePath(folder, path);
        return !Path.IsPathRooted(relative) && relative.Split(Path.DirectorySeparatorChar)[0] != "..";
    }
}
