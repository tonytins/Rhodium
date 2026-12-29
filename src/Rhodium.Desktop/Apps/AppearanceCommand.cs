using Rhodium.Desktop.Look;
using Rhodium.Interface;
using Rhodium.Shell;

namespace Rhodium.Desktop.Apps;

/// <summary>Shows how the desktop looks, or changes it. It lasts until the system restarts.</summary>
public sealed class AppearanceCommand(Wallpapers wallpapers) : IShellCommand
{
    private const string None = "none";

    /// <summary>What was chosen. The desktop looks at it in each frame, so a change made in a window shows at once.</summary>
    public Appearance Current { get; private set; } = new();

    public string Name => "appearance";
    public string Summary => "Show or change how the desktop looks.";
    public string Usage => "appearance [<setting> <value>]";
    public int MinArguments => 0;
    public int MaxArguments => 2;

    public void Execute(ShellContext context, IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Count == 0)
        {
            Show(context.Output);
            return;
        }

        // What the theme can be says which setting it is, so its name can be left out.
        var name = arguments[0];
        var value = arguments.Count > 1 ? arguments[1] : null;
        if (value is null && Is(name, "light", "dark"))
            (name, value) = ("theme", name);

        if (Settings().FirstOrDefault(setting => Is(name, setting.Name)) is not { } found)
            context.Output.WriteWarning($"appearance: there's no setting called {name}. They are {string.Join(", ", Settings().Select(setting => setting.Name))}.");
        else if (value is null)
            context.Output.WriteLine($"{found.Name} is {found.Now}. It can be {found.Choices}.");
        else if (found.With(value) is { } changed)
            Current = changed;
        else
            context.Output.WriteWarning($"appearance: {found.Name} can't be {value}. It can be {found.Choices}.");
    }

    private sealed record Setting(string Name, string Now, string Choices, Func<string, Appearance?> With);

    private Setting[] Settings() =>
    [
        Either("theme", Current.IsDark, "dark", "light", isDark => Current with { IsDark = isDark }),
        new("accent", NameOf(Current.Accent), $"{string.Join(", ", Accent.ReadyMade.Select(accent => accent.Name))}, or a colour such as #1B66CE",
            value => FindAccent(value) is { } color ? Current with { Accent = color } : null),
        new("wallpaper", Current.Wallpaper ?? None, string.Join(", ", [.. wallpapers.Names(), None]), FindWallpaper),
        Either("pinstripes", Current.HasPinstripes, "on", "off", isOn => Current with { HasPinstripes = isOn }),
        Either("corners", Current.HasSquareCorners, "square", "round", isSquare => Current with { HasSquareCorners = isSquare }),
        Either("transparency", Current.HasTransparency, "on", "off", isOn => Current with { HasTransparency = isOn }),
        Either("menubar", Current.HasGlassMenuBar, "glass", "solid", isGlass => Current with { HasGlassMenuBar = isGlass }),
        Either("motion", Current.HasMotion, "on", "off", isOn => Current with { HasMotion = isOn }),
    ];

    private static Setting Either(string name, bool now, string yes, string no, Func<bool, Appearance> with) =>
        new(name, now ? yes : no, $"{yes} or {no}", value => Is(value, yes) ? with(true) : Is(value, no) ? with(false) : null);

    private static bool Is(string typed, params string[] words) => words.Contains(typed, StringComparer.OrdinalIgnoreCase);

    private void Show(IShellOutput output)
    {
        foreach (var setting in Settings())
            output.WriteLine($"{setting.Name,-14}{setting.Now,-10}{setting.Choices}");
    }

    private Appearance? FindWallpaper(string value)
    {
        if (Is(value, None))
            return Current with { Wallpaper = null };
        return wallpapers.Names().FirstOrDefault(name => Is(value, name)) is { } name ? Current with { Wallpaper = name } : null;
    }

    private static Color? FindAccent(string value)
    {
        foreach (var (name, color) in Accent.ReadyMade)
        {
            if (Is(value, name))
                return color;
        }

        return Color.TryParse(value, out var custom) && custom.Alpha == 255 ? custom : null;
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
