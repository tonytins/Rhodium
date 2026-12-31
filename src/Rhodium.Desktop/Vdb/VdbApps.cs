using System.Globalization;
using System.Text;
using Rhodium.Bundles;
using Rhodium.Desktop.Apps;
using Rhodium.Desktop.Automation;
using Rhodium.Desktop.Lock;
using Rhodium.Interface.Documents;
using Rhodium.Shell;
using Rhodium.Time;
using Rhodium.Vdb;

namespace Rhodium.Desktop.Vdb;

/// <summary>The desktop's apps, and what they've printed and said, as a computer that's connected reaches them.</summary>
/// <param name="appWindows">What opens apps, and brings them forward.</param>
/// <param name="output">Where apps write, and why one didn't open.</param>
/// <param name="screenLock">Whether the screen is locked, when nothing here can be reached.</param>
public sealed class VdbApps(SystemPaths paths, AppWindows appWindows, HeldOutput output, ScreenLock? screenLock = null) : IVdbHost
{
    /// <summary>Their windows, while the desktop shows.</summary>
    public VdbWindows? Windows { get; set; }

    public IReadOnlyList<string> Commands { get; } = [.. VdbWindows.Commands, "printed", "notifications"];

    public string? Refusal => screenLock is { IsLocked: true } ? ScreenLock.Refusal : null;

    public string IncomingFolder => paths.Incoming;

    public string AppsFolder => paths.UserApps;

    public bool IsSystemApp(string identifier) => appWindows.Opener.Available().Any(listing =>
        !listing.IsUser && string.Equals(listing.Bundle?.Identifier, identifier, StringComparison.OrdinalIgnoreCase));

    public string? CloseApp(string identifier)
    {
        if (!appWindows.Opener.IsOpen(identifier))
            return null;
        return Hear(heard => appWindows.Opener.CloseApp(identifier, heard));
    }

    /// <summary>Opens the user's copy, which is where apps are sent, before the system's.</summary>
    public string? Launch(string app)
    {
        var path = new[] { $"{paths.UserApps}/{app}", $"{paths.Apps}/{app}" }.FirstOrDefault(Directory.Exists);
        return path is null ? $"there's no {app}" : Hear(heard => appWindows.OpenOrRaise(path, "/", heard));
    }

    public VdbAnswer Do(string command, string argument, string text) => command switch
    {
        "printed" => VdbAnswer.With(string.Concat(output.Lines.Select(line => WindowReport.Quote(line) + "\n"))),
        "notifications" => VdbAnswer.With(Said()),
        _ => Windows?.Do(command, argument, text) ?? VdbAnswer.Refused("the desktop isn't showing"),
    };

    private string Said()
    {
        StringBuilder said = new();
        foreach (var notification in appWindows.Notifications.Kept)
        {
            said.Append(CultureInfo.InvariantCulture, $"{WindowReport.Quote(notification.App)}: {WindowReport.Quote(notification.Text)}");
            said.Append(notification.Time is { } time ? $", {WallClock.FormatShort(time)}\n" : "\n");
        }

        return said.ToString();
    }

    // Whoever is at the shell can read all of it later. The computer has asked, so it hears the first thing that went wrong.
    private string? Hear(Func<IShellOutput, bool> action)
    {
        Listener heard = new(output);
        if (action(heard))
            return null;
        var reason = heard.Problem ?? "it couldn't be done";
        foreach (var command in (string[])["open: ", "close: "])
        {
            if (reason.StartsWith(command, StringComparison.Ordinal))
                reason = reason[command.Length..];
        }

        return reason.TrimEnd('.');
    }

    // An app that opens goes on writing here, so it passes everything along.
    private sealed class Listener(HeldOutput output) : IColoredOutput
    {
        public string? Problem { get; private set; }

        public void WriteLine(string text) => output.WriteLine(text);

        public void WriteLine(IReadOnlyList<OutputPart> parts)
        {
            var text = string.Concat(parts.Select(part => part.Text));
            if (parts.Any(part => part.Role == ColorRole.Warning))
                Problem ??= text;
            output.WriteLine(text);
        }

        public void Clear() => output.Clear();
    }
}
