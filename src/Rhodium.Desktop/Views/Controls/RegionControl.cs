using Rhodium.Desktop.Drawing;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views.Controls;

/// <summary>Something drawn in a region: words, a picture, or else a filled rectangle.</summary>
/// <param name="Place">Where it goes, from the region's top left corner. Words only use where it starts.</param>
/// <param name="Color">What it's filled with, or the colour of the words.</param>
public sealed record RegionShape(Rect Place, ColorValue Color)
{
    public int Corners { get; init; }

    public string? Text { get; init; }

    public SizeValue? Size { get; init; }

    public Picture? Picture { get; init; }
}

/// <summary>What code draws in a region. It keeps the shapes, so drawing the window never has to ask the app.</summary>
internal sealed class RegionControl(RegionElement element, IControlHost host) : Control(element, host)
{
    // Where the mouse was last, while its button is down.
    private (int X, int Y)? held;
    private (int Width, int Height)? size;

    public RegionElement Region => (RegionElement)Element;

    public IReadOnlyList<RegionShape> Shapes { get; private set; } = [];

    /// <summary>Where its shapes are measured from, and what they're cut off by.</summary>
    public Rect Inside => Region.HasFrame ? Area.Inset(1) : Area;

    /// <summary>Only the app knows what's in it, so the keyboard goes past. The app gives another way to do what it does.</summary>
    public override bool TakesKeyboard => false;

    // The reader has made sure it has a height of its own.
    public override int HeightAt(int width) => 0;

    public void Draw(IReadOnlyList<RegionShape> shapes) => Shapes = shapes;

    public override void PointerDown(int x, int y, int clicks)
    {
        held = (x, y);
        ReportPoint(ViewEventKind.Pressed);
    }

    public override void PointerMoved(int x, int y)
    {
        if (held is null || held == (x, y))
            return;
        held = (x, y);
        ReportPoint(ViewEventKind.Moved);
    }

    // However it ends, the app hears that it has.
    public override void PointerLost()
    {
        if (held is not null)
            ReportPoint(ViewEventKind.Released);
        held = null;
    }

    protected override void Arranged(Rect corner)
    {
        // It's told about a new size, not about the first one or about being hidden.
        if (Area.IsEmpty)
            return;
        var now = (Inside.Width, Inside.Height);
        var isNew = size is { } known && known != now;
        size = now;
        if (isNew)
            ReportSize();
    }

    /// <summary>Tells the app how big it is, unless it's hidden.</summary>
    public void ReportSize()
    {
        if (size is { } now)
            Host.Report(new ViewEvent(Element.Name!, ViewEventKind.Resized) { Size = now });
    }

    private void ReportPoint(ViewEventKind kind) =>
        Host.Report(new ViewEvent(Element.Name!, kind) { Point = (held!.Value.X - Inside.X, held.Value.Y - Inside.Y) });
}
