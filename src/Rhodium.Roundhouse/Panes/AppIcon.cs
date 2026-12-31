using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Rhodium.Roundhouse.Logging;

namespace Rhodium.Roundhouse.Panes;

/// <summary>An app's picture, or the first letter of its name when it has none that can be shown.</summary>
internal sealed class AppIcon : Border
{
    private readonly double size;
    private (string? File, DateTime Written, string Letter)? shown;

    public AppIcon(double size)
    {
        this.size = size;
        (Width, Height, VerticalAlignment) = (size, size, VerticalAlignment.Center);
    }

    /// <summary>Whether it shows a picture rather than a letter.</summary>
    public bool HasPicture => Child is Image;

    public void Show(string? file, string name)
    {
        var letter = name.Trim() is { Length: > 0 } trimmed ? char.ToUpperInvariant(trimmed[0]).ToString() : "";
        var now = (file, file is null ? default : File.GetLastWriteTimeUtc(file), letter);
        if (shown == now)
            return;
        shown = now;
        Child = file is not null && Read(file) is { } picture ? Picture(picture) : Letter(letter);
    }

    private static Bitmap? Read(string file)
    {
        try
        {
            using var stream = File.OpenRead(file);
            return new Bitmap(stream);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            RoundhouseLog.For("Files").Warn(exception, "{Path} isn't a picture that can be shown.", file);
            return null;
        }
    }

    private Image Picture(Bitmap picture)
    {
        Image image = new() { Source = picture, Width = size, Height = size };
        RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.HighQuality);
        return image;
    }

    private Border Letter(string letter) => new()
    {
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(size / 6),
        [!BackgroundProperty] = new DynamicResourceExtension("KeyFace"),
        [!BorderBrushProperty] = new DynamicResourceExtension("Line"),
        Child = new TextBlock
        {
            Text = letter,
            FontSize = Math.Max(9, size * 0.5),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            [!TextBlock.ForegroundProperty] = new DynamicResourceExtension("SecondaryInk"),
        },
    };
}
