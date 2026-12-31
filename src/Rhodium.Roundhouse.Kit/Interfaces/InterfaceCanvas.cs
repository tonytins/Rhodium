using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Previews;
using Rhodium.Desktop.Shells;
using Rhodium.Interface.Documents;
using Rhodium.Roundhouse.Designing;

namespace Rhodium.Roundhouse.Interfaces;

/// <summary>How the canvas shows an interface. It's Rhodium's look, and has nothing to do with Roundhouse's.</summary>
public sealed record CanvasOptions
{
    /// <summary>The screens there are to choose from.</summary>
    public static readonly IReadOnlyList<(int Width, int Height)> Screens = [(1024, 768), (1280, 800), (1920, 1080)];

    public ShellKind Shell { get; init; }

    public bool IsDark { get; init; }

    /// <summary>How big the screen is, for anything but a window.</summary>
    public (int Width, int Height) Screen { get; init; } = Screens[0];
}

/// <summary>Something the canvas says the name of, since only the app's code gives it anything to show.</summary>
public sealed record UnfilledPlace(string Name, Rect Place);

/// <summary>An interface drawn by Rhodium's own code, and where each element of its text is in the picture.</summary>
public sealed class InterfaceCanvas
{
    private readonly InterfacePreview preview;
    private readonly InterfaceReading reading;
    private readonly SystemFiles system;
    private readonly CanvasOptions options;

    private InterfaceCanvas(InterfacePreview preview, InterfaceReading reading, SystemFiles system, CanvasOptions options)
    {
        (this.preview, this.reading, this.system, this.options) = (preview, reading, system, options);
        Pixels = new int[Width * Height];
        Draw();
    }

    /// <summary>The picture, row by row, each 0xAARRGGBB.</summary>
    public int[] Pixels { get; }

    public int Width => preview.Size.Width;

    public int Height => preview.Size.Height;

    /// <summary>Whether it's on a screen, rather than a window by itself.</summary>
    public bool IsOnScreen => preview.IsOnScreen;

    /// <summary>Where the interface is in the picture.</summary>
    public Rect Area => preview.Area;

    /// <summary>What's only a name until code fills it.</summary>
    public IReadOnlyList<UnfilledPlace> Unfilled =>
        [.. preview.Unfilled.Where(one => one.Element.Name is not null).Select(one => new UnfilledPlace(one.Element.Name!, one.Place))];

    /// <summary>Draws an interface.</summary>
    /// <returns>The canvas, or why there can't be one.</returns>
    public static (InterfaceCanvas? Canvas, string? Problem) Make(InterfaceReading reading, InterfaceHome home, SystemFiles system, CanvasOptions options)
    {
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentNullException.ThrowIfNull(home);
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(options);
        var size = reading.Document.Window;
        if (size.Kind == DocumentKind.Window
            && (size.Width > Picture.LongestSide || size.Height > Picture.LongestSide || (long)size.Width * size.Height > Picture.MostPixels))
            return (null, Words.With("tooBigToDraw", $"{size.Width}", $"{size.Height}"));

        Appearance appearance = new() { IsDark = options.IsDark };
        var (width, height) = options.Screen;
        PreviewStage stage = new(width, height, options.Shell, appearance)
        {
            Wallpaper = size.Kind == DocumentKind.Window ? null : system.Wallpaper(width, height, appearance),
        };
        InterfacePreview preview = new(reading.Document, home.Owner, stage, system.Typeface, system.Text, home.FindPicture);
        return (new InterfaceCanvas(preview, reading, system, options), null);
    }

    /// <summary>Where an element is in the picture, or empty when it isn't there.</summary>
    public Rect PlaceOf(int element)
    {
        if (element == reading.KindElement)
            return preview.StatusPlace is { IsEmpty: false } item ? item : preview.Area;
        return reading.ShownAs(element) is { } shown ? preview.PlaceOf(shown) : default;
    }

    /// <summary>What places an element: the stack it's in, or the room it's measured in.</summary>
    public Rect HolderOf(int element)
    {
        if (MeasuresOf(element) is { } own)
            return own.Room.Intersect(preview.Content);
        var parent = reading.Xml.Children[element].Parent;
        return parent >= 0 && reading.ShownAs(parent) is StackElement or FormElement or RowElement or ScrollElement ? PlaceOf(parent) : default;
    }

    /// <summary>Where an element with a place of its own is in its room, or <see langword="null"/> for any other, or one that isn't there.</summary>
    public ElementPlace? MeasuresOf(int element) =>
        reading.HasPlace(element) && preview.MeasuresOf(reading.ShownAs(element)!) is var (area, room) ? new ElementPlace(area, room) : null;

    /// <summary>How tall an element came out, or <see langword="null"/> when it isn't there.</summary>
    public int? HeightOf(int element) => reading.ShownAs(element) is { } shown ? preview.MeasuresOf(shown)?.Area.Height : null;

    /// <summary>A line to each edge that holds an element with a place of its own.</summary>
    public IReadOnlyList<Rect> PinsOf(int element)
    {
        if (MeasuresOf(element) is not { } place)
            return [];
        var (area, room) = (place.Area, place.Room);
        var source = reading.Xml.Children[element];
        var (middle, centre) = (area.Y + (area.Height / 2), area.X + (area.Width / 2));
        List<Rect> pins = [];
        if (source["x"] is not null)
            pins.Add(new Rect(room.X, middle, place["x"], 1));
        if (source["right"] is not null)
            pins.Add(new Rect(area.Right, middle, place["right"], 1));
        if (source["y"] is not null)
            pins.Add(new Rect(centre, room.Y, 1, place["y"]));
        if (source["bottom"] is not null)
            pins.Add(new Rect(centre, area.Bottom, 1, place["bottom"]));
        return [.. pins.Where(pin => pin is { Width: > 0, Height: > 0 })];
    }

    /// <summary>The innermost element at a point, or <see langword="null"/> outside the interface.</summary>
    public int? ElementAt(int x, int y)
    {
        if (preview.StatusPlace.Contains(x, y))
            return reading.KindElement;
        if (!preview.Area.Contains(x, y))
            return null;
        return preview.At(x, y) is { } shown ? reading.Document.SourceOf(shown) : reading.KindElement;
    }

    /// <summary>Turns to where an element is, such as the pane it's on, and draws that.</summary>
    public void Reveal(int element)
    {
        if (reading.ShownAs(element) is not { } shown)
            return;
        preview.Reveal(shown);
        Draw();
    }

    private void Draw()
    {
        // What's behind the windows with no wallpaper, so a window looks here as it will there.
        var behind = new DesktopLook(new Appearance { IsDark = options.IsDark }).Backdrop;
        preview.Draw(new FramePainter(Pixels, Width, Height, system.Typeface), behind);
    }
}
