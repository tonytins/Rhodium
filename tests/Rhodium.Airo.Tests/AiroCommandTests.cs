using Rhodium.Airo;

namespace Rhodium.Tests;

public sealed class AiroCommandTests : IDisposable
{
    private readonly SampleProject sample = new();

    public void Dispose() => sample.Dispose();

    [Fact]
    public void BuildPrintsOnlyWhereTheAppIs()
    {
        sample.Write("App/Info.xml", """<App><Info identifier="dev.example.sample" name="A Sample" descripton="Typo"/></App>""");

        var (code, output, error) = Run("build", sample.Root, "-o", sample.Output);

        Assert.Equal(0, code);
        Assert.Equal($"{sample.Output}/Sample.app".Replace('\\', '/'), output);
        Assert.Contains("<Info> has no descripton", error);
    }

    [Fact]
    public void TestCountsWhatPassedAndFailed()
    {
        sample.Write("Tests/a.lua", "test.case('Good', function() print('hi') end)");
        Assert.Equal((0, "pass Tests/a.lua: Good\n1 passed, 0 failed", "hi"), Run("test", sample.Root));

        sample.Write("Tests/b.lua", "test.case('Bad', function() test.expect(false) end)");
        var (code, output, _) = Run("test", sample.Root);
        Assert.Equal(1, code);
        Assert.EndsWith("\n1 passed, 1 failed", output);
    }

    [Theory]
    [InlineData]
    [InlineData("build")]
    [InlineData("test", "nowhere.rproj")]
    [InlineData("test", "--nope")]
    public void AMistakeIsSaidOnTheErrorOutputAlone(params string[] arguments)
    {
        var (code, output, error) = Run(arguments);

        Assert.Equal(1, code);
        Assert.Empty(output);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void AProjectWithNoTestsHasNotPassed()
    {
        var (code, output, error) = Run("test", sample.Root);

        Assert.Equal((1, ""), (code, output));
        Assert.Contains("Sample.rproj has no tests", error);
    }

    private static (int Code, string Output, string Error) Run(params string[] arguments)
    {
        StringWriter output = new() { NewLine = "\n" };
        StringWriter error = new() { NewLine = "\n" };
        var code = AiroCommand.Run(arguments, output, error);
        return (code, output.ToString().TrimEnd('\n'), error.ToString().TrimEnd('\n'));
    }
}
