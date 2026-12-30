using Rhodium.Desktop.Shells;

namespace Rhodium.Tests.Shells;

public sealed class ShellPartsTests
{
    private readonly ShellParts parts = new("/files", "/dock");

    private PartRemedy Stop(ShellPart part, double seconds) => parts.Stopped(part, TimeSpan.FromSeconds(seconds));

    [Fact]
    public void APartThatStopsNowAndThenIsAlwaysStartedAgain()
    {
        for (var time = 0; time < 1000; time += 31)
            Assert.Equal(PartRemedy.StartAgain, Stop(ShellPart.Panel, time));

        Assert.Equal("/dock", parts.AppFor(ShellPart.Panel));
    }

    [Fact]
    public void AChosenDesktopThatKeepsStoppingGivesWayToTheSystemsOwn()
    {
        parts.ChooseDesktop("/cards");
        Assert.Equal(PartRemedy.StartAgain, Stop(ShellPart.Desktop, 0));
        Assert.Equal(PartRemedy.StartAgain, Stop(ShellPart.Desktop, 1));

        Assert.Equal(PartRemedy.Replace, Stop(ShellPart.Desktop, 59));

        Assert.Equal("/files", parts.AppFor(ShellPart.Desktop));
        Assert.Equal("/files", parts.ChosenDesktop);

        // What the one before did isn't held against it.
        Assert.Equal(PartRemedy.StartAgain, Stop(ShellPart.Desktop, 60));
    }

    [Theory]
    [InlineData(ShellPart.Desktop, ShellPart.Panel)]
    [InlineData(ShellPart.Panel, ShellPart.Desktop)]
    public void OneOfTheSystemsOwnThatKeepsStoppingIsLeftOutAlone(ShellPart part, ShellPart other)
    {
        Stop(part, 0);
        Stop(other, 0);
        Stop(part, 0);

        Assert.Equal(PartRemedy.LeaveOut, Stop(part, 0));

        Assert.Null(parts.AppFor(part));
        Assert.NotNull(parts.AppFor(other));
        Assert.Equal("/files", parts.ChosenDesktop);
    }

    [Fact]
    public void StartingOverTriesWhatWasLeftOutAndKeepsWhatWasChosen()
    {
        for (var stop = 0; stop < 3; stop++)
            Stop(ShellPart.Panel, stop);
        parts.ChooseDesktop("/cards");
        Stop(ShellPart.Desktop, 0);
        Stop(ShellPart.Desktop, 0);

        parts.StartOver();

        Assert.Equal("/dock", parts.AppFor(ShellPart.Panel));
        Assert.Equal("/cards", parts.AppFor(ShellPart.Desktop));
        Assert.Equal(PartRemedy.StartAgain, Stop(ShellPart.Desktop, 0));
    }

    [Fact]
    public void ChoosingADesktopBringsBackOneThatWasLeftOut()
    {
        for (var stop = 0; stop < 3; stop++)
            Stop(ShellPart.Desktop, stop);
        Assert.Null(parts.AppFor(ShellPart.Desktop));

        parts.ChooseDesktop("/files");

        Assert.Equal("/files", parts.AppFor(ShellPart.Desktop));
    }
}
