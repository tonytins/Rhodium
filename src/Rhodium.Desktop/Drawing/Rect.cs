namespace Rhodium.Desktop.Drawing;

/// <summary>An area in pixels, from its top left corner.</summary>
public readonly record struct Rect(int X, int Y, int Width, int Height)
{
    /// <summary>Just past its right edge.</summary>
    public int Right => X + Width;

    /// <summary>Just past its bottom edge.</summary>
    public int Bottom => Y + Height;

    public bool IsEmpty => Width <= 0 || Height <= 0;

    public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;

    /// <summary>The same area, moved.</summary>
    public Rect Offset(int x, int y) => this with { X = X + x, Y = Y + y };

    /// <summary>The area with <paramref name="amount"/> taken off every side, or added when it's negative.</summary>
    public Rect Inset(int amount) => Inset(amount, amount);

    /// <summary>The area with some taken off its sides, and some off its top and bottom.</summary>
    public Rect Inset(int sides, int ends) =>
        new(X + sides, Y + ends, Math.Max(0, Width - (2 * sides)), Math.Max(0, Height - (2 * ends)));

    /// <summary>The part both areas cover, which is empty when they don't meet.</summary>
    public Rect Intersect(Rect other)
    {
        var x = Math.Max(X, other.X);
        var y = Math.Max(Y, other.Y);
        return new(x, y, Math.Max(0, Math.Min(Right, other.Right) - x), Math.Max(0, Math.Min(Bottom, other.Bottom) - y));
    }
}

/// <summary>How far an area's corners are rounded, at its top and its bottom.</summary>
public readonly record struct Corners(int Top, int Bottom)
{
    public static readonly Corners Square;

    /// <summary>All four the same.</summary>
    public static Corners All(int radius) => new(radius, radius);

    /// <summary>The corners an area inside this one needs, <paramref name="amount"/> in from its edge, to look even.</summary>
    public Corners Inset(int amount) => new(Math.Max(0, Top - amount), Math.Max(0, Bottom - amount));

    /// <summary>The corners an area around this one needs, <paramref name="amount"/> out from its edge. A square one stays square.</summary>
    public Corners Outset(int amount) => new(Top == 0 ? 0 : Top + amount, Bottom == 0 ? 0 : Bottom + amount);
}
