using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;

namespace Rhodium.Tests.Look;

public sealed class BackdropTests
{
    private const int Width = 4, Height = 3;
    private readonly List<string> read = [], reports = [];
    private readonly Backdrop backdrop;

    public BackdropTests() => backdrop = new Backdrop(new Wallpapers("/w", path =>
    {
        read.Add(Path.GetFileNameWithoutExtension(path));
        if (path.Contains("Worse", StringComparison.Ordinal))
            throw new IOException("It's gone.");
        return path.Contains("Broken", StringComparison.Ordinal) ? null : new Picture(Width, Height, [.. Enumerable.Repeat(PixelOf(path), Width * Height)]);
    }, reports.Add));

    [Fact]
    public void TheOneBeforeStaysUntilTheNextIsReady()
    {
        backdrop.Prepare(Look("Sea"), Width, Height);
        var sea = backdrop.Picture;
        Assert.NotNull(sea);

        // It may be ready with the first frame or a later one, but there's never nothing in between.
        Until(Look("Hills"), () => backdrop.Picture != sea, () => Assert.NotNull(backdrop.Picture));

        Assert.Equal(["Sea", "Hills"], read);
        Assert.False(backdrop.Tick(Look("Hills"), Width, Height));
    }

    [Fact]
    public void AnotherThemeReadsNothing()
    {
        backdrop.Prepare(Look("Sea"), Width, Height);
        var light = backdrop.Picture!.Pixels[0];

        Assert.True(backdrop.Tick(Look("Sea", isDark: true), Width, Height));

        Assert.NotEqual(light, backdrop.Picture!.Pixels[0]);
        Assert.Equal(["Sea"], read);
    }

    [Fact]
    public void ChangingItAgainAndAgainUsesTheSamePixels()
    {
        backdrop.Prepare(Look("Sea"), Width, Height);
        var first = backdrop.Picture!.Pixels;
        backdrop.Tick(Look("Sea", isDark: true), Width, Height);
        var second = backdrop.Picture!.Pixels;
        Assert.NotSame(first, second);

        backdrop.Tick(Look("Sea"), Width, Height);
        Assert.Same(first, backdrop.Picture!.Pixels);
        backdrop.Tick(Look("Sea", isDark: true), Width, Height);
        Assert.Same(second, backdrop.Picture!.Pixels);
    }

    [Fact]
    public void GoingBackToOneOfTheLastFourReadsNothing()
    {
        foreach (var name in (string[])["1", "2", "3", "4", "1", "5", "1"])
            backdrop.Prepare(Look(name), Width, Height);
        Assert.Equal(["1", "2", "3", "4", "5"], read);

        // The oldest made way for the fifth.
        backdrop.Prepare(Look("2"), Width, Height);
        Assert.Equal(["1", "2", "3", "4", "5", "2"], read);
    }

    [Fact]
    public void OnlyTheLastOneChosenIsShown()
    {
        backdrop.Prepare(Look("Sea"), Width, Height);
        var sea = backdrop.Picture;
        backdrop.Tick(Look("Hills"), Width, Height);

        // Back to the first, which it still has.
        backdrop.Tick(Look("Sea"), Width, Height);
        Thread.Sleep(20);
        backdrop.Tick(Look("Sea"), Width, Height);
        Assert.Same(sea, backdrop.Picture);

        backdrop.Tick(Look("Hills"), Width, Height);
        Assert.True(backdrop.Picture is null || backdrop.Tick(Look(null), Width, Height));
        Assert.Null(backdrop.Picture);
    }

    [Fact]
    public void OneThatCantBeReadLeavesThePlainColourAndIsntTriedAgain()
    {
        backdrop.Prepare(Look("Sea"), Width, Height);
        Until(Look("Broken"), () => backdrop.Picture is null, () => { });

        for (var frame = 0; frame < 5; frame++)
            Assert.False(backdrop.Tick(Look("Broken"), Width, Height));
        Assert.Equal(["Sea", "Broken"], read);
    }

    [Fact]
    public void AFailureWhileReadingIsReportedAndLeavesTheDesktopOpen()
    {
        backdrop.Prepare(Look("Worse"), Width, Height);
        Assert.Null(backdrop.Picture);

        backdrop.Prepare(Look("Sea"), Width, Height);
        Until(Look("Worse"), () => backdrop.Picture is null, () => { });

        Assert.Equal(["/w/Worse.png couldn't be used as the wallpaper: It's gone.", "/w/Worse.png couldn't be used as the wallpaper: It's gone."], reports);
        Until(Look("Sea"), () => backdrop.Picture is not null, () => { });
    }

    private void Until(DesktopLook look, Func<bool> isDone, Action check)
    {
        for (var frame = 0; frame < 500 && !isDone(); frame++)
        {
            backdrop.Tick(look, Width, Height);
            check();
            Thread.Sleep(2);
        }

        Assert.True(isDone());
    }

    private static DesktopLook Look(string? wallpaper, bool isDark = false) => new(new Appearance { Wallpaper = wallpaper, IsDark = isDark });

    private static int PixelOf(string path) => path.Contains("Sea", StringComparison.Ordinal) ? unchecked((int)0xFF2060C0) : unchecked((int)0xFF40A060);
}
