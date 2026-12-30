using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Shells;

namespace Rhodium.Desktop.Menus;

/// <summary>A menu that's open: its lines, where they are, and which one is lit.</summary>
internal sealed class OpenMenu
{
    public const int TextSize = 13;
    public const int TextLeft = 24;

    /// <summary>Where the words start in a menu with icons down its side.</summary>
    public const int TextLeftWithIcons = 32;

    /// <summary>Where those icons are.</summary>
    public const int IconLeft = 9;
    public const int TextRight = 12;
    public const int Ends = 4;
    public const int SeparatorHeight = 9;

    private const int LeastWidth = 196;
    private const int MostWidth = 420;
    private const int ShortcutGap = 26;
    private readonly Rect[] rows;

    private OpenMenu(IReadOnlyList<MenuLine> lines, Rect area)
    {
        Lines = lines;
        Area = area;
        rows = new Rect[lines.Count];
        var y = area.Y + Ends;
        for (var index = 0; index < rows.Length; index++)
        {
            var height = HeightOf(lines[index]);
            rows[index] = new Rect(area.X, y, area.Width, height);
            y += height;
        }
    }

    public IReadOnlyList<MenuLine> Lines { get; }

    public Rect Area { get; }

    /// <summary>Whether it's over its title rather than under it.</summary>
    public bool IsUpwards { get; private init; }

    /// <summary>How far in its words are.</summary>
    public int WordsLeft => WordsLeftIn(Lines);

    /// <summary>The line that's lit, or -1.</summary>
    public int Lit { get; private set; } = -1;

    public MenuLine? LitLine => Lit < 0 ? null : Lines[Lit];

    /// <summary>A menu under its title, or over it where there isn't the room, as there never is under a bar along the bottom.</summary>
    public static OpenMenu From(Rect title, IReadOnlyList<MenuLine> lines, ITypeface typeface, DesktopRoom room)
    {
        var (width, height) = SizeOf(lines, typeface);
        var inside = room.Inside;
        var x = Math.Max(inside.X, Math.Min(title.X, inside.Right - width - 1));
        var isUpwards = title.Bottom + height > inside.Bottom && (title.Y >= inside.Bottom || title.Y - height >= inside.Y);
        var y = isUpwards ? title.Y - height : Math.Min(title.Bottom, inside.Bottom - height - 1);
        return new OpenMenu(lines, new Rect(x, Math.Max(inside.Y, y), width, height)) { IsUpwards = isUpwards };
    }

    /// <summary>A submenu beside its line, on whichever side has room.</summary>
    public static OpenMenu Beside(Rect line, IReadOnlyList<MenuLine> lines, ITypeface typeface, DesktopRoom room)
    {
        var (width, height) = SizeOf(lines, typeface);
        var inside = room.Inside;
        var x = line.Right + width < inside.Right ? line.Right : Math.Max(inside.X, line.X - width);
        var y = Math.Max(inside.Y + 1, Math.Min(line.Y - Ends, inside.Bottom - height - 1));
        return new OpenMenu(lines, new Rect(x, y, width, height));
    }

    public Rect RowAt(int index) => rows[index];

    /// <summary>The line at a point, or -1 on a separator or past the ends.</summary>
    public int At(int x, int y)
    {
        var index = Array.FindIndex(rows, row => row.Contains(x, y));
        return index >= 0 && Lines[index].IsSeparator ? -1 : index;
    }

    /// <summary>Lights a line, or none for -1 or one that can't be chosen.</summary>
    /// <returns>Whether that changed anything.</returns>
    public bool Light(int index)
    {
        if (index >= 0 && !Lines[index].CanChoose)
            index = -1;
        if (index == Lit)
            return false;
        Lit = index;
        return true;
    }

    /// <summary>Lights the next line that can be chosen and passes a test, going around past the end.</summary>
    public void Move(int step, Func<MenuLine, bool>? test = null)
    {
        var from = Lit < 0 && step < 0 ? Lines.Count : Lit;
        for (var tried = 0; tried < Lines.Count; tried++)
        {
            from = (from + step + Lines.Count) % Lines.Count;
            if (!Lines[from].CanChoose || test?.Invoke(Lines[from]) == false)
                continue;
            Lit = from;
            return;
        }
    }

    private static int HeightOf(MenuLine line) => line.IsSeparator ? SeparatorHeight : DesktopLook.MenuRowHeight;

    private static int WordsLeftIn(IReadOnlyList<MenuLine> lines) => lines.Any(line => line.IsApp) ? TextLeftWithIcons : TextLeft;

    private static (int Width, int Height) SizeOf(IReadOnlyList<MenuLine> lines, ITypeface typeface)
    {
        var width = LeastWidth;
        var height = Ends * 2;
        var left = WordsLeftIn(lines);
        foreach (var line in lines)
        {
            height += HeightOf(line);
            var right = line.Shortcut is { } shortcut ? ShortcutGap + typeface.Measure(shortcut.ToString(), TextSize)
                : line.Submenu is not null ? ShortcutGap
                : 0;
            width = Math.Max(width, left + typeface.Measure(line.Title, TextSize) + right + TextRight);
        }

        return (Math.Min(width, MostWidth), height);
    }
}
