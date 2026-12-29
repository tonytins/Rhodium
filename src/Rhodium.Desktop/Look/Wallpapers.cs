using Rhodium.Desktop.Drawing;

namespace Rhodium.Desktop.Look;

/// <summary>The pictures that can go behind the windows: each PNG in a folder, called what its file is.</summary>
/// <param name="folder">The folder they're in.</param>
/// <param name="load">Reads one from its full path, or gives <see langword="null"/> when it can't, having said why.</param>
/// <remarks>From VentureOS's WallpaperCatalog.</remarks>
public sealed class Wallpapers(string folder, Func<string, Picture?> load)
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

    /// <summary>Reads the one that was chosen and makes it cover a screen. It isn't kept, so ask once.</summary>
    /// <returns><see langword="null"/> when none was chosen, or it can't be read, and the plain backdrop shows.</returns>
    public Picture? For(DesktopLook look, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(look);
        return look.Appearance.Wallpaper is { } name
            ? load($"{folder}/{name}{Extension}")?.Covering(width, height, look.Backdrop, look.Veil)
            : null;
    }
}
