using Rhodium.Interface;

namespace Rhodium.Desktop.Look;

/// <summary>One thing that can be changed about how the desktop looks.</summary>
/// <param name="Name">What the <c>appearance</c> command and apps call it.</param>
/// <param name="Now">What it is, as it's written.</param>
/// <param name="Choices">What it can be. The accent can also be any colour.</param>
/// <param name="With">Gives how the desktop would look, or <see langword="null"/> when it can't be that.</param>
public sealed record LookSetting(string Name, string Now, IReadOnlyList<string> Choices, Func<string, Appearance?> With);

/// <summary>
/// How the desktop looks, and everything about it that can be changed. The <c>appearance</c> command and Settings both ask here, so
/// neither can do something the other can't. It lasts until the system restarts.
/// </summary>
public sealed class LookSettings(Wallpapers wallpapers)
{
    /// <summary>What a wallpaper is when there isn't one.</summary>
    public const string NoWallpaper = "none";

    /// <summary>What was chosen. The desktop looks at it in each frame, so a change made in a window shows at once.</summary>
    public Appearance Current { get; private set; } = new();

    /// <summary>The pictures there are to choose from.</summary>
    public Wallpapers Wallpapers { get; } = wallpapers ?? throw new ArgumentNullException(nameof(wallpapers));

    /// <summary>Every setting, as it is now.</summary>
    public IReadOnlyList<LookSetting> All() =>
    [
        Either("theme", Current.IsDark, "dark", "light", isDark => Current with { IsDark = isDark }),
        new("accent", NameOf(Current.Accent), [.. Accent.ReadyMade.Select(accent => accent.Name)],
            value => FindAccent(value) is { } color ? Current with { Accent = color } : null),
        new("wallpaper", Current.Wallpaper ?? NoWallpaper, [.. Wallpapers.Names(), NoWallpaper], FindWallpaper),
        Either("pinstripes", Current.HasPinstripes, "on", "off", isOn => Current with { HasPinstripes = isOn }),
        Either("corners", Current.HasSquareCorners, "square", "round", isSquare => Current with { HasSquareCorners = isSquare }),
        Either("transparency", Current.HasTransparency, "on", "off", isOn => Current with { HasTransparency = isOn }),
        Either("menubar", Current.HasGlassMenuBar, "glass", "solid", isGlass => Current with { HasGlassMenuBar = isGlass }),
        Either("motion", Current.HasMotion, "on", "off", isOn => Current with { HasMotion = isOn }),
    ];

    /// <summary>A setting by its name, in any case, or <see langword="null"/>.</summary>
    public LookSetting? Find(string name) => All().FirstOrDefault(setting => Is(name, setting.Name));

    /// <summary>Changes a setting to something it can be.</summary>
    /// <returns>Whether it can be that.</returns>
    public bool Set(LookSetting setting, string value)
    {
        ArgumentNullException.ThrowIfNull(setting);
        ArgumentNullException.ThrowIfNull(value);
        if (setting.With(value) is not { } changed)
            return false;
        Current = changed;
        return true;
    }

    /// <summary>Puts everything back as it was at first but the wallpaper, which is chosen somewhere else.</summary>
    public void Restore() => Current = new Appearance { Wallpaper = Current.Wallpaper };

    private static LookSetting Either(string name, bool now, string yes, string no, Func<bool, Appearance> with) =>
        new(name, now ? yes : no, [yes, no], value => Is(value, yes) ? with(true) : Is(value, no) ? with(false) : null);

    private static bool Is(string typed, string word) => typed.Equals(word, StringComparison.OrdinalIgnoreCase);

    private Appearance? FindWallpaper(string value)
    {
        if (Is(value, NoWallpaper))
            return Current with { Wallpaper = null };
        return Wallpapers.Names().FirstOrDefault(name => Is(value, name)) is { } name ? Current with { Wallpaper = name } : null;
    }

    private static Color? FindAccent(string value)
    {
        foreach (var (name, color) in Accent.ReadyMade)
        {
            if (Is(value, name))
                return color;
        }

        // A colour that's pasted or typed is often missing its mark.
        var written = value.StartsWith('#') ? value : $"#{value}";
        return Color.TryParse(written, out var custom) && custom.Alpha == 255 ? custom : null;
    }

    private static string NameOf(Color accent)
    {
        foreach (var (name, color) in Accent.ReadyMade)
        {
            if (color == accent)
                return name;
        }

        return accent.ToString();
    }
}
