using Rhodium.Desktop.Look;
using Rhodium.Interface;
using Rhodium.Shell;

namespace Rhodium.Desktop.Apps;

/// <summary>Shows how the desktop looks, or changes it. It lasts until the system restarts.</summary>
public sealed class AppearanceCommand : IShellCommand
{
    /// <summary>What was chosen, which the desktop reads each time it opens.</summary>
    public Appearance Current { get; private set; } = new();

    public string Name => "appearance";
    public string Summary => "Show or change how the desktop looks.";
    public string Usage => "appearance [light | dark | accent <name or #RRGGBB> | pinstripes <on or off>]";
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

        var setting = arguments[0].ToLowerInvariant();
        var value = arguments.Count > 1 ? arguments[1].ToLowerInvariant() : null;
        switch (setting, value)
        {
            case ("light" or "dark", null):
                Current = Current with { IsDark = setting == "dark" };
                break;
            case ("pinstripes", "on" or "off"):
                Current = Current with { HasPinstripes = value == "on" };
                break;
            case ("accent", not null) when FindAccent(value) is { } color:
                Current = Current with { Accent = color };
                break;
            case ("accent", not null):
                context.Output.WriteLine($"appearance: {arguments[1]} isn't an accent. They are {Names()}, or a colour such as #1B66CE.");
                break;
            default:
                context.Output.WriteLine($"Usage: {Usage}");
                break;
        }
    }

    private void Show(IShellOutput output)
    {
        output.WriteLine($"Theme       {(Current.IsDark ? "dark" : "light")}");
        output.WriteLine($"Accent      {NameOf(Current.Accent)}");
        output.WriteLine($"Pinstripes  {(Current.HasPinstripes ? "on" : "off")}");
    }

    private static Color? FindAccent(string value)
    {
        foreach (var (name, color) in Accent.ReadyMade)
        {
            if (name == value)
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

    private static string Names() => string.Join(", ", Accent.ReadyMade.Select(accent => accent.Name));
}
