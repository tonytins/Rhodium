using Rhodium.Desktop.Drawing;
using Rhodium.Shell.Sessions;

namespace Rhodium.Desktop.Look;

/// <summary>The pictures that can go behind the windows: each PNG in a folder, called what its file is.</summary>
/// <param name="folder">The folder they're in.</param>
/// <param name="load">Reads one from its full path, or gives <see langword="null"/> when it can't, having said why.</param>
/// <param name="report">Hears about one that was read and still couldn't be used.</param>
/// <remarks>From VentureOS's WallpaperCatalog.</remarks>
public sealed class Wallpapers(string folder, Func<string, Picture?> load, Action<string> report)
{
    private const string Extension = ".png";

    /// <summary>What there is, by name. A folder that's missing has none.</summary>
    public IReadOnlyList<string> Names()
    {
        if (!Directory.Exists(folder))
            return [];
        List<string> names = [];
        foreach (var path in Directory.GetFiles(folder))
        {
            if (Path.GetExtension(path).Equals(Extension, StringComparison.OrdinalIgnoreCase))
                names.Add(Path.GetFileNameWithoutExtension(path));
        }

        names.Sort(StringComparer.OrdinalIgnoreCase);
        return names;
    }

    /// <summary>
    /// Where to read a picture from to show it among the others. That's its copy in <c>small/</c>, since reading four whole ones holds
    /// the desktop up for two seconds, or the picture itself when it has none.
    /// </summary>
    public string SmallPathOf(string name)
    {
        var small = $"{folder}/small/{name}{Extension}";
        return File.Exists(small) ? small : PathOf(name);
    }

    /// <summary>Reads one, and makes it cover a screen. It isn't kept, so ask once.</summary>
    /// <returns><see langword="null"/> when it can't be read or made to fit, which has been reported.</returns>
    internal Picture? Read(string name, int width, int height)
    {
        try
        {
            var picture = load(PathOf(name));
            return BackgroundWork<Picture?>.Apart(() => picture?.Covering(width, height));
        }
        catch (Exception exception)
        {
            Report(name, exception);
            return null;
        }
    }

    /// <summary>Says why one couldn't be used. The desktop does without it sooner than close over it.</summary>
    internal void Report(string name, Exception exception) =>
        report($"{PathOf(name)} couldn't be used as the wallpaper: {exception.Message}");

    private string PathOf(string name) => $"{folder}/{name}{Extension}";
}
