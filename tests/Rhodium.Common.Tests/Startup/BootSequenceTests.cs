using Rhodium.Startup;

namespace Rhodium.Tests.Startup;

public class BootSequenceTests
{
    private readonly List<string> ran = [];
    private readonly List<string> reported = [];

    [Fact]
    public void Run_WhenEveryStepWorks_RunsThemInOrder()
    {
        var failure = BootSequence.Run([Step("one"), Step("two", isCritical: false), Step("three")], reported.Add);

        Assert.Null(failure);
        Assert.Equal(["one", "two", "three"], ran);
        Assert.Empty(reported);
    }

    [Fact]
    public void Run_WhenAnOptionalStepFails_ReportsItAndGoesOn()
    {
        var failure = BootSequence.Run([Step("network", isCritical: false, "No device."), Step("shell")], reported.Add);

        Assert.Null(failure);
        Assert.Equal(["network", "shell"], ran);
        Assert.Equal(["Starting without network: No device."], reported);
    }

    [Fact]
    public void Run_WhenACriticalStepFails_StopsThere()
    {
        var failure = BootSequence.Run([Step("disk", reason: "Not enough memory."), Step("shell")], reported.Add);

        Assert.Equal(new BootFailure("disk", "Not enough memory."), failure);
        Assert.Equal(["disk"], ran);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Run_WhenAStepThrows_TreatsItAsAFailure(bool isCritical)
    {
        BootStep broken = new("clock", isCritical, () => throw new InvalidOperationException("It's stuck."));

        var failure = BootSequence.Run([broken, Step("shell")], reported.Add);

        const string Reason = "InvalidOperationException: It's stuck.";
        Assert.Equal(isCritical ? new BootFailure("clock", Reason) : null, failure);
        Assert.Equal(isCritical ? [] : ["Starting without clock: " + Reason], reported);
        Assert.Equal(isCritical ? [] : ["shell"], ran);
    }

    private BootStep Step(string name, bool isCritical = true, string? reason = null) => new(name, isCritical, () =>
    {
        ran.Add(name);
        return reason;
    });
}
