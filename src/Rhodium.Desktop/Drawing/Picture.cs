using System.Buffers.Binary;
using Rhodium.Interface;
using Rhodium.Storage;

namespace Rhodium.Desktop.Drawing;

/// <summary>A picture, such as an icon: its size, and its pixels as 0xAARRGGBB, row by row.</summary>
/// <remarks>From VentureOS's DesktopImage.</remarks>
public sealed class Picture
{
    /// <summary>The widest or tallest a picture can be.</summary>
    public const int LongestSide = 4096;

    /// <summary>The most pixels one can have, which take 32 MB.</summary>
    public const int MostPixels = 8 * 1024 * 1024;

    // The sizes it has been drawn at, since making one smaller takes longer than drawing it. An icon has two at most.
    private const int MostSizes = 4;
    private readonly List<Picture> sizes = [];

    private static ReadOnlySpan<byte> PngSignature => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    /// <param name="pixels">Kept, not copied.</param>
    public Picture(int width, int height, int[] pixels)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        if (!IsUsable(width, height))
            throw new ArgumentOutOfRangeException(nameof(width), $"A picture can't be {width} by {height}.");
        if (pixels.Length != width * height)
            throw new ArgumentException($"A picture of {width} by {height} doesn't have {pixels.Length} pixels.", nameof(pixels));
        Width = width;
        Height = height;
        Pixels = pixels;
    }

    public int Width { get; }

    public int Height { get; }

    internal int[] Pixels { get; }

    /// <summary>Tells it from every other picture. What's in it never changes while it's shown.</summary>
    internal long Id { get; } = Fingerprint.Next();

    /// <summary>Whether nothing shows through it, so it can be copied rather than blended.</summary>
    internal bool IsOpaque { get; private init; }

    /// <summary>
    /// Reads how big a PNG is from its header, so one that's too big is turned away before anything makes room for it.
    /// </summary>
    /// <returns>Its size, or <see langword="null"/> with why it can't be used.</returns>
    public static (int Width, int Height)? PngSize(ReadOnlySpan<byte> file, out string problem)
    {
        // After the signature comes a chunk's length and its name, then the width and the height.
        const int HeaderEnd = 24;
        problem = "it isn't a PNG";
        if (file.Length < HeaderEnd || !file[..8].SequenceEqual(PngSignature) || !file.Slice(12, 4).SequenceEqual("IHDR"u8))
            return null;

        var width = BinaryPrimitives.ReadUInt32BigEndian(file[16..]);
        var height = BinaryPrimitives.ReadUInt32BigEndian(file[20..]);
        problem = $"it's {width} by {height}, and a picture can have {LongestSide} pixels a side and {MostPixels} in all";
        return width <= LongestSide && height <= LongestSide && IsUsable((int)width, (int)height) ? ((int)width, (int)height) : null;
    }

    /// <summary>The largest size of the same shape that fits.</summary>
    internal (int Width, int Height) Fitting(int width, int height) => (long)Width * height > (long)Height * width
        ? (width, Math.Max(1, (int)((long)Height * width / Width)))
        : (Math.Max(1, (int)((long)Width * height / Height)), height);

    /// <summary>A copy that covers a screen, with what doesn't fit left off both sides alike.</summary>
    internal Picture Covering(int width, int height)
    {
        var (across, down) = (long)Width * height > (long)Height * width
            ? ((int)(((long)Width * height + Height - 1) / Height), height)
            : (width, (int)(((long)Height * width + Width - 1) / Width));

        // A long thin one would be enormous at that size, and there'd be nothing to see in it.
        if (!IsUsable(across, down))
            return new Picture(width, height, LargeArray.Of<int>(width * height));

        var scaled = (across, down) == (Width, Height) ? this : Scaled(across, down);
        if ((across, down) == (width, height))
            return scaled;
        var (left, top) = ((across - width) / 2, (down - height) / 2);
        var pixels = LargeArray.Of<int>(width * height);
        for (var y = 0; y < height; y++)
            scaled.Pixels.AsSpan(((y + top) * across) + left, width).CopyTo(pixels.AsSpan(y * width));
        return new Picture(width, height, pixels);
    }

    /// <summary>A solid copy, with something behind it and something laid over it.</summary>
    /// <param name="behind">What shows where it's clear.</param>
    /// <param name="veil">What's laid over it.</param>
    /// <param name="into">Pixels to use again, if it's as many. What had them mustn't be shown any more.</param>
    /// <exception cref="OutOfMemoryException">There's no room for it.</exception>
    internal Picture Veiled(Color behind, Color veil, int[]? into = null)
    {
        // Where nothing shows through, each part of a pixel only depends on itself, so all it can become is worked out once.
        Span<int> red = stackalloc int[256], green = stackalloc int[256], blue = stackalloc int[256];
        for (var value = 0; value < 256; value++)
        {
            var color = Paint.Over(new Color((byte)value, (byte)value, (byte)value), veil);
            (red[value], green[value], blue[value]) = (color.Red << 16, color.Green << 8, color.Blue);
        }

        var pixels = into?.Length == Pixels.Length ? into : LargeArray.Of<int>(Pixels.Length);
        for (var index = 0; index < pixels.Length; index++)
        {
            var pixel = Pixels[index];
            if ((pixel >>> 24) != 255)
                pixel = Paint.Over(behind, new Color((byte)(pixel >> 16), (byte)(pixel >> 8), (byte)pixel, (byte)(pixel >> 24))).Packed;
            pixels[index] = (255 << 24) | red[(pixel >> 16) & 0xFF] | green[(pixel >> 8) & 0xFF] | blue[pixel & 0xFF];
        }

        return new Picture(Width, Height, pixels) { IsOpaque = true };
    }

    /// <summary>A copy at another size, where each pixel is the average of those it covers, so a small icon stays smooth.</summary>
    internal Picture At(int width, int height)
    {
        if ((width, height) == (Width, Height))
            return this;
        if (sizes.Find(size => (size.Width, size.Height) == (width, height)) is { } known)
            return known;
        if (sizes.Count == MostSizes)
            sizes.RemoveAt(0);
        sizes.Add(Scaled(width, height));
        return sizes[^1];
    }

    private Picture Scaled(int width, int height)
    {
        var pixels = LargeArray.Of<int>(width * height);
        for (var y = 0; y < height; y++)
        {
            var (top, bottom) = Covered(y, height, Height);
            for (var x = 0; x < width; x++)
            {
                var (left, right) = Covered(x, width, Width);
                pixels[(y * width) + x] = Average(left, top, right, bottom);
            }
        }

        return new Picture(width, height, pixels);
    }

    // Colours count by how opaque they are, so a clear pixel's colour doesn't show around the edge of a shape.
    private int Average(int left, int top, int right, int bottom)
    {
        long alpha = 0, red = 0, green = 0, blue = 0;
        for (var row = top; row < bottom; row++)
        {
            foreach (var pixel in Pixels.AsSpan((row * Width) + left, right - left))
            {
                var share = (pixel >> 24) & 0xFF;
                alpha += share;
                red += ((pixel >> 16) & 0xFF) * share;
                green += ((pixel >> 8) & 0xFF) * share;
                blue += (pixel & 0xFF) * share;
            }
        }

        if (alpha == 0)
            return 0;
        var count = (long)(bottom - top) * (right - left);
        return (int)((alpha + (count / 2)) / count) << 24 | (int)(red / alpha) << 16 | (int)(green / alpha) << 8 | (int)(blue / alpha);
    }

    private static (int Start, int End) Covered(int index, int count, int source)
    {
        var start = (int)((long)index * source / count);
        var end = (int)((((long)(index + 1) * source) + count - 1) / count);
        return (start, Math.Max(end, start + 1));
    }

    private static bool IsUsable(int width, int height) =>
        width is > 0 and <= LongestSide && height is > 0 and <= LongestSide && (long)width * height <= MostPixels;
}
