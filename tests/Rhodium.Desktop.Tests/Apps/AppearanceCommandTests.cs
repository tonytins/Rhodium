using Rhodium.Desktop.Apps;
using Rhodium.Desktop.Look;
using Rhodium.Interface;
using Rhodium.Shell;

namespace Rhodium.Tests.Apps;

public sealed class AppearanceCommandTests : IShellOutput, IShellHost, IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("rhodium-wallpaper").FullName;
    private readonly LookSettings look;
    private readonly AppearanceCommand command;
    private readonly List<string> lines = [];

    public AppearanceCommandTests()
    {
        foreach (var file in (string[])["Sea.png", "hills.PNG", "notes.txt"])
            File.WriteAllText(Path.Combine(folder, file), "");
        look = new LookSettings(new Wallpapers(folder, _ => null, _ => { }));
        command = new AppearanceCommand(look);
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private void Run(params string[] arguments) => command.Execute(new ShellContext(this, this, new CommandRegistry()), arguments);

    [Fact]
    public void ChangesOneThingAtATime()
    {
        Run("dark");
        Run("accent", "Teal");
        Run("pinstripes", "off");
        Run("Corners", "Square");
        Run("wallpaper", "sea");

        Assert.Equal(
            new Appearance
            {
                IsDark = true, Accent = new Color(0x21, 0x90, 0xA4), HasPinstripes = false, HasSquareCorners = true, Wallpaper = "Sea",
            },
            look.Current);
        Assert.Empty(lines);
        Run("wallpaper", "none");
        Assert.Null(look.Current.Wallpaper);
    }

    [Fact]
    public void SaysWhatEverySettingIsAndCanBe()
    {
        Run("wallpaper", "sea");

        Run();
        Assert.Equal(8, lines.Count);
        Assert.Contains("wallpaper     Sea       hills, Sea, none", lines);

        lines.Clear();
        Run("theme");
        Assert.Equal(["theme is light. It can be dark or light."], lines);
        Run("theme", "dark");
        Assert.True(look.Current.IsDark);
    }

    [Fact]
    public void TakesAnyColour()
    {
        Run("accent", "#a1b2c3");

        Assert.Equal(new Color(0xA1, 0xB2, 0xC3), look.Current.Accent);
    }

    [Theory]
    [InlineData("accent", "puce")]
    [InlineData("accent", "#A1B2C380")]
    [InlineData("accent")]
    [InlineData("wallpaper", "notes")]
    [InlineData("wallpaper", "../Sea")]
    [InlineData("pinstripes", "maybe")]
    [InlineData("dark", "please")]
    [InlineData("sparkles")]
    public void RefusesWhatItDoesntKnowAndChangesNothing(params string[] arguments)
    {
        var before = look.Current;

        Run(arguments);

        Assert.Same(before, look.Current);
        Assert.Single(lines);
    }

    void IShellOutput.WriteLine(string text) => lines.Add(text);

    void IShellOutput.Clear() => lines.Clear();

    void IShellHost.Halt() => throw new NotSupportedException();

    void IShellHost.Reboot() => throw new NotSupportedException();

    void IShellHost.Shutdown() => throw new NotSupportedException();
}
