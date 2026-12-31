using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Rhodium.Roundhouse.Documents;
using Rhodium.Roundhouse.Interfaces;
using Rhodium.Roundhouse.Look;
using Place = Rhodium.Desktop.Drawing.Rect;

namespace Rhodium.Roundhouse.Panes;

/// <summary>
/// The interface as Rhodium draws it, with a mark around what's chosen. The picture is the kit's. This shows it, and says what was clicked.
/// </summary>
public sealed class InterfaceCanvasView : Control
{
    /// <summary>The room around a screen.</summary>
    public const double Margins = 16;

    private static readonly Typeface NameFace = new("avares://Roundhouse/Fonts#Fira Code");
    private static readonly Pen DarkRing = new(new SolidColorBrush(Color.FromArgb(184, 12, 14, 19)), 5);
    private static readonly Pen WhiteMark = new(Brushes.White, 2);
    private static readonly Pen WhiteHolder = new(Brushes.White, 1, new DashStyle([4, 3], 0));

    private InterfaceCanvas? canvas;
    private WriteableBitmap? picture;
    private ThemeVariant shownIn = ThemeVariant.Light;

    static InterfaceCanvasView()
    {
        FocusableProperty.OverrideDefaultValue<InterfaceCanvasView>(true);
        ClipToBoundsProperty.OverrideDefaultValue<InterfaceCanvasView>(true);
    }

    public InterfaceCanvasView()
    {
        AutomationProperties.SetName(this, Words.Of("canvas"));
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    /// <summary>An element was clicked.</summary>
    public event Action<int>? Chose;

    /// <summary>A key asks for the next element, which is 1, or the one before, which is -1.</summary>
    public event Action<int>? Stepped;

    /// <summary>Escape asks for what the chosen element is in.</summary>
    public event Action? SteppedOut;

    /// <summary>A key asks for the chosen element to go.</summary>
    public event Action? Deleted;

    /// <summary>Whether a picture that's too big is made smaller, rather than scrolled.</summary>
    public bool IsFit
    {
        get;
        set
        {
            field = value;
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    /// <summary>The element that's marked.</summary>
    public int? Chosen { get; private set; }

    /// <summary>How big the picture is shown, where 1 is a pixel for a pixel.</summary>
    public double Scale => canvas is null || !IsFit
        ? 1
        : Math.Clamp(Math.Min((Bounds.Width - (2 * Margins)) / canvas.Width, (Bounds.Height - (2 * Margins)) / canvas.Height), 0.05, 1);

    /// <summary>Whether the picture has room at its full size.</summary>
    public bool FitsIn(Size room) => canvas is null || (canvas.Width <= room.Width && canvas.Height <= room.Height);

    /// <summary>Shows a picture, or nothing.</summary>
    /// <param name="isDark">Whether Rhodium is dark in it, which has nothing to do with Roundhouse.</param>
    public void Show(InterfaceCanvas? canvas, int? chosen, bool isDark)
    {
        (this.canvas, Chosen) = (canvas, chosen);
        shownIn = isDark ? ThemeVariant.Dark : ThemeVariant.Light;
        if (canvas is null)
            picture = null;
        else
            Copy(canvas);
        InvalidateMeasure();
        InvalidateVisual();
    }

    /// <summary>Scrolls to what's chosen.</summary>
    public void RevealChosen()
    {
        if (canvas is not null && Chosen is { } chosen && canvas.PlaceOf(chosen) is { IsEmpty: false } place)
            this.BringIntoView(OnView(place).Inflate(Margins));
    }

    /// <summary>Where a part of the picture is in this control.</summary>
    internal Rect OnView(Place place)
    {
        var (origin, scale) = (Origin, Scale);
        return new Rect(origin.X + (place.X * scale), origin.Y + (place.Y * scale), place.Width * scale, place.Height * scale);
    }

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.FillRectangle(InRhodium("CanvasBack"), new Rect(Bounds.Size));

        // It's what was last read, so it stays, turned off.
        using (context.PushOpacity(IsEffectivelyEnabled ? 1 : 0.5))
            DrawCanvas(context);
        if (Classes.Contains(":focus-visible"))
            context.DrawRectangle(new Pen(Skin.Brush(this, "AccentLine"), 2), new Rect(Bounds.Size).Deflate(1));
    }

    protected override Size MeasureOverride(Size availableSize) => canvas is null || IsFit ? default : new Size(canvas.Width, canvas.Height);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerPressed(e);
        Focus(NavigationMethod.Pointer);
        if (canvas is null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        var at = (e.GetPosition(this) - Origin) / Scale;
        if (canvas.ElementAt((int)Math.Floor(at.X), (int)Math.Floor(at.Y)) is { } element)
            Chose?.Invoke(element);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        if (e.Handled || e.KeyModifiers != KeyModifiers.None)
            return;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Down or Key.Right:
                Stepped?.Invoke(1);
                break;
            case Key.Up or Key.Left:
                Stepped?.Invoke(-1);
                break;
            case Key.Escape:
                SteppedOut?.Invoke();
                break;
            case Key.Delete or Key.Back:
                Deleted?.Invoke();
                break;
            default:
                e.Handled = false;
                break;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == IsEffectivelyEnabledProperty)
            InvalidateVisual();
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        InvalidateVisual();
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        InvalidateVisual();
    }

    // On a whole pixel, or every one of the picture's would be spread over two.
    private Point Origin
    {
        get
        {
            if (canvas is null)
                return default;
            var scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
            double Whole(double place) => Math.Max(0, Math.Floor(place * scaling) / scaling);
            return new Point(Whole((Bounds.Width - (canvas.Width * Scale)) / 2), Whole((Bounds.Height - (canvas.Height * Scale)) / 2));
        }
    }

    private void Copy(InterfaceCanvas canvas)
    {
        // A new one each time, since the last may still be on its way to the screen.
        picture = new WriteableBitmap(new PixelSize(canvas.Width, canvas.Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
        using var pixels = picture.Lock();
        for (var row = 0; row < canvas.Height; row++)
            Marshal.Copy(canvas.Pixels, row * canvas.Width, pixels.Address + (row * pixels.RowBytes), canvas.Width);
    }

    private void DrawCanvas(DrawingContext context)
    {
        if (canvas is null || picture is null)
            return;
        var scale = Scale;

        // A pixel for a whole number of pixels is shown exactly. Anything between has to be smoothed.
        var dots = scale * (TopLevel.GetTopLevel(this)?.RenderScaling ?? 1);
        var mode = dots == Math.Floor(dots) ? BitmapInterpolationMode.None : BitmapInterpolationMode.HighQuality;
        using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = mode }))
            context.DrawImage(picture, new Rect(picture.Size), OnView(new Place(0, 0, canvas.Width, canvas.Height)));
        DrawNames(context);
        if (Chosen is { } chosen)
            DrawMarks(context, chosen);
    }

    private void DrawNames(DrawingContext context)
    {
        foreach (var (name, place) in canvas!.Unfilled)
        {
            var room = OnView(place).Deflate(2);
            FormattedText words = new(name, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, NameFace, 11, InRhodium("SecondaryInk"));
            if (words.Width <= room.Width && words.Height <= room.Height + 4)
                context.DrawText(words, new Point(room.Center.X - (words.Width / 2), room.Center.Y - (words.Height / 2)));
        }
    }

    private void DrawMarks(DrawingContext context, int chosen)
    {
        // Over a wallpaper no accent is sure to be seen, so there it's white with a dark ring.
        var onScreen = canvas!.IsOnScreen;
        if (canvas.HolderOf(chosen) is { IsEmpty: false } holder)
            context.DrawRectangle(null, onScreen ? WhiteHolder : new Pen(InRhodium("SecondaryInk"), 1, new DashStyle([4, 3], 0)), OnView(holder).Inflate(2.5), 4, 4);
        foreach (var pin in canvas.PinsOf(chosen))
            DrawPin(context, OnView(pin), onScreen);
        if (canvas.PlaceOf(chosen) is not { IsEmpty: false } place)
            return;

        // What reaches the edge is marked inside it, where it can be seen.
        var mark = OnView(place).Inflate(3).Intersect(new Rect(Bounds.Size).Deflate(3)).Intersect(OnView(new Place(0, 0, canvas.Width, canvas.Height)).Deflate(onScreen ? 3 : 0));
        if (onScreen)
            context.DrawRectangle(null, DarkRing, mark, 4, 4);
        context.DrawRectangle(null, onScreen ? WhiteMark : new Pen(InRhodium("AccentLine"), 2), mark, 4, 4);
    }

    // A line to an edge, as thin on a small picture as on a full one.
    private void DrawPin(DrawingContext context, Rect pin, bool onScreen)
    {
        var line = pin.Width >= pin.Height ? new Rect(pin.X, pin.Y, pin.Width, 1) : new Rect(pin.X, pin.Y, 1, pin.Height);
        if (onScreen)
            context.FillRectangle(DarkRing.Brush!, line.Inflate(1));
        context.FillRectangle(onScreen ? Brushes.White : InRhodium("AccentLine"), line);
    }

    // What's drawn over the picture goes by its appearance, and not Roundhouse's.
    private IBrush InRhodium(string name) => this.TryFindResource(name, shownIn, out var found) ? (IBrush)found! : Brushes.Gray;
}
