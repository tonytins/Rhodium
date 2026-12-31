using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Shells;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Views.Controls;
using Rhodium.Desktop.Windows;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Previews;

/// <summary>What an interface is shown on.</summary>
/// <param name="Width">How wide the screen is, for anything but a window.</param>
/// <param name="Height">How tall the screen is.</param>
/// <param name="Shell">How the desktop is arranged.</param>
/// <param name="Appearance">How it looks. Nothing moves, whatever this says.</param>
/// <param name="Wallpaper">What's behind the windows, as big as the screen, or <see langword="null"/> for a plain colour.</param>
public sealed record PreviewStage(int Width, int Height, ShellKind Shell, Appearance Appearance, Picture? Wallpaper = null);

/// <summary>What the interface belongs to.</summary>
/// <param name="Name">What the app is called, which a window's title and the menus say.</param>
public sealed record PreviewOwner(string Name)
{
    /// <summary>Whether it's an app that can have the desktop, so a shell screen that the wallpaper shows through is that.</summary>
    public bool HasDesktop { get; init; }

    /// <summary>Whether it's a part of the system that has the whole screen, as the lock screen does, rather than an app's.</summary>
    public bool IsSystem { get; init; }
}

/// <summary>
/// An interface as the desktop shows it, with nothing of its app's running, for Roundhouse's canvas. It opens the interface on a desktop of
/// its own, so what's drawn is what Rhodium would draw. A window is by itself, and everything else is on a screen, where the system puts it.
/// </summary>
public sealed class InterfacePreview
{
    /// <summary>The room around a window, which its shadow falls in.</summary>
    public const int WindowMargin = 32;

    // Enough to look like a shelf, with nothing made up about what's on it.
    private const int BlankItems = 5;

    private const string StandInPanel = """<Interface><Panel/><Shelf name="shelf"/></Interface>""";

    private readonly InterfaceView view;
    private readonly DesktopWindow window;
    private readonly DesktopSession session;
    private readonly DesktopLook look;
    private readonly PreviewStage stage;
    private readonly bool isAlone;

    /// <param name="pictures">Finds a picture by the path the document gives, or gives <see langword="null"/>.</param>
    /// <param name="text">The system's own words, for its menus.</param>
    public InterfacePreview(
        InterfaceDocument document, PreviewOwner owner, PreviewStage stage, ITypeface typeface, DesktopText text, Func<string, Picture?>? pictures = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(stage);
        this.stage = stage;
        look = new DesktopLook(stage.Appearance with { HasMotion = false });
        Document = document;
        view = new InterfaceView(document, typeface, pictures);
        window = new DesktopWindow(document.Window.Status?.Title ?? owner.Name, view) { App = new DesktopApp(owner.Name) { Quit = () => { } } };
        IsOnScreen = document.Window.Kind != DocumentKind.Window;
        isAlone = owner.IsSystem && document.Window.Kind == DocumentKind.Shell;

        // The session gives a window its menus. The screen is only for what's on one, so this one is as big as the window needs.
        WindowManager windows = new() { Shell = stage.Shell };
        var (width, height) = IsOnScreen ? (stage.Width, stage.Height) : (view.Width + (WindowMargin * 2), view.Height + (WindowMargin * 4));
        session = new DesktopSession(width, height, windows, look, new Dialogs(windows, typeface, text, ""), new Clipboard());
        session.Show(look, stage.Wallpaper);
        if (isAlone)
        {
            Rect screen = new(0, 0, width, height);
            window.Fill(screen, screen);
            Size = (width, height);
            return;
        }

        Open(windows, typeface, owner);
        if (IsOnScreen)
        {
            Size = (width, height);
            return;
        }

        window.Place(WindowMargin, WindowMargin);
        Size = (window.Area.Width + (WindowMargin * 2), window.Area.Height + (WindowMargin * 2));
    }

    public InterfaceDocument Document { get; }

    /// <summary>Whether it's on a screen, rather than a window by itself.</summary>
    public bool IsOnScreen { get; }

    /// <summary>How big the picture is.</summary>
    public (int Width, int Height) Size { get; }

    /// <summary>Where the interface itself is in the picture, its frame included.</summary>
    public Rect Area => window.Area;

    /// <summary>Where its controls are measured from, and the room they have.</summary>
    public Rect Content => window.Content;

    /// <summary>Where a status item is in the system's bar, or empty for anything else.</summary>
    public Rect StatusPlace => Document.Window.Kind == DocumentKind.StatusItem ? session.PlaceOf(window) : default;

    /// <summary>Where a shelf's items are, since code says what they are.</summary>
    public IReadOnlyList<Rect> ShelfPlaces => Document.Roots is [ShelfElement shelf, ..]
        ? [.. Enumerable.Range(0, BlankItems).Select(index => view.PlaceOf(shelf, index)).OfType<Rect>().Select(OnPicture)]
        : [];

    /// <summary>
    /// What only code fills, such as a list with no items, where nothing would show. Empty text isn't given room by the system, so its place
    /// can be empty too.
    /// </summary>
    public IReadOnlyList<(InterfaceElement Element, Rect Place)> Unfilled =>
        [.. Document.Elements.Where(IsUnfilled).Select(element => (element, PlaceOf(element))).Where(one => !one.Item2.IsEmpty)];

    /// <summary>Where an element is in the picture. It's empty while its pane or its tab isn't shown, or it's scrolled out of sight.</summary>
    public Rect PlaceOf(InterfaceElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return view.IsShown(element) ? OnPicture(view.AreaOf(element).Intersect(view.PartOf(element))) : default;
    }

    /// <summary>
    /// Where an element is laid out, whether or not all of it can be seen, and the room it's measured in: its tab's, or the content's. It's
    /// <see langword="null"/> while its pane or its tab isn't shown.
    /// </summary>
    public (Rect Area, Rect Room)? MeasuresOf(InterfaceElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (!view.IsShown(element))
            return null;
        var room = HoldersOf(element).LastOrDefault(holder => holder is TabElement) is { } tab ? view.AreaOf(tab) : new Rect(0, 0, Content.Width, Content.Height);

        // An empty one still has a place, which is what matters here.
        return (view.AreaOf(element).Offset(Content.X, Content.Y), room.Offset(Content.X, Content.Y));
    }

    /// <summary>The innermost element at a point in the picture, or <see langword="null"/>.</summary>
    public InterfaceElement? At(int x, int y)
    {
        // What's in something comes after it, and what's drawn later is on top.
        for (var index = Document.Elements.Count - 1; index >= 0; index--)
        {
            if (PlaceOf(Document.Elements[index]).Contains(x, y))
                return Document.Elements[index];
        }

        return null;
    }

    /// <summary>Turns to the pane and the tab an element is in, and scrolls to it, so it can be seen.</summary>
    public void Reveal(InterfaceElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        foreach (var holder in HoldersOf(element))
        {
            if (holder is PaneElement { Name: { } name })
                ShowPane(name);
            else if (holder is TabElement tab)
                ShowTab(tab);
        }

        view.Reveal(element);
        view.TakeEvents();
    }

    /// <summary>Draws it.</summary>
    /// <param name="behind">What's behind a window by itself.</param>
    public void Draw(IPainter painter, Color behind)
    {
        ArgumentNullException.ThrowIfNull(painter);
        if (isAlone)
        {
            Rect screen = new(0, 0, stage.Width, stage.Height);
            if (stage.Wallpaper is { } wallpaper)
                painter.DrawPicture(wallpaper, screen);
            else
                painter.Fill(screen, Corners.Square, new Paint(look.Backdrop));
            WindowPainter.Draw(painter, look, window, isFront: true, down: null);
        }
        else if (IsOnScreen)
        {
            session.Draw(painter);
        }
        else
        {
            painter.Fill(new Rect(0, 0, Size.Width, Size.Height), Corners.Square, new Paint(behind));
            WindowPainter.Draw(painter, look, window, isFront: true, down: null);
        }
    }

    private void Open(WindowManager windows, ITypeface typeface, PreviewOwner owner)
    {
        var kind = Document.Window.Kind;
        if (IsOnScreen && kind != DocumentKind.Panel)
        {
            DesktopWindow panel = new("", new InterfaceView(InterfaceReader.Parse(StandInPanel), typeface));
            FillShelf(panel.View);
            windows.Open(panel);
        }

        if (kind == DocumentKind.Panel)
            FillShelf(view);

        // An app can use one document for its desktop and for a screen of its own. One that hides the wallpaper shows more as a screen.
        if (kind == DocumentKind.Shell && owner.HasDesktop && look.Background(Document.Window.Style) is null)
            windows.OpenDesktop(window);
        else
            windows.Open(window);

        // The first frame gives everything a place, and the second lets a drawer get to where it's going.
        Update(-1, -1, isButtonDown: false);
        Update(-1, -1, isButtonDown: false);
        if (kind == DocumentKind.StatusItem && session.PlaceOf(window) is { IsEmpty: false } place)
        {
            var (x, y) = (place.X + (place.Width / 2), place.Y + (place.Height / 2));
            Update(x, y, isButtonDown: true);
            Update(x, y, isButtonDown: false);
        }
    }

    private void Update(int x, int y, bool isButtonDown) => session.Update(new DesktopInput(x, y, isButtonDown, [], TimeSpan.Zero));

    private static void FillShelf(InterfaceView view)
    {
        if (view.Document.Roots is [ShelfElement shelf, ..])
            view.SetItems(shelf, [.. Enumerable.Repeat(new ShelfItem(null, ""), BlankItems)]);
    }

    private Rect OnPicture(Rect place) => place.IsEmpty ? default : place.Offset(Content.X, Content.Y);

    private static bool IsUnfilled(InterfaceElement element) => element switch
    {
        ChoiceElement choice => choice.Items.Count == 0,
        RegionElement => true,
        TextElement text => text.Text.Length == 0,
        _ => false,
    };

    private void ShowPane(string name)
    {
        foreach (var element in Document.Elements)
        {
            if (element is ButtonElement { Pane: { } pane } button && pane == name)
                view.SetChecked(button, true);
            else if (element is ItemsElement items && items.Items.ToList().FindIndex(item => item.Pane == name) is >= 0 and var index)
                view.SetChosen(items, index);
        }
    }

    private void ShowTab(TabElement tab)
    {
        foreach (var tabs in Document.Elements.OfType<TabsElement>())
        {
            if (tabs.Tabs.ToList().IndexOf(tab) is >= 0 and var index)
                view.SetChosen(tabs, index);
        }
    }

    // Outermost first, since a tab can be in a pane.
    private List<InterfaceElement> HoldersOf(InterfaceElement element)
    {
        List<InterfaceElement> holders = [];
        IEnumerable<InterfaceElement> within =
            [.. Document.Roots.Concat(new InterfaceElement?[] { Document.Toolbar, Document.Sidebar }.OfType<InterfaceElement>()).OrderBy(root => root.Index)];
        while (within.LastOrDefault(one => one.Index <= element.Index) is { } holder && !ReferenceEquals(holder, element))
        {
            holders.Add(holder);
            within = InsideOf(holder);
        }

        return holders;
    }

    private static IEnumerable<InterfaceElement> InsideOf(InterfaceElement holder) => holder switch
    {
        StackElement stack => stack.Children,
        FormElement form => form.Rows,
        RowElement row => row.Children,
        ScrollElement scroll => scroll.Children,
        TabsElement tabs => tabs.Tabs,
        TabElement tab => tab.Children,
        PaneElement pane => pane.Children,
        _ => [],
    };
}
