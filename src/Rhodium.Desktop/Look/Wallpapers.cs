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

    // Each takes as much memory as the screen, and reading one takes more. There are four that come with Rhodium.
    private const int MostKept = 4;
    private readonly List<(string Name, Picture Picture)> kept = [];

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

    /// <summary>
    /// Reads one, and makes it cover a screen. The last few are kept, so going back to one doesn't need the memory to read it again.
    /// </summary>
    /// <returns><see langword="null"/> when it can't be read or made to fit, which has been reported.</returns>
    internal Picture? Read(string name, int width, int height)
    {
        try
        {
            if (kept.FindIndex(one => one.Name == name && (one.Picture.Width, one.Picture.Height) == (width, height)) is >= 0 and var index)
            {
                var found = kept[index];
                kept.RemoveAt(index);
                kept.Add(found);
                return found.Picture;
            }

            if (load(PathOf(name)) is not { } read)
                return null;
            var picture = BackgroundWork<Picture>.Apart(() => read.Covering(width, height));
            if (kept.Count == MostKept)
                kept.RemoveAt(0);
            kept.Add((name, picture));
            return picture;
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
