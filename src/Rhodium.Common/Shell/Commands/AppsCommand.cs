using Rhodium.Bundles;

namespace Rhodium.Shell.Commands;

/// <summary>Lists the system's apps, then the added ones, and which are open.</summary>
internal sealed class AppsCommand(AppManager apps, SystemPaths paths) : IShellCommand
{
    public string Name => "apps";
    public string Summary => "List the apps, and which are open.";
    public string Usage => "apps";
    public int MinArguments => 0;
    public int MaxArguments => 0;

    public void Execute(ShellContext context, IReadOnlyList<string> arguments)
    {
        var output = context.Output;
        var listings = apps.Available();
        if (listings.Count == 0)
            output.WriteLine($"There are no apps in {paths.Apps} or {paths.UserApps}.");

        var width = 0;
        foreach (var listing in listings)
            width = Math.Max(width, listing.Bundle?.Name.Length ?? 0);

        foreach (var listing in listings)
        {
            if (listing.Bundle is not { } bundle)
            {
                output.WriteWarning($"{listing.Folder}: {listing.Problem}");
                continue;
            }

            var from = listing.IsUser ? "user" : "system";
            var state = apps.IsOpen(bundle.Identifier) ? "open" : "";
            output.WriteLine($"{bundle.Name.PadRight(width)}  {bundle.Version ?? "",-8}  {from,-6}  {state}".TrimEnd());
        }

        // An app opened by its path is in neither folder.
        foreach (var running in apps.Running)
        {
            var path = running.Bundle.Path;
            if (!ShellPaths.IsWithin(path, paths.Apps) && !ShellPaths.IsWithin(path, paths.UserApps))
                output.WriteLine($"{running.Bundle.Name} (from {path})  open");
        }
    }
}
