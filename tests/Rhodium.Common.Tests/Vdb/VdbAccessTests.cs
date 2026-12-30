using Rhodium.Shell;
using Rhodium.Shell.Commands;
using Rhodium.Tests.Shell;
using Rhodium.Vdb;

namespace Rhodium.Tests.Vdb;

/// <summary>Which computers are trusted, and the command that says so.</summary>
public sealed class VdbAccessTests
{
    private static readonly string One = new('1', 64);
    private static readonly string Two = new('2', 64);

    private readonly VdbAccess access = new(new TestRandom(1).Fill);
    private readonly RecordingOutput output = new();

    private string Run(params string[] arguments)
    {
        output.Lines.Clear();
        new VdbCommand(access, () => "10.0.2.15").Execute(new ShellContext(output, new RecordingHost(), new CommandRegistry()), arguments);
        return string.Join('|', output.Lines);
    }

    [Fact]
    public void ItIsOffUntilSomeoneTurnsItOn()
    {
        Assert.Equal("vdb is off.", Run());
        Assert.Equal("vdb is on. It listens at 10.0.2.15, port 28455, while the desktop shows.", Run("on"));
        Assert.True(access.IsOn);
        Assert.Equal("vdb is off.", Run("OFF"));
        Assert.False(access.IsOn);
    }

    [Fact]
    public void ItSaysWhyItTurnedItselfOff()
    {
        access.TurnOn();
        access.TurnOff("There's no network.");
        Assert.Equal("vdb is off: There's no network.", Run());
        Run("on");
        Assert.Null(access.Problem);
    }

    [Fact]
    public void ComputersAreListedAndForgottenByNumber()
    {
        access.Trust(One, isBuiltIn: true);
        access.Trust(Two);
        Assert.Equal("vdb is off.|  Computer 1  trusted by this build|  Computer 2  paired", Run());

        Assert.Equal("Computer 1 isn't trusted now.", Run("forget", "1"));
        Assert.Equal("Computer 2 isn't trusted now.", Run("forget", "computer", "2"));
        Assert.Empty(access.Computers);
        Assert.Contains("there's no Computer 2", Run("forget", "2"), StringComparison.Ordinal);

        // A name is never given to another computer, since someone may remember who had it.
        Assert.Equal("Computer 3", access.Trust(One).Name);
    }

    [Theory]
    [InlineData("sideways")]
    [InlineData("on", "now")]
    [InlineData("forget")]
    public void AnythingElseShowsHowToUseIt(params string[] arguments) =>
        Assert.Equal("Usage: vdb [on | off | forget <computer>]", Run(arguments));

    [Fact]
    public void AComputerIsOnlyTrustedOnce()
    {
        Assert.Same(access.Trust(One), access.Trust(One));
        Assert.Single(access.Computers);
        Assert.Throws<ArgumentException>(() => access.Trust("a name"));
    }

    [Fact]
    public void ADevelopersFileTrustsItsComputers()
    {
        Assert.Null(access.TrustInAdvance($"# This computer\r\n{One}\r\n\r\n{Two}\n"));
        Assert.Equal([One, Two], access.Computers.Select(computer => computer.Key));
        Assert.All(access.Computers, computer => Assert.True(computer.IsBuiltIn));
    }

    [Theory]
    [InlineData("", "developer.local has no public key in it.")]
    [InlineData("# nothing", "developer.local has no public key in it.")]
    [InlineData("1111111111111111111111111111111111111111111111111111111111111111\nkey", "developer.local, line 2: that isn't a public key, as vdb key prints it.")]
    public void ADevelopersFileThatCannotBeReadTrustsNobody(string text, string problem)
    {
        Assert.Equal(problem, access.TrustInAdvance(text));
        Assert.Empty(access.Computers);
    }
}
