using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Automation;

/// <summary>
/// Uses a window by the names in it, as a person would use what they see: nothing can be pressed that a person couldn't press. airo's
/// tests and a computer that's connected both go through here, so a word means the same to either.
/// </summary>
/// <remarks>
/// Things are named as they are in the window's document. The system writes an alert's document itself, so an alert's
/// buttons go by what they say, and its field is <c>field</c>.
/// </remarks>
/// <param name="window">What to use. Whoever makes this has put it where it can be used.</param>
public sealed class WindowUser(DesktopWindow window, DesktopHands hands)
{
    /// <summary>Whether it has something with a name, and it isn't in a pane that's out of sight.</summary>
    public bool Has(string name) =>
        window.View.Document.FindMenuEntry(name) is not null || (Find(name) is { } element && window.View.IsShown(element));

    /// <summary>Clicks a button or a checkbox, or chooses a menu item.</summary>
    public void Press(string name)
    {
        if (window.View.Document.FindMenuEntry(name) is not null)
            ChooseMenuItem(name);
        else
            ClickOn(name, Existing(name) as CheckboxElement ?? (LabelledElement)Button(name));
    }

    /// <summary>Chooses one of its own menu items, by name.</summary>
    public void ChooseMenuItem(string name)
    {
        if (window.View.Document.FindMenuEntry(name) is not MenuItem)
            throw new WindowUseException($"\"{name}\" is a menu, not something in one");
        if (IsMenuItemDisabled(window.View, name))
            throw new WindowUseException($"\"{name}\" is disabled");
        hands.ChooseMenuItem(window, name);
    }

    /// <summary>Clicks a point in a region, measured from its top left corner.</summary>
    public void ClickAt(string name, int x, int y)
    {
        var region = Existing(name) as RegionElement ?? throw new WindowUseException($"\"{name}\" isn't a region");
        var (width, height) = window.View.SizeOf(region);
        if (x < 0 || x >= width || y < 0 || y >= height)
            throw new WindowUseException($"{x}, {y} is outside \"{name}\", which is {width} by {height}");
        var edge = region.HasFrame ? 1 : 0;
        var point = window.View.AreaOf(region).Offset(edge + x, edge + y) with { Width = 1, Height = 1 };
        window.View.Reveal(region, point);
        var area = window.View.AreaOf(region);
        ClickOn(name, region, (area.X + edge + x, area.Y + edge + y));
    }

    /// <summary>Clicks a field or an area, and types in place of what it said.</summary>
    public void Fill(string name, string text)
    {
        ClickOn(name, EntryFor(name, text));
        hands.Press("Ctrl+a");
        hands.Press("Delete");
        hands.Type(text);
    }

    /// <summary>Clicks a field or an area, and types after everything that's in it.</summary>
    public void Append(string name, string text)
    {
        ClickOn(name, EntryFor(name, text));

        // Ctrl+End scrolls an area with output, and leaves the caret.
        hands.Press("Ctrl+a");
        hands.Press("Right");
        hands.Type(text);
    }

    /// <summary>Clicks something in a list, a grid, swatches, or tabs, or double-clicks it. In a popup, that's two clicks: one to open it.</summary>
    /// <param name="item">What it says, or its name.</param>
    public void Choose(string name, string item, bool opens)
    {
        var list = Choices(name);
        var index = window.View.ItemsOf(list).ToList().FindIndex(candidate => candidate.Name == item || candidate.Text == item);
        if (index < 0)
            throw new WindowUseException($"there's no \"{item}\" in \"{name}\"");
        if (opens && list is not ItemsElement)
            throw new WindowUseException($"nothing in \"{name}\" opens, since it isn't a list or a grid");
        if (list is PopupElement)
        {
            ClickOn(name, list);
            hands.ClickChoice(index);
            return;
        }

        if (window.View.IsShown(list))
            window.View.Reveal(list, index);
        ClickOn(name, list, Middle(window.View.AreaOf(list, index)), opens ? 2 : 1);
    }

    /// <summary>Drags a slider's knob as near to a value as it goes.</summary>
    public void Slide(string name, double value)
    {
        var slider = Existing(name) as SliderElement ?? throw new WindowUseException($"\"{name}\" isn't a slider");
        if (!(value >= slider.Minimum && value <= slider.Maximum))
            throw new WindowUseException($"{value} isn't between {slider.Minimum} and {slider.Maximum}, which \"{name}\" goes from and to");
        var view = window.View;
        view.Reveal(slider);
        var y = Middle(view.AreaOf(slider)).Y;
        var from = PlaceToClick(name, slider, (view.KnobAt(slider, view.ValueOf(slider)), y));
        hands.Drag(from, (window.Content.X + view.KnobAt(slider, value), from.Y));
    }

    /// <summary>What something says, or what's typed in it.</summary>
    public string TextOf(string name) => Existing(name) is LabelledElement labelled
        ? window.View.TextOf(labelled)
        : throw new WindowUseException($"\"{name}\" has no text");

    /// <summary>What an area has been given to show, without what's typed after it.</summary>
    public string OutputOf(string name) => Existing(name) is TextAreaElement { ShowsOutput: true } area
        ? window.View.OutputOf(area)
        : throw new WindowUseException($"\"{name}\" isn't an area that shows output");

    public bool IsChecked(string name) => window.View.Document.FindMenuEntry(name) is not null
        ? window.View.IsMenuChecked(name)
        : Existing(name) is CheckboxElement checkbox ? window.View.IsChecked(checkbox) : window.View.IsChecked(Button(name));

    public bool IsDisabled(string name) => window.View.Document.FindMenuEntry(name) is not null
        ? IsMenuItemDisabled(window.View, name)
        : window.View.IsDisabled(Existing(name));

    public IReadOnlyList<InterfaceItem> ItemsOf(string name) => window.View.ItemsOf(Choices(name));

    /// <summary>What's chosen in a list, or anything else to choose from, or <see langword="null"/>.</summary>
    public InterfaceItem? ChosenIn(string name)
    {
        var list = Choices(name);
        return window.View.ChosenIn(list) is { } index ? window.View.ItemsOf(list)[index] : null;
    }

    /// <summary>What a slider or a progress bar is at.</summary>
    public double ValueOf(string name) => window.View.ValueOf(
        Existing(name) as RangeElement ?? throw new WindowUseException($"\"{name}\" isn't a slider or a progress bar"));

    /// <summary>Whether a menu item is turned off, or is in a menu that is.</summary>
    internal static bool IsMenuItemDisabled(InterfaceView view, string name)
    {
        return view.Document.Menus.Any(menu => IsOff(menu, false));

        bool IsOff(MenuEntry entry, bool isOutsideOff)
        {
            var own = entry switch
            {
                MenuItem item => item.Name,
                InterfaceMenu menu => menu.Name,
                _ => null,
            };
            var isOff = isOutsideOff || (own is not null && view.IsMenuDisabled(own));
            return own == name ? isOff : entry is InterfaceMenu inner && inner.Entries.Any(child => IsOff(child, isOff));
        }
    }

    private static (int X, int Y) Middle(Rect area) => (area.X + (area.Width / 2), area.Y + (area.Height / 2));

    private void ClickOn(string name, InterfaceElement control, (int X, int Y)? at = null, int times = 1)
    {
        // Someone would scroll to it first.
        if (at is null)
            window.View.Reveal(control);
        var (x, y) = PlaceToClick(name, control, at ?? Middle(window.View.AreaOf(control)));
        hands.Click(x, y, times);
    }

    /// <summary>Where a point in a control is on the screen, once it's sure that a person could use the control there.</summary>
    private (int X, int Y) PlaceToClick(string name, InterfaceElement control, (int X, int Y) at)
    {
        var view = window.View;
        if (!view.IsShown(control))
            throw new WindowUseException($"\"{name}\" isn't in the pane or the tab that's shown");
        if (view.IsDisabled(control))
            throw new WindowUseException($"\"{name}\" is disabled");
        var top = view.ControlAt(at.X, at.Y);
        if (top is not null && top != control)
            throw new WindowUseException($"\"{name}\" is behind \"{top.Name}\"");

        var (x, y) = (at.X + window.Content.X, at.Y + window.Content.Y);
        return top is not null && !window.Grip.Contains(x, y) && hands.CanReach(window, x, y)
            ? (x, y)
            : throw new WindowUseException($"\"{name}\" is where it can't be clicked");
    }

    private InterfaceElement? Find(string name)
    {
        var named = window.View.Document.Find(name);
        if (!window.IsAlert || named is TextElement or TextFieldElement)
            return named;
        return window.View.Document.Elements.OfType<ButtonElement>().FirstOrDefault(button => window.View.TextOf(button) == name);
    }

    private InterfaceElement Existing(string name) =>
        Find(name) ?? throw new WindowUseException(window.IsAlert
            ? $"there's nothing called \"{name}\" in the alert that's open, \"{window.View.TextOf((LabelledElement)window.View.Document.Find("heading")!)}\""
            : $"there's nothing called \"{name}\" in {window.Title}");

    // Something to type in, that the text fits.
    private TextEntryElement EntryFor(string name, string text)
    {
        var entry = Existing(name) as TextEntryElement ?? throw new WindowUseException($"\"{name}\" isn't a field or an area");
        if (entry.IsReadOnly)
            throw new WindowUseException($"\"{name}\" can only be read");
        return entry is TextFieldElement && text.AsSpan().ContainsAny('\r', '\n')
            ? throw new WindowUseException($"\"{name}\" has one line")
            : entry;
    }

    private ButtonElement Button(string name) =>
        Existing(name) as ButtonElement ?? throw new WindowUseException($"\"{name}\" isn't a button, a checkbox, or a menu item");

    private ChoiceElement Choices(string name) =>
        Existing(name) as ChoiceElement ?? throw new WindowUseException($"\"{name}\" isn't a list, a grid, a popup, swatches, or tabs");
}
