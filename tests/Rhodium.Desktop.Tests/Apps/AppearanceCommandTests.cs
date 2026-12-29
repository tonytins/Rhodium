using Rhodium.Desktop.Apps;
using Rhodium.Interface;
using Rhodium.Shell;

namespace Rhodium.Tests.Apps;

public sealed class AppearanceCommandTests : IShellOutput, IShellHost
{
    private readonly AppearanceCommand command = new();
    private readonly List<string> lines = [];

    private void Run(params string[] arguments) => command.Execute(new ShellContext(this, this, new CommandRegistry()), arguments);

    [Fact]
    public void ChangesOneThingAtATime()
    {
        Run("dark");
        Run("accent", "Teal");
        Run("pinstripes", "off");

        Assert.Equal((true, false), (command.Current.IsDark, command.Current.HasPinstripes));
        Assert.Equal(new Color(0x21, 0x90, 0xA4), command.Current.Accent);
        Run();
        Assert.Equal(["Theme       dark", "Accent      teal", "Pinstripes  off"], lines);
    }

    [Fact]
    public void TakesAnyColour()
    {
        Run("accent", "#a1b2c3");

        Assert.Equal(new Color(0xA1, 0xB2, 0xC3), command.Current.Accent);
    }

    [Theory]
    [InlineData("accent", "puce")]
    [InlineData("accent", "#A1B2C380")]
    [InlineData("accent")]
    [InlineData("pinstripes", "maybe")]
    [InlineData("dark", "please")]
    [InlineData("sparkles")]
    public void RefusesWhatItDoesntKnowAndChangesNothing(params string[] arguments)
    {
        var before = command.Current;

        Run(arguments);

        Assert.Same(before, command.Current);
        Assert.Single(lines);
    }

    void IShellOutput.WriteLine(string text) => lines.Add(text);

    void IShellOutput.Clear() => lines.Clear();

    void IShellHost.Halt() => throw new NotSupportedException();

    void IShellHost.Reboot() => throw new NotSupportedException();

    void IShellHost.Shutdown() => throw new NotSupportedException();
}
