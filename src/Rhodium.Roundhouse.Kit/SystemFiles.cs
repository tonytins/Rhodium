using Rhodium.Kernel.Desktop;
using Rhodium.Desktop;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Interface.Strings;

namespace Rhodium.Roundhouse;

/// <summary>Rhodium's own files, which come with Roundhouse: its fonts, its words, and its wallpapers.</summary>
/// <param name="report">Hears about one that couldn't be read.</param>
public sealed class SystemFiles(Action<string> report)
{
    private readonly PngLoader loader = new(report);
    private readonly Dictionary<(int, int, bool), Picture?> wallpapers = [];

    /// <summary>Where they are.</summary>
    public SystemPaths Paths { get; } = new($"{AppContext.BaseDirectory.Replace('\\', '/').TrimEnd('/')}/rootfs");

    /// <summary>The system's font, with the letters Rhodium draws.</summary>
    /// <exception cref="InvalidOperationException">It can't be read, so nothing can be drawn.</exception>
    public ITypeface Typeface => field ??= LoadTypeface();

    /// <summary>The desktop's own words.</summary>
    public DesktopText Text => field ??= new DesktopText(StringTables.Shared(Paths.Strings), report);

    public Picture? LoadPicture(string path) => loader.Load(path);

    /// <summary>The usual wallpaper on a screen, or <see langword="null"/> when it can't be read, which has been reported.</summary>
    public Picture? Wallpaper(int width, int height, Appearance appearance)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        if (wallpapers.TryGetValue((width, height, appearance.IsDark), out var kept))
            return kept;
        Backdrop backdrop = new(new Wallpapers(Paths.Wallpapers, LoadPicture, report));
        backdrop.Prepare(new DesktopLook(appearance), width, height);
        return wallpapers[(width, height, appearance.IsDark)] = backdrop.Picture;
    }

    private CosmosTypeface LoadTypeface()
    {
        CosmosTypeface typeface = new(Paths.InterfaceFont, Paths.MonospaceFont, report);
        return typeface.Load() is { } problem ? throw new InvalidOperationException(problem) : typeface;
    }
}
