using Rhodium.Airo.Projects;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Previews;
using Rhodium.Interface.Strings;
using Rhodium.Interface.Xml;
using Rhodium.Scripting;

namespace Rhodium.Roundhouse.Interfaces;

/// <summary>
/// What an interface's file belongs to, which decides its words and its pictures: an app's project, or, for one by itself, the system.
/// </summary>
public sealed class InterfaceHome
{
    private readonly SystemFiles system;
    private readonly string file;
    private readonly Dictionary<string, (DateTime Written, Picture? Picture)> pictures = new(StringComparer.Ordinal);

    private long stamp;

    private InterfaceHome(SystemFiles system, string file, AppProject? project)
    {
        (this.system, this.file, Project) = (system, file, project);
        HasChanged();
    }

    /// <summary>The project it's in, or <see langword="null"/>.</summary>
    public AppProject? Project { get; }

    /// <summary>Finds what a file belongs to. Only what's in an app's resources is the app's.</summary>
    /// <param name="path">The interface's file, as a full path.</param>
    public static InterfaceHome Of(string path, SystemFiles system)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(system);
        for (var folder = Path.GetDirectoryName(path); folder is not null; folder = Path.GetDirectoryName(folder))
        {
            if (!folder.EndsWith(AppProject.Extension, StringComparison.OrdinalIgnoreCase))
                continue;
            var resources = Path.Combine(folder, "App", "Resources") + Path.DirectorySeparatorChar;
            if (path.StartsWith(resources, StringComparison.Ordinal) && Path.GetFileNameWithoutExtension(folder).Length > 0)
                return new InterfaceHome(system, path, AppProject.Open(folder));
        }

        return new InterfaceHome(system, path, project: null);
    }

    /// <summary>Its words, read again each time, since someone may be changing them too.</summary>
    public StringTables OpenStrings() => Project is null
        ? StringTables.Shared(system.Paths.Strings)
        : new StringTables(Resources, system.Paths.Strings);

    /// <summary>Whose it is, as its <c>Info.xml</c> has it now.</summary>
    public PreviewOwner Owner
    {
        get
        {
            if (Project is null)
                return new PreviewOwner(Path.GetFileNameWithoutExtension(file)) { IsSystem = true };
            var info = ReadInfo();
            return new PreviewOwner(info?["name"] is { } name && !string.IsNullOrWhiteSpace(name) ? name : Project.Name) { HasDesktop = info?["desktop"] == "true" };
        }
    }

    /// <summary>Finds a picture by the path a document gives, or gives <see langword="null"/>. One that has changed is read again.</summary>
    public Picture? FindPicture(string path)
    {
        // One with a full path is somewhere on Rhodium, which isn't here.
        if (Project is null || !SystemDirectory.IsValidPath(path))
            return null;
        var full = Path.Combine(Resources, path);
        var written = File.GetLastWriteTimeUtc(full);
        if (!pictures.TryGetValue(full, out var kept) || kept.Written != written)
            pictures[full] = kept = (written, system.LoadPicture(full));
        return kept.Picture;
    }

    /// <summary>Whether its words, its pictures, or its <c>Info.xml</c> have changed since this was last asked, so it should be drawn again.</summary>
    public bool HasChanged()
    {
        var now = Project is null ? 0 : Stamp();
        var changed = now != stamp;
        stamp = now;
        return changed;
    }

    private long Stamp()
    {
        try
        {
            var sum = File.GetLastWriteTimeUtc(Path.Combine(Project!.AppFolder, "Info.xml")).Ticks;
            foreach (var one in new DirectoryInfo(Resources).EnumerateFiles())
            {
                // The interface has its own way of noticing.
                if (one.FullName != file)
                    sum = unchecked((sum * 31) + one.LastWriteTimeUtc.Ticks + one.Name.GetHashCode(StringComparison.Ordinal));
            }

            return sum;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return -1;
        }
    }

    private string Resources => Path.Combine(Project!.AppFolder, "Resources");

    // It may be half typed. The interface can still be shown without it.
    private FlatXmlElement? ReadInfo()
    {
        try
        {
            return FlatXml.Load(Path.Combine(Project!.AppFolder, "Info.xml")).Children.FirstOrDefault(child => child.Name == "Info");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FlatXmlException)
        {
            return null;
        }
    }
}
