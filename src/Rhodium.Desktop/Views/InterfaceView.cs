using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views.Controls;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views;

/// <summary>
/// An interface in use. It decides which control the mouse and the keyboard are on, passes them what happened, and keeps
/// what they report until it's taken. What a control does with it is the control's.
/// </summary>
/// <remarks>Points are measured from the top left of the window's content, so the title bar's are above 0.</remarks>
public sealed class InterfaceView : IControlHost, ILayoutContents
{
    /// <summary>How long a button looks held down after a key presses it, so it can be seen.</summary>
    public static readonly TimeSpan KeyFlash = TimeSpan.FromSeconds(0.12);

    /// <summary>How soon a second click has to come to make a double click.</summary>
    public static readonly TimeSpan DoubleClick = TimeSpan.FromSeconds(0.5);

    // How far the mouse can drift between the two.
    private const int ClickDrift = 4;

    private readonly ITypeface typeface;
    private readonly Func<string, Picture?>? pictures;
    private readonly Dictionary<string, Picture?> icons = new(StringComparer.Ordinal);
    private readonly string[] texts;
    private readonly Control?[] controls;

    // The page that scrolls each element, when it's on one.
    private readonly ScrollControl?[] pages;
    private readonly HashSet<string> checkedMenus = new(StringComparer.Ordinal);
    private readonly HashSet<string> disabledMenus = new(StringComparer.Ordinal);
    private List<ViewEvent> events = [];
    private Rect?[]? areas;

    // Where everything would be with nothing scrolled, which only changes when something other than scrolling does.
    private Rect?[]? unscrolled;
    private Control? held;
    private Control? focused;
    private Control? pointed;
    private PopupControl? opening;
    private (Control Control, int X, int Y, TimeSpan Time)? lastClick;

    /// <param name="pictures">Finds a picture by the path an item gives, or gives <see langword="null"/> when there's none.</param>
    public InterfaceView(InterfaceDocument document, ITypeface typeface, Func<string, Picture?>? pictures = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(typeface);
        Document = document;
        this.typeface = typeface;
        this.pictures = pictures;
        texts = [.. document.Elements.Select(element => element is LabelledElement labelled ? labelled.Text : "")];
        controls = [.. document.Elements.Select(MakeControl)];
        pages = new ScrollControl?[controls.Length];
        foreach (var page in controls.OfType<ScrollControl>())
            Array.Fill(pages, page, page.Element.Index + 1, LastIn(page.Element) - page.Element.Index);
        foreach (var items in document.Elements.OfType<ChoiceElement>())
            FindIcons(items.Items);
        PaneButtons.FirstOrDefault()?.SetChecked(true);
        Width = document.Window.Width;
        Height = document.Window.Height;
    }

    public InterfaceDocument Document { get; }

    /// <summary>How wide it is now, since its window can be resized. A sidebar is beside it.</summary>
    public int Width { get; private set; }

    /// <summary>How tall it is now, without the title bar.</summary>
    public int Height { get; private set; }

    /// <summary>
    /// Whether the window's title and its buttons are in a row above all this, rather than sharing one with the toolbar. The size stays the
    /// same, since that row is outside it.
    /// </summary>
    internal bool IsTitleAbove
    {
        get;
        set
        {
            if (field == value)
                return;
            field = value;
            Rearrange();
        }
    }

    /// <summary>How tall its bar is, which is above where its height is measured from.</summary>
    internal int BarHeight => InterfaceLayout.BarHeight(Document, IsTitleAbove);

    /// <summary>What has the keyboard, if anything does.</summary>
    public InterfaceElement? Focused => focused?.Element;

    /// <summary>Whether to show what has the keyboard. After a click, someone knows already.</summary>
    public bool ShowsFocus { get; private set; }

    /// <summary>Whether something changed how it looks since this was last cleared.</summary>
    public bool NeedsDrawing { get; set; } = true;

    /// <summary>Whether it has text that can be selected, so the Edit menu has something to do.</summary>
    internal bool HasText => Array.Exists(controls, control => control is TextControl);

    ITypeface IControlHost.Typeface => typeface;

    // The buttons that choose the pane, when it's buttons that do. One of them is always checked.
    private IEnumerable<ButtonControl> PaneButtons =>
        controls.OfType<ButtonControl>().Where(button => button.Button.Pane is not null);

    private ButtonControl? Default =>
        (ButtonControl?)Array.Find(controls, control => control is ButtonControl { Button.IsDefault: true, IsDisabled: false } && IsShown(control.Element));

    /// <summary>Takes what has happened since this was last asked, in order.</summary>
    public IReadOnlyList<ViewEvent> TakeEvents()
    {
        if (events.Count == 0)
            return [];
        var taken = events;
        events = [];
        return taken;
    }

    /// <summary>Where an element is, from the top left of the window's content. It's empty while its pane isn't shown.</summary>
    public Rect AreaOf(InterfaceElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return Areas()[element.Index] ?? default;
    }

    /// <summary>Whether it's anywhere, rather than in a pane or a tab that isn't shown. It can still be scrolled out of sight.</summary>
    public bool IsShown(InterfaceElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return Areas()[element.Index] is not null;
    }

    /// <summary>Where the window's title goes when it shares a row with the toolbar, or empty when a field is there in its place.</summary>
    public Rect TitleRoom
    {
        get
        {
            var height = BarHeight;
            var left = InterfaceLayout.BarStart(Document, IsTitleAbove);
            if (Document.Toolbar is not { } toolbar)
                return new Rect(left, -height, Math.Max(0, Width - left - InterfaceLayout.ToolbarPadding), height);
            if (toolbar.Children.Any(child => child is TextFieldElement))
                return default;
            return new Rect(left, -height, Math.Max(0, AreaOf(toolbar.Children[0]).X - InterfaceLayout.ToolbarPadding - left), height);
        }
    }

    /// <summary>What an element says now.</summary>
    public string TextOf(LabelledElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return controls[element.Index] is TextControl control ? control.Typed : texts[element.Index];
    }

    /// <summary>Changes what an element says. Like everything code changes, it reports nothing.</summary>
    public void SetText(LabelledElement element, string text)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(text);
        if (controls[element.Index] is TextControl control)
        {
            Areas();
            NeedsDrawing |= control.SetText(text);
            return;
        }

        if (texts[element.Index] == text)
            return;
        texts[element.Index] = text;
        Rearrange(); // Its height may have changed, and with it, where everything below goes.
    }

    /// <summary>Adds to an area's output, before what's typed in it.</summary>
    /// <exception cref="ArgumentException">It doesn't show output.</exception>
    public void Append(TextAreaElement element, IReadOnlyList<(string Text, ColorRole? Role)> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        var control = FindOutput(element);
        Areas();
        control.Append(parts);
    }

    /// <summary>Removes an area's output, and leaves what's typed in it.</summary>
    /// <exception cref="ArgumentException">It doesn't show output.</exception>
    public void ClearOutput(TextAreaElement element)
    {
        var control = FindOutput(element);
        Areas();
        control.ClearOutput();
    }

    /// <summary>What an area has shown, without what's typed after it.</summary>
    public string OutputOf(TextAreaElement element)
    {
        var control = FindOutput(element);
        return control.Text[..^control.Typed.Length];
    }

    private TextControl FindOutput(TextAreaElement element) => Find<TextControl>(element) is { ShowsOutput: true } control
        ? control
        : throw new ArgumentException($"The area on line {element.Line} doesn't show output.", nameof(element));

    public bool IsChecked(ButtonElement button) => Find<ButtonControl>(button).IsChecked;

    /// <summary>Whether a checkbox is on.</summary>
    public bool IsChecked(CheckboxElement checkbox) => Find<CheckboxControl>(checkbox).IsChecked;

    public void SetChecked(CheckboxElement checkbox, bool value) => NeedsDrawing |= Find<CheckboxControl>(checkbox).SetChecked(value);

    /// <summary>Checks a button, or doesn't. Checking one that's for a pane shows it.</summary>
    /// <exception cref="InvalidOperationException">It's for the pane that shows, and one always does.</exception>
    public void SetChecked(ButtonElement button, bool value)
    {
        var control = Find<ButtonControl>(button);
        if (button.Pane is null)
            NeedsDrawing |= control.SetChecked(value);
        else if (value)
            ShowPane(control);
        else if (control.IsChecked)
            throw new InvalidOperationException("Its pane shows until another is chosen.");
    }

    /// <summary>Whether a control is turned off. Text and stacks never are.</summary>
    public bool IsDisabled(InterfaceElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return controls[element.Index] is { IsDisabled: true };
    }

    /// <summary>Turns a control off or on. One that's turned off gives up the keyboard and the mouse.</summary>
    public void SetDisabled(InterfaceElement element, bool value)
    {
        var control = Find<Control>(element);
        NeedsDrawing |= control.SetDisabled(value);
        if (value)
            LetGoOf(control);
    }

    public IReadOnlyList<InterfaceItem> ItemsOf(ChoiceElement element) => Find<ChoiceControl>(element).Items;

    /// <summary>Replaces what there is to choose from. Nothing is chosen afterwards, except in a popup, which goes to the first.</summary>
    /// <exception cref="InvalidOperationException">Its items choose the pane, or are tabs.</exception>
    public void SetItems(ChoiceElement element, IReadOnlyList<InterfaceItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var control = Find<ChoiceControl>(element);
        if (control.ChangesWhatShows)
            throw new InvalidOperationException("Its items choose what shows, so they can't be replaced.");
        FindIcons(items);
        control.SetItems(items);
        Rearrange();
    }

    /// <summary>Which item is chosen, counting from 0, or <see langword="null"/>.</summary>
    public int? ChosenIn(ChoiceElement element) => Find<ChoiceControl>(element).Chosen;

    /// <exception cref="ArgumentOutOfRangeException">There's no such item, or something has to be chosen.</exception>
    public void SetChosen(ChoiceElement element, int? index)
    {
        var control = Find<ChoiceControl>(element);
        if (index is { } wanted ? wanted < 0 || wanted >= control.Items.Count : control.NeedsChoice && control.Items.Count > 0)
            throw new ArgumentOutOfRangeException(nameof(index), index, "It has no such item to choose.");

        Areas();
        if (!control.SetChosen(index))
            return;
        NeedsDrawing = true;
        if (control.ChangesWhatShows)
            Rearrange();
    }

    /// <summary>Where an item is, which can be past the edge of its list or grid.</summary>
    public Rect AreaOf(ChoiceElement element, int index)
    {
        Areas();
        return Find<ChoiceControl>(element).PlaceOf(index);
    }

    /// <summary>Scrolls a list or a grid, and the page it's on, until an item can be seen.</summary>
    public void Reveal(ChoiceElement element, int index)
    {
        Areas();
        var control = Find<ChoiceControl>(element);
        control.Reveal(index);
        if (control is not PopupControl)
            Reveal(element, control.PlaceOf(index).Intersect(control.Area));
    }

    /// <summary>Scrolls the page an element is on, if it's on one, until it can be seen.</summary>
    /// <param name="place">The part of it that matters, or all of it.</param>
    public void Reveal(InterfaceElement element, Rect? place = null)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (IsShown(element) && pages[element.Index] is { } page && page.Reveal(place ?? AreaOf(element)))
            MoveScrolled();
    }

    /// <summary>How far down a page is, and the furthest it goes.</summary>
    public (int Offset, int Furthest) ScrolledIn(ScrollElement element)
    {
        Areas();
        var bar = Find<ScrollControl>(element).Bar;
        return (bar.Offset, bar.Furthest);
    }

    /// <summary>Replaces what's on a shelf. The view changes size with it, once it's next asked to <see cref="Fit"/>.</summary>
    public void SetItems(ShelfElement element, IReadOnlyList<ShelfItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        foreach (var item in items)
        {
            if (item.Icon is { } icon)
                FindPicture(icon);
        }

        Find<ShelfControl>(element).SetItems(items);
        Rearrange();
    }

    /// <summary>What's on a shelf.</summary>
    public IReadOnlyList<ShelfItem> ItemsOf(ShelfElement element) => Find<ShelfControl>(element).Items;

    /// <summary>Where something on a shelf is, or <see langword="null"/> when there's no room for it.</summary>
    public Rect? PlaceOf(ShelfElement element, int index)
    {
        Areas();
        var shelf = Find<ShelfControl>(element);
        return shelf.IsShown(index) ? shelf.PlaceOf(index) : null;
    }

    /// <summary>Makes it as big as the shelf in it, which is all a panel is.</summary>
    /// <param name="most">The widest it can be.</param>
    internal void Fit(int most)
    {
        if (Array.Find(controls, control => control is ShelfControl) is ShelfControl shelf)
        {
            var (width, height) = shelf.Fit(most);
            Resize(width, height);
        }
    }

    /// <summary>Makes it a size, with the shelf in it as a row of buttons, for a panel that's in the system's bar.</summary>
    internal void FitInBar(int width, int height)
    {
        if (Array.Find(controls, control => control is ShelfControl) is not ShelfControl shelf)
            return;
        shelf.FitInBar(width, height);
        Resize(width, height);
    }

    /// <summary>What a slider or a progress bar is at.</summary>
    public double ValueOf(RangeElement element) => Find<RangeControl>(element).Value;

    public void SetValue(RangeElement element, double value) => NeedsDrawing |= Find<RangeControl>(element).SetValue(value);

    /// <summary>Where the middle of a slider's knob is, across, when it's at a value.</summary>
    public int KnobAt(SliderElement element, double value)
    {
        Areas();
        return Find<RangeControl>(element).KnobAt(value);
    }

    /// <summary>Changes what's drawn in a region.</summary>
    public void Draw(RegionElement element, IReadOnlyList<RegionShape> shapes)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        Find<RegionControl>(element).Draw(shapes);
        NeedsDrawing = true;
    }

    /// <summary>How much of a region there is to draw in.</summary>
    public (int Width, int Height) SizeOf(RegionElement element)
    {
        Areas();
        var inside = Find<RegionControl>(element).Inside;
        return (inside.Width, inside.Height);
    }

    /// <summary>How many things a grid that flows down has room for.</summary>
    public int FitsIn(GridElement element)
    {
        Areas();
        return Find<ItemsControl>(element).Fits;
    }

    /// <summary>Shows what has the keyboard, for someone who got here with it.</summary>
    internal void ShowFocus()
    {
        NeedsDrawing |= !ShowsFocus;
        ShowsFocus = true;
    }

    /// <summary>Gives a control the keyboard, if it can have it now.</summary>
    /// <returns>Whether it does.</returns>
    public bool Focus(InterfaceElement element)
    {
        var control = Find<Control>(element);
        Areas();
        if (!CanFocus(control))
            return false;

        // Someone who's only used the mouse doesn't need to be shown where the keyboard is yet.
        var isShown = ShowsFocus;
        MoveFocus(control, isFromKeyboard: true);
        ShowsFocus = isShown;
        return true;
    }

    /// <summary>Takes the keyboard off whatever has it.</summary>
    internal void Unfocus()
    {
        if (focused is not null)
            LeaveFocus();
    }

    /// <summary>Changes how much room it has.</summary>
    public void Resize(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        ArgumentOutOfRangeException.ThrowIfNegative(height);
        if ((width, height) == (Width, Height))
            return;

        var hadNoSize = (Width, Height) == (0, 0);
        (Width, Height) = (width, height);
        Rearrange();

        // A region, or a grid that flows down, has to hear of its new size even if nothing asks where it is. A shell screen has none
        // until it's on a screen, so its first is news as well.
        Areas();
        if (hadNoSize)
        {
            foreach (var region in controls.OfType<RegionControl>())
                region.ReportSize();
            foreach (var grid in controls.OfType<ItemsControl>())
                grid.ReportFits();
        }
    }

    /// <summary>Whether a menu item has a check mark, by its name.</summary>
    public bool IsMenuChecked(string name) => checkedMenus.Contains(name);

    public void SetMenuChecked(string name, bool value) =>
        NeedsDrawing |= value ? checkedMenus.Add(name) : checkedMenus.Remove(name);

    /// <summary>Whether a menu item, or a submenu, is turned off, by its name.</summary>
    public bool IsMenuDisabled(string name) => disabledMenus.Contains(name);

    public void SetMenuDisabled(string name, bool value) =>
        NeedsDrawing |= value ? disabledMenus.Add(name) : disabledMenus.Remove(name);

    /// <summary>Whether a button looks pushed in.</summary>
    public bool IsDown(ButtonElement button) => Find<ButtonControl>(button).IsDown;

    /// <summary>The control at a point, on top of any others, or <see langword="null"/>.</summary>
    public InterfaceElement? ControlAt(int x, int y)
    {
        Areas();

        // The last one in the document is drawn on top, so it's found first.
        for (var index = controls.Length - 1; index >= 0; index--)
        {
            if (controls[index] is { } control && control.Covers(x, y) && IsWithinItsPart(control.Element, x, y))
                return control.Element;
        }

        return null;
    }

    /// <summary>The mouse button went down at a point.</summary>
    public void PointerDown(int x, int y, TimeSpan now)
    {
        var control = ControlAt(x, y) is { } element ? controls[element.Index] : null;

        // A field in the title bar goes back to what it said when someone clicks away, but not on a button beside it, which
        // may be for what was typed.
        if (focused is TextControl { IsInToolbar: true } && y >= 0)
            LeaveFocus();
        if (control is null || control.IsDisabled)
        {
            lastClick = null;
            return;
        }

        var isDouble = lastClick is { } last && last.Control == control && now - last.Time <= DoubleClick
            && Math.Abs(x - last.X) <= ClickDrift && Math.Abs(y - last.Y) <= ClickDrift;
        lastClick = isDouble ? null : (control, x, y, now);

        // A button takes the keyboard off another button, so Enter answers again. It leaves a field its typing.
        if (control is ButtonControl)
        {
            if (focused is ButtonControl && focused != control)
                LeaveFocus();
        }
        else if (CanFocus(control))
        {
            MoveFocus(control, isFromKeyboard: false);
        }

        held = control;
        control.PointerDown(x, y, isDouble ? 2 : 1);
    }

    /// <summary>Forgets the last click, so that the next one can't make a double click of it.</summary>
    internal void ForgetClick() => lastClick = null;

    /// <summary>The mouse moved, with its button still down.</summary>
    public void PointerMoved(int x, int y)
    {
        Areas();
        held?.PointerMoved(x, y);
    }

    /// <summary>The mouse button came up. Whatever it went down on hears of it, wherever it is now.</summary>
    public void PointerUp(int x, int y)
    {
        PointerMoved(x, y);
        var on = held;
        held = null;
        on?.PointerUp(x, y);
    }

    /// <summary>Lets go of a control without pressing it.</summary>
    public void ReleasePointer()
    {
        var on = held;
        held = null;
        on?.PointerLost();
    }

    /// <summary>The mouse is at a point with no button down, so what's there can show it.</summary>
    public void PointerOver(int x, int y)
    {
        var over = ControlAt(x, y) is { } element ? controls[element.Index] : null;
        if (over != pointed)
            pointed?.PointerGone();
        pointed = over;
        over?.PointerOver(x, y);
    }

    /// <summary>The mouse has gone somewhere else.</summary>
    public void PointerGone()
    {
        pointed?.PointerGone();
        pointed = null;
    }

    /// <summary>The wheel turned over a point.</summary>
    /// <param name="distance">How far down to go, in pixels.</param>
    public void Scroll(int x, int y, int distance)
    {
        if (ControlAt(x, y) is { } element)
        {
            // A list that all fits lets the page it's on have the wheel.
            if (!controls[element.Index]!.Scroll(distance))
                pages[element.Index]?.Scroll(distance);
            return;
        }

        // Nothing is there but the page itself.
        foreach (var page in controls.OfType<ScrollControl>())
        {
            if (page.Area.Contains(x, y) && IsWithinItsPart(page.Element, x, y))
                page.Scroll(distance);
        }
    }

    /// <summary>Gives it a key. What has the keyboard comes first, then the buttons with that key.</summary>
    public void Press(KeyPress key, TimeSpan now)
    {
        Areas();
        if (key.Alt)
            return;

        if (key is { Key: DesktopKey.Tab, Control: false } && (key.Shift || focused is not TextControl { TakesTab: true }))
        {
            Tab(key.Shift ? -1 : 1);
            return;
        }

        // Enter in a form means the button that answers. The title bar's field isn't part of one.
        var isAnswer = key.Key == DesktopKey.Enter && focused is TextControl { IsField: true, IsInToolbar: false } && Default is not null;
        if (!isAnswer && focused is not null && focused.Press(key, now))
        {
            NeedsDrawing |= !ShowsFocus && focused is not TextControl;
            ShowsFocus = true;
            if (focused is not null)
                Reveal(focused.Element, focused.KeyboardPlace);
            return;
        }

        if (key.Control)
            return;
        if (focused is TextControl { IsInToolbar: true } && key.Key == DesktopKey.Escape)
        {
            LeaveFocus();
            return;
        }

        // Whatever has the keyboard has no use for these, so they turn the page.
        if (key.Key is DesktopKey.PageUp or DesktopKey.PageDown)
        {
            PageForKeys()?.Press(key, now);
            return;
        }

        if (ButtonFor(key) is not { IsDisabled: false } button || !IsShown(button.Element))
            return;
        if (focused is ButtonControl && focused != button)
            LeaveFocus();
        button.PressFromKey(now);
    }

    /// <summary>Whether what has the keyboard takes a key before the menus do.</summary>
    internal bool Wants(KeyPress key) =>
        key is { Key: DesktopKey.Character, Character: 'c', Control: true, Shift: false, Alt: false } && focused is TextControl { TakesCopy: true };

    /// <summary>Whether the Edit menu can do something now.</summary>
    internal bool Can(EditCommand command, Clipboard clipboard) => focused is TextControl text && text.Can(command, clipboard);

    internal void Do(EditCommand command, Clipboard clipboard)
    {
        Areas();
        (focused as TextControl)?.Do(command, clipboard);
    }

    /// <summary>Lets a button that a key pressed come back up, once it's been seen.</summary>
    public void Tick(TimeSpan now)
    {
        foreach (var control in controls)
            control?.Tick(now);
    }

    void IControlHost.Report(ViewEvent happened) => events.Add(happened);

    void IControlHost.Redraw() => NeedsDrawing = true;

    void IControlHost.Rearrange() => Rearrange();

    void IControlHost.Scrolled() => MoveScrolled();

    void IControlHost.OpenChoices(PopupControl popup) => opening = popup;

    void IControlHost.ShowPane(ButtonControl button) => ShowPane(button);

    int ILayoutContents.HeightOf(InterfaceElement control, int width) => controls[control.Index]?.HeightAt(width) ?? 0;

    bool ILayoutContents.IsShown(PaneElement pane) => Array.Exists(controls, control => control switch
    {
        ItemsControl items => items.Pane == pane.Name,
        ButtonControl { IsChecked: true } button => button.Button.Pane == pane.Name,
        _ => false,
    });

    bool ILayoutContents.IsShown(TabElement tab) => Array.Exists(controls, control => control is TabsControl tabs && tabs.Shown == tab);

    /// <summary>Reads a picture the first time it's asked for, and keeps it.</summary>
    internal Picture? FindPicture(string path)
    {
        if (!icons.TryGetValue(path, out var picture))
            icons[path] = picture = pictures?.Invoke(path);
        return picture;
    }

    /// <summary>An item's icon, or <see langword="null"/> when it has none that could be read.</summary>
    internal Picture? PictureOf(InterfaceItem item) => item.Icon is { } icon ? icons.GetValueOrDefault(icon) : null;

    /// <summary>Takes the popup that was asked to open since this was last called, if one was.</summary>
    internal PopupControl? TakeOpening()
    {
        var asked = opening;
        opening = null;
        return asked;
    }

    /// <summary>Whether a popup is still there to be chosen in.</summary>
    internal bool CanChooseIn(PopupControl popup)
    {
        Areas();
        return !popup.IsDisabled && !popup.Area.IsEmpty;
    }

    /// <summary>A control as its painter sees it.</summary>
    internal Control? ControlOf(InterfaceElement element) => controls[element.Index];

    /// <summary>Whether a control has the keyboard, and it's worth showing.</summary>
    internal bool IsFocusSeen(Control control) => focused == control && (ShowsFocus || control is TextControl);

    /// <summary>What of the window an element is drawn in: its title bar, its sidebar, or its content, and the page that scrolls it.</summary>
    internal Rect PartOf(InterfaceElement element)
    {
        var part = WindowPartOf(element);
        Areas();
        return pages[element.Index] is { } page ? part.Intersect(page.Inside) : part;
    }

    private Rect WindowPartOf(InterfaceElement element)
    {
        var bar = BarHeight;
        if (Document.Sidebar is { } sidebar && IsIn(sidebar, element))
            return AreaOf(sidebar);
        return Document.Toolbar is { } toolbar && IsIn(toolbar, element)
            ? new Rect(0, -bar, Width, bar)
            : new Rect(0, 0, Width, Height);
    }

    // Elements are numbered in the order they're written, so what's in a stack comes right after it.
    private static bool IsIn(StackElement stack, InterfaceElement element) =>
        element.Index >= stack.Index && element.Index <= LastIn(stack);

    private static int LastIn(InterfaceElement element) => element switch
    {
        StackElement { Children: [.., var last] } => LastIn(last),
        FormElement { Rows: [.., var last] } => LastIn(last),
        RowElement { Children: [.., var last] } => LastIn(last),
        RowElement { Label: { } label } => label.Index,
        ScrollElement { Children: [.., var last] } => LastIn(last),
        TabsElement { Tabs: [.., var last] } => LastIn(last),
        TabElement { Children: [.., var last] } => LastIn(last),
        _ => element.Index,
    };

    private bool IsWithinItsPart(InterfaceElement element, int x, int y) => PartOf(element).Contains(x, y);

    private Control? MakeControl(InterfaceElement element) => element switch
    {
        ButtonElement button => new ButtonControl(button, this),
        TextEntryElement text => new TextControl(text, this),
        ItemsElement items => new ItemsControl(items, this),
        PopupElement popup => new PopupControl(popup, this),
        SwatchesElement swatches => new SwatchesControl(swatches, this),
        ScrollElement scroll => new ScrollControl(scroll, this),
        TabsElement tabs => new TabsControl(tabs, this),
        CheckboxElement checkbox => new CheckboxControl(checkbox, this),
        RangeElement range => new RangeControl(range, this),
        RegionElement region => new RegionControl(region, this),
        ShelfElement shelf => new ShelfControl(shelf, this),
        _ => null,
    };

    // They're read before anything is drawn, since a frame can't wait for a file.
    private void FindIcons(IReadOnlyList<InterfaceItem> items)
    {
        foreach (var item in items)
        {
            if (item.Icon is { } icon)
                FindPicture(icon);
        }
    }

    private T Find<T>(InterfaceElement element)
        where T : Control
    {
        ArgumentNullException.ThrowIfNull(element);
        return controls[element.Index] as T ?? throw new ArgumentException($"The element on line {element.Line} isn't one of those.", nameof(element));
    }

    private void ShowPane(ButtonControl chosen)
    {
        if (chosen.IsChecked)
            return;
        foreach (var button in PaneButtons)
            button.SetChecked(button == chosen);
        Rearrange();
    }

    private void Rearrange()
    {
        unscrolled = null;
        MoveScrolled();
    }

    private void MoveScrolled()
    {
        areas = null;
        NeedsDrawing = true;
    }

    // Everything is placed when something first needs to know where it is.
    private Rect?[] Areas()
    {
        if (areas is not null)
            return areas;

        unscrolled ??= InterfaceLayout.Arrange(Document, Width, Height, this, typeface, IsTitleAbove);
        areas = [.. unscrolled];
        Rect corner = Document.Window.IsResizable
            ? new(Width - DesktopLook.GripSize, Height - DesktopLook.GripSize, DesktopLook.GripSize, DesktopLook.GripSize)
            : default;
        foreach (var control in controls)
        {
            if (control is null)
                continue;

            // A page comes before what's on it, so it has settled how far down it is by the time they're placed.
            var area = areas[control.Element.Index];
            control.Arrange(area ?? default, corner);
            if (control is ScrollControl page && area is not null)
                MoveWhatsOn(page, areas);
            if (area is not { IsEmpty: false } || control is ScrollControl { Bar.IsShown: false })
                LetGoOf(control);
        }

        return areas;
    }

    private static void MoveWhatsOn(ScrollControl page, Rect?[] areas)
    {
        var scroll = (ScrollElement)page.Element;
        page.SetLength(areas[scroll.Children[^1].Index]!.Value.Bottom + scroll.Padding - page.Area.Y);
        if (page.Bar.Offset == 0)
            return;
        for (var index = scroll.Index + 1; index <= LastIn(scroll); index++)
            areas[index] = areas[index]?.Offset(0, -page.Bar.Offset);
    }

    // The page the keyboard is on, or else the first that has somewhere to go.
    private ScrollControl? PageForKeys()
    {
        if (focused is not null && pages[focused.Element.Index] is { } around)
            return around;
        return (ScrollControl?)Array.Find(controls, control => control is ScrollControl { Bar.IsShown: true, Area.IsEmpty: false });
    }

    private void LetGoOf(Control control)
    {
        if (focused == control)
            LeaveFocus();
        if (held == control)
            ReleasePointer();
    }

    private bool CanFocus(Control control) => control.TakesKeyboard && !control.IsDisabled && !control.Area.IsEmpty
        && (control is not ScrollControl page || NeedsKeyboard(page));

    // With something on it to go to, that brings the rest into view. Without, the page itself has to be somewhere to go.
    private bool NeedsKeyboard(ScrollControl page) =>
        page.Bar.IsShown && !Array.Exists(controls, control => control is not null && pages[control.Element.Index] == page && CanFocus(control));

    private void MoveFocus(Control control, bool isFromKeyboard)
    {
        NeedsDrawing = true;
        ShowsFocus = isFromKeyboard;
        if (focused == control)
            return;
        var left = focused;
        focused = control;
        left?.KeyboardLeft();
        control.KeyboardCame(isFromKeyboard);

        // A click is on something in sight already, and moving it would take it from under the mouse.
        if (isFromKeyboard)
            Reveal(control.Element, control.KeyboardPlace);
    }

    private void LeaveFocus()
    {
        var left = focused;
        focused = null;
        NeedsDrawing = true;
        left?.KeyboardLeft();
    }

    private void Tab(int step)
    {
        var from = focused is null ? (step > 0 ? -1 : controls.Length) : focused.Element.Index;
        for (var tried = 0; tried < controls.Length; tried++)
        {
            from = (from + step + controls.Length) % controls.Length;
            if (controls[from] is not { } control || !CanFocus(control))
                continue;
            MoveFocus(control, isFromKeyboard: true);
            return;
        }
    }

    private ButtonControl? ButtonFor(KeyPress key) => key.Key switch
    {
        DesktopKey.Enter => Default,
        DesktopKey.Character => WithKey(new ButtonKey(key.Character)),
        DesktopKey.Escape => WithKey(new ButtonKey(NamedKey.Escape)),
        DesktopKey.Backspace => WithKey(new ButtonKey(NamedKey.Backspace)),
        DesktopKey.Delete => WithKey(new ButtonKey(NamedKey.Delete)),
        _ => null,
    };

    private ButtonControl? WithKey(ButtonKey key) =>
        (ButtonControl?)Array.Find(controls, control => control is ButtonControl button && button.Button.Keys.Contains(key));
}
