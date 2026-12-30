using System.Globalization;
using Rhodium.Desktop.Automation;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;
using Rhodium.Vdb;

namespace Rhodium.Desktop.Vdb;

/// <summary>
/// The windows apps have open, as a computer that's connected reads and uses them. It lasts for one visit to the desktop, and is for
/// between frames.
/// </summary>
/// <remarks>
/// It only reaches apps' windows, their shell screens, the desktop, their alerts, and their drawers. The menu bar, the panel, and what the system asks for itself, such as
/// whether to trust another computer, are left to whoever is there.
/// </remarks>
public sealed class VdbWindows
{
    /// <summary>
    /// The most that can be typed with one message. Each letter is a key press that its app can hear of, and the desktop waits for them
    /// all, so a longer text is sent in parts.
    /// </summary>
    public const int MostTyped = 200;

    private readonly DesktopSession session;
    private readonly WindowManager windows;
    private readonly DesktopHands hands;
    private readonly DesktopCamera camera;

    /// <param name="clock">The time since the desktop opened, as its frames have it.</param>
    public VdbWindows(DesktopSession session, WindowManager windows, ITypeface typeface, Func<TimeSpan> clock)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(typeface);
        ArgumentNullException.ThrowIfNull(clock);
        this.session = session;
        this.windows = windows;
        camera = new DesktopCamera(session, typeface);

        // The desktop's own next frame draws what this one changed.
        hands = new DesktopHands(session, (x, y, isButtonDown, keys) =>
            windows.NeedsDrawing |= session.Update(new DesktopInput(x, y, isButtonDown, keys, clock())));
    }

    /// <summary>The commands <see cref="Do"/> knows.</summary>
    public static IReadOnlyList<string> Commands { get; } =
        ["windows", "snapshot", "picture", "press", "fill", "append", "type", "choose", "open", "slide", "click", "key"];

    /// <summary>Does one of <see cref="Commands"/>. Each but <c>windows</c> starts with a window's number, or <c>front</c>.</summary>
    public VdbAnswer Do(string command, string argument, string text)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(argument);
        ArgumentNullException.ThrowIfNull(text);
        try
        {
            var (which, rest) = Split(argument);
            switch (command)
            {
                case "windows":
                    return VdbAnswer.With(WindowReport.List(Reachable(), windows, Front));
                case "snapshot":
                    var seen = Find(which);
                    return VdbAnswer.With(WindowReport.Describe(seen, windows, seen == Front));
                case "picture":
                    return VdbAnswer.With(camera.Take(which == "screen" ? null : Find(which)));
                default:
                    Use(command, Find(which), rest, text);
                    return VdbAnswer.Done;
            }
        }
        catch (WindowUseException refused)
        {
            return VdbAnswer.Refused(refused.Message);
        }
    }

    // The one an app has in front, whatever the system has over it.
    private DesktopWindow? Front => session.Focused is { App: not null } focused ? focused : windows.Windows.LastOrDefault(IsReachable) ?? windows.Desktop;

    private static bool IsReachable(DesktopWindow window) => window.App is not null && window.Kind is DocumentKind.Window or DocumentKind.Shell or DocumentKind.Drawer;

    // The front one first, and the minimized ones last.
    private IEnumerable<DesktopWindow> Reachable()
    {
        var front = Front;
        return ((DesktopWindow?[])[front, windows.Drawer, .. windows.Windows.Reverse(), .. windows.Minimized.Reverse(), windows.Desktop])
            .OfType<DesktopWindow>().Where(IsReachable).Distinct();
    }

    private DesktopWindow Find(string which)
    {
        if (which == "front")
            return Front ?? throw new WindowUseException("no app has a window open");
        if (!int.TryParse(which, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
            throw new WindowUseException($"\"{which}\" isn't a window's number, or front");
        return Reachable().FirstOrDefault(window => window.Id == id) ?? throw new WindowUseException($"there's no window {id}");
    }

    private void Use(string command, DesktopWindow window, string argument, string text)
    {
        // What's asked for is checked before anything moves.
        if (command is "fill" or "append" or "type" && text.Length > MostTyped)
            throw new WindowUseException($"no more than {MostTyped} characters can be typed at once");
        if (session.IsButtonDown)
            throw new WindowUseException("someone there is holding the mouse button down");
        if (session.GoTo(window, keepsChoices: command is "key" or "type") is { } problem)
            throw new WindowUseException(problem);

        WindowUser user = new(window, hands);
        switch (command)
        {
            case "press":
                user.Press(argument);
                break;
            case "fill":
                user.Fill(argument, text);
                break;
            case "append":
                user.Append(argument, text);
                break;
            case "type":
                hands.Type(text);
                break;
            case "choose":
            case "open":
                user.Choose(argument, text, opens: command == "open");
                break;
            case "slide":
                var (value, slider) = Split(argument);
                user.Slide(slider, double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                    ? number
                    : throw new WindowUseException($"\"{value}\" isn't a number"));
                break;
            case "click":
                var (across, others) = Split(argument);
                var (down, region) = Split(others);
                user.ClickAt(region, Whole(across), Whole(down));
                break;
            case "key":
                if (!session.IsForWindow(KeyNames.Read(argument)))
                    throw new WindowUseException($"{argument} isn't for a window");
                hands.Press(argument);
                break;
            default:
                throw new WindowUseException($"Rhodium doesn't know {command}");
        }
    }

    private static int Whole(string text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
        ? number
        : throw new WindowUseException($"\"{text}\" isn't a whole number of pixels");

    private static (string First, string Others) Split(string text)
    {
        var space = text.IndexOf(' ');
        return space < 0 ? (text, "") : (text[..space], text[(space + 1)..]);
    }
}
