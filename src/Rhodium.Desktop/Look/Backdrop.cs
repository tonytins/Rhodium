using Rhodium.Desktop.Drawing;
using Rhodium.Shell.Sessions;

namespace Rhodium.Desktop.Look;

/// <summary>
/// What's behind the windows: the wallpaper that was chosen, as big as the screen. A new one is read beside the desktop, and the one
/// before it stays until it's ready.
/// </summary>
/// <remarks>It's kept between visits to the desktop, so nothing is read again for one, and nothing is left half read.</remarks>
public sealed class Backdrop(Wallpapers wallpapers)
{
    // As it was read, so that another theme only has to lay another veil over it.
    private Picture? plain;
    private string? name;
    private (int Width, int Height) size;
    private bool isForDark;

    // What the last picture had, for the next one, since each is as big as the screen.
    private int[]? spare;

    private BackgroundWork<Picture?>? reading;
    private (string Name, (int Width, int Height) Size) read;

    /// <summary>What to show now, or <see langword="null"/> for a plain colour.</summary>
    public Picture? Picture { get; private set; }

    /// <summary>Gets the wallpaper ready before the desktop shows, and waits for it, so the desktop doesn't begin without one.</summary>
    public void Prepare(DesktopLook look, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(look);
        if (reading is null && look.Appearance.Wallpaper is { } wanted && (wanted, (width, height)) != (name, size))
            Keep(wanted, (width, height), wallpapers.Read(wanted, width, height), look);
        Tick(look, width, height);
    }

    /// <summary>Follows what was chosen, a little in each frame.</summary>
    /// <returns>Whether <see cref="Picture"/> changed.</returns>
    public bool Tick(DesktopLook look, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(look);
        var before = Picture;
        var wanted = look.Appearance.Wallpaper;
        if (reading is not null && reading.Tick())
        {
            // Someone may have chosen another meanwhile.
            var picture = reading.Result;
            reading = null;
            if (read == (wanted, (width, height)))
                Keep(read.Name, read.Size, picture, look);
        }

        if (wanted is null)
        {
            (plain, name, Picture) = (null, null, null);
        }
        else if (reading is null && (wanted, (width, height)) != (name, size))
        {
            read = (wanted, (width, height));
            reading = new BackgroundWork<Picture?>(() => wallpapers.Read(wanted, width, height));
            reading.Tick();
        }

        if (isForDark != look.Appearance.IsDark)
            Veil(look);
        return Picture != before;
    }

    private void Keep(string picked, (int Width, int Height) screen, Picture? picture, DesktopLook look)
    {
        (name, size, plain) = (picked, screen, picture);
        Veil(look);
    }

    private void Veil(DesktopLook look)
    {
        isForDark = look.Appearance.IsDark;
        var last = Picture?.Pixels;
        try
        {
            Picture = plain?.Veiled(look.Backdrop, look.Veil, spare);
        }
        catch (OutOfMemoryException exception)
        {
            wallpapers.Report(name!, exception);
            Picture = null;
        }

        spare = last ?? spare;
    }
}
