using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Windows;
using Rhodium.Storage;

namespace Rhodium.Desktop.Automation;

/// <summary>
/// Takes pictures of the desktop, or of one window with nothing over it. They're drawn again rather than read from the screen, so a
/// window can be behind others, or minimized. The pointer isn't in them.
/// </summary>
internal sealed class DesktopCamera(DesktopSession session, ITypeface typeface)
{
    // Kept between pictures, since each takes as much memory as the screen does.
    private (int[] Pixels, FramePainter Painter)? frame;
    private byte[]? written;

    /// <param name="window">What to take, or <see langword="null"/> for the whole screen.</param>
    /// <returns>It as a QOI file.</returns>
    /// <exception cref="WindowUseException">None of the window is on the screen, or there's no room for the picture.</exception>
    public byte[] Take(DesktopWindow? window)
    {
        var (width, height) = session.Size;
        Rect screen = new(0, 0, width, height);
        var area = window?.Area.Intersect(screen) ?? screen;
        if (area.IsEmpty)
            throw new WindowUseException("none of that window is on the screen");

        try
        {
            return Take(window, screen, area);
        }
        catch (OutOfMemoryException)
        {
            throw new WindowUseException("there isn't enough memory in one piece for the picture");
        }
    }

    private byte[] Take(DesktopWindow? window, Rect screen, Rect area)
    {
        var (width, height) = (screen.Width, screen.Height);
        var (pixels, painter) = frame ??= MakeFrame(width, height);
        painter.Clip = screen;
        if (window is null)
            session.Draw(painter);
        else
            session.Draw(painter, window);
        written ??= LargeArray.Of<byte>(QoiWriter.MostBytes(width, height));
        var length = QoiWriter.Write(pixels, width, area, written);
        var file = LargeArray.Of<byte>(length);
        written.AsSpan(0, length).CopyTo(file);
        return file;
    }

    private (int[], FramePainter) MakeFrame(int width, int height)
    {
        var pixels = LargeArray.Of<int>(width * height);
        return (pixels, new FramePainter(pixels, width, height, typeface));
    }
}
