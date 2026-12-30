using Rhodium.Desktop.Look;

namespace Rhodium.Tests.Look;

public sealed class WallpapersTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("rhodium-wallpaper").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public void ShowsTheSmallCopyWhenThereIsOne()
    {
        Directory.CreateDirectory($"{folder}/small");
        foreach (var file in (string[])["Sea.png", "Hills.png", "small/Sea.png"])
            File.WriteAllText($"{folder}/{file}", "");
        Wallpapers wallpapers = new(folder, _ => null, _ => { });

        Assert.Equal(["Hills", "Sea"], wallpapers.Names());
        Assert.Equal($"{folder}/small/Sea.png", wallpapers.SmallPathOf("Sea"));
        Assert.Equal($"{folder}/Hills.png", wallpapers.SmallPathOf("Hills"));
    }
}
