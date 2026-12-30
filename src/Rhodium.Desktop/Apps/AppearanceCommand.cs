using Rhodium.Desktop.Look;
using Rhodium.Shell;

namespace Rhodium.Desktop.Apps;

/// <summary>Shows how the desktop looks, or changes it. It lasts until the system restarts.</summary>
public sealed class AppearanceCommand(LookSettings settings) : IShellCommand
{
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
            foreach (var setting in settings.All())
                context.Output.WriteLine($"{setting.Name,-14}{setting.Now,-10}{Allowed(setting)}");
            return;
        }

        // What the theme can be says which setting it is, so its name can be left out.
        var name = arguments[0];
        var value = arguments.Count > 1 ? arguments[1] : null;
        if (value is null && name.ToLowerInvariant() is "light" or "dark")
            (name, value) = ("theme", name);

        if (settings.Find(name) is not { } found)
            context.Output.WriteWarning($"appearance: there's no setting called {name}. They are {string.Join(", ", settings.All().Select(setting => setting.Name))}.");
        else if (value is null)
            context.Output.WriteLine($"{found.Name} is {found.Now}. It can be {Allowed(found)}.");
        else if (!settings.Set(found, value))
            context.Output.WriteWarning($"appearance: {found.Name} can't be {value}. It can be {Allowed(found)}.");
    }

    private static string Allowed(LookSetting setting) => setting.Name switch
    {
        "accent" => $"{string.Join(", ", setting.Choices)}, or a colour such as #1B66CE",
        "wallpaper" => string.Join(", ", setting.Choices),
        _ => string.Join(" or ", setting.Choices),
    };
}
