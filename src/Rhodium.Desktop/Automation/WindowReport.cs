using System.Globalization;
using System.Text;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Automation;

/// <summary>
/// Puts windows into words, for something that can't see them: a line for each window, or for each control in one. The names are the
/// ones <see cref="WindowUser"/> takes.
/// </summary>
/// <remarks>
/// Everything an app wrote is in quotation marks, with its line breaks and its own marks escaped, so an app can't write something that
/// passes for a line of the report.
/// </remarks>
internal static class WindowReport
{
    /// <summary>The most characters given of one text. An app can hold far more than anything needs to read at once.</summary>
    public const int MostText = 4000;

    /// <summary>The most items given of one list. Those past it can still be chosen by name.</summary>
    public const int MostItems = 200;

    // Where a report stops, however much is in the window.
    private const int MostCharacters = 200_000;

    /// <summary>Says which windows are open.</summary>
    public static string List(IEnumerable<DesktopWindow> open, WindowManager windows, DesktopWindow? front)
    {
        StringBuilder report = new();
        foreach (var window in open)
            report.Append(Heading(window, windows, window == front)).Append('\n');
        return report.ToString();
    }

    /// <summary>Says what's in a window, and in its menus.</summary>
    public static string Describe(DesktopWindow window, WindowManager windows, bool isFront)
    {
        StringBuilder report = new();
        report.Append(Heading(window, windows, isFront)).Append('\n');
        var view = window.View;
        foreach (var element in view.Document.Elements)
        {
            if (view.IsShown(element) && Describe(window, element) is { } line)
                report.Append("- ").Append(line).Append(view.Focused == element ? ", has the keyboard" : "").Append('\n');
            if (view.IsShown(element) && element is ChoiceElement items)
                AddItems(report, view, items);
            if (report.Length > MostCharacters)
                return report.Append("There's more than this in the window.\n").ToString();
        }

        foreach (var menu in view.Document.Menus)
            AddMenu(report, view, menu, "");
        return report.ToString();
    }

    /// <summary>Puts quotation marks around what someone else wrote, so that it can't end them or start a line.</summary>
    public static string Quote(string text)
    {
        StringBuilder quoted = new(text.Length + 2);
        quoted.Append('"');
        foreach (var character in text)
        {
            _ = character switch
            {
                '"' => quoted.Append("\\\""),
                '\\' => quoted.Append("\\\\"),
                '\n' => quoted.Append("\\n"),
                '\t' => quoted.Append("\\t"),
                _ when char.IsControl(character) || character is '\u2028' or '\u2029' =>
                    quoted.Append(CultureInfo.InvariantCulture, $"\\u{(int)character:x4}"),
                _ => quoted.Append(character),
            };
        }

        return quoted.Append('"').ToString();
    }

    private static string Heading(DesktopWindow window, WindowManager windows, bool isFront)
    {
        var kind = window.IsAlert ? "alert" : window.Kind == DocumentKind.Drawer ? "drawer" : window.IsDesktop ? "desktop" : window.IsScreen ? "shell screen" : "window";
        var heading = $"{kind} {window.Id} {Quote(window.Title)}";
        if (window.App is { } app && app.Name != window.Title)
            heading += $", from {Quote(app.Name)}";
        if (isFront)
            heading += ", in front";
        if (windows.Minimized.Contains(window))
            heading += ", minimized";
        return windows.IsWaiting(window) ? heading + ", waiting for an alert" : heading;
    }

    // What only places other things isn't mentioned.
    private static string? Describe(DesktopWindow window, InterfaceElement element)
    {
        var view = window.View;
        var name = element.Name is { } known ? $" {Name(known)}" : "";
        var words = element switch
        {
            TextElement text when text.Name is null && view.TextOf(text).Length == 0 => null,
            TextElement text => $"text{name} {Cut(view.TextOf(text))}",
            ButtonElement button => Button(window, button),
            TextFieldElement field => $"field{name} {Typed(view, field)}",
            TextAreaElement area => $"area{name} {Typed(view, area)}",
            CheckboxElement checkbox => $"checkbox{name} {Cut(view.TextOf(checkbox))}, {(view.IsChecked(checkbox) ? "checked" : "unchecked")}",
            ChoiceElement choice => $"{Kind(choice)}{name}, {Count(view.ItemsOf(choice).Count)}",
            SliderElement slider => $"slider{name} {Number(view.ValueOf(slider))}, from {Number(slider.Minimum)} to {Number(slider.Maximum)}"
                + (slider.Step is { } step ? $" by {Number(step)}" : ""),
            ProgressBarElement bar => $"progress{name} {Number(view.ValueOf(bar))}, from {Number(bar.Minimum)} to {Number(bar.Maximum)}",
            RegionElement region => $"region{name}, {view.SizeOf(region).Width} by {view.SizeOf(region).Height}, drawn by the app",
            ScrollElement scroll => view.ScrolledIn(scroll) is { Furthest: > 0 } at ? $"scroll{name}, {at.Offset} of {at.Furthest} down" : null,
            _ => null,
        };
        return words is not null && view.IsDisabled(element) ? words + ", disabled" : words;
    }

    private static string Kind(ChoiceElement element) => element switch
    {
        GridElement => "grid",
        PopupElement => "popup",
        SwatchesElement => "swatches",
        TabsElement => "tabs",
        _ => "list",
    };

    // An alert's buttons are numbered by the system, and go by what they say.
    private static string Button(DesktopWindow window, ButtonElement button)
    {
        var view = window.View;
        var says = view.TextOf(button);
        var words = window.IsAlert ? $"button {Quote(says)}" : $"button {Name(button.Name!)}";
        if (!window.IsAlert && says.Length > 0)
            words += $" {Cut(says)}";
        else if (!window.IsAlert && button.Symbol is { } symbol)
            words += $", shows {symbol.ToString().ToLowerInvariant()}";
        if (view.IsChecked(button))
            words += ", checked";
        return button.IsDefault ? words + ", default" : words;
    }

    private static string Typed(InterfaceView view, TextEntryElement entry)
    {
        var typed = view.TextOf(entry);
        if (entry is TextFieldElement { IsSecure: true })
            return $"secure, {typed.Length} character{(typed.Length == 1 ? "" : "s")}";

        var words = Cut(typed);
        if (entry is TextAreaElement { ShowsOutput: true } area)
            words = $"{words}, after the output {Cut(view.OutputOf(area), keepsEnd: true)}";
        if (typed.Length == 0 && entry.Placeholder.Length > 0)
            words += $", placeholder {Cut(entry.Placeholder)}";
        return entry.IsReadOnly ? words + ", read-only" : words;
    }

    private static void AddItems(StringBuilder report, InterfaceView view, ChoiceElement element)
    {
        var items = view.ItemsOf(element);
        var chosen = view.ChosenIn(element);
        for (var index = 0; index < items.Count; index++)
        {
            // The one that's chosen is always there, wherever it is.
            if (index >= MostItems && index != chosen)
                continue;
            var item = items[index];
            report.Append("  - ").Append(Cut(item.Text));
            if (item.Name is { } name)
                report.Append(" named ").Append(Name(name));
            if (item.Detail.Length > 0)
                report.Append(", ").Append(Cut(item.Detail));
            report.Append(index == chosen ? ", chosen\n" : "\n");
        }

        if (items.Count > MostItems)
            report.Append(CultureInfo.InvariantCulture, $"  - and more, {items.Count} in all\n");
    }

    private static void AddMenu(StringBuilder report, InterfaceView view, InterfaceMenu menu, string indent)
    {
        report.Append(indent).Append("- menu ").Append(menu.Role is { } role ? Quote(role.ToString()) : Cut(menu.Title));
        report.Append(menu.Name is { } known && view.IsMenuDisabled(known) ? ", disabled\n" : "\n");
        foreach (var entry in menu.Entries)
        {
            if (entry is InterfaceMenu inner)
                AddMenu(report, view, inner, indent + "  ");
            if (entry is not MenuItem item)
                continue;
            report.Append(indent).Append("  - item ").Append(Name(item.Name)).Append(' ').Append(Cut(item.Title));
            if (item.Shortcut is { } shortcut)
                report.Append(", ").Append(shortcut);
            if (view.IsMenuChecked(item.Name))
                report.Append(", checked");
            report.Append(WindowUser.IsMenuItemDisabled(view, item.Name) ? ", disabled\n" : "\n");
        }
    }

    // A plain name is easier to read bare. Anything else could look like the rest of the line.
    private static string Name(string name) =>
        name.Length > 0 && name.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-' or '.') ? name : Cut(name);

    private static string Cut(string text, bool keepsEnd = false)
    {
        if (text.Length <= MostText)
            return Quote(text);
        var start = keepsEnd ? text.Length - MostText : 0;
        if (char.IsLowSurrogate(text[start]))
            start++;
        var end = start + MostText >= text.Length ? text.Length : char.IsHighSurrogate(text[start + MostText - 1]) ? start + MostText - 1 : start + MostText;
        return $"{Quote(text[start..end])} (the {(keepsEnd ? "last" : "first")} {end - start} of {text.Length} characters)";
    }

    private static string Count(int items) => items == 1 ? "1 item" : $"{items} items";

    private static string Number(double number) => number.ToString("0.######", CultureInfo.InvariantCulture);
}
