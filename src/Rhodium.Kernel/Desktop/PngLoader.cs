using Cosmos.Kernel.System.Graphics;
using Rhodium.Desktop.Drawing;
using Rhodium.Shell.Sessions;
using Rhodium.Storage;

namespace Rhodium.Kernel.Desktop;

/// <summary>Reads the pictures apps show, with Cosmos' PNG decoder.</summary>
/// <remarks>From VentureOS's PngLoader.</remarks>
internal static class PngLoader
{
    /// <summary>Reads a picture, or says on the serial port why it couldn't, since the desktop has the screen.</summary>
    public static Picture? Load(string path) => Load(path, isApart: false);

    /// <summary>The same, with the slow part done beside the desktop when it's called from background work.</summary>
    public static Picture? LoadApart(string path) => Load(path, isApart: true);

    private static Picture? Load(string path, bool isApart)
    {
        try
        {
            // The size comes first, so the decoder never makes room for one the desktop would turn away.
            var file = LargeArray.OfFile(path);
            if (Picture.PngSize(file, out var problem) is not { } size)
                return Fail(path, problem);

            var png = isApart ? BackgroundWork<Png>.Apart(() => new Png(file)) : new Png(file);
            return (png.Width, png.Height) == size && png.RawData is { } pixels
                ? new Picture(size.Width, size.Height, pixels)
                : Fail(path, "it doesn't decode to the size it says");
        }
        catch (Exception exception)
        {
            // Cosmos' decoder doesn't say what it throws for a damaged file, and an icon isn't worth an app.
            return Fail(path, exception.Message);
        }
    }

    private static Picture? Fail(string path, string problem)
    {
        KernelLog.WriteSerialLine($"{path} couldn't be shown: {problem}.");
        return null;
    }
}
