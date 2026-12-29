using Rhodium.Airo.Projects;
using Rhodium.Airo.Testing;
using Rhodium.Shell;

namespace Rhodium.Tests;

/// <summary>A project in a temporary folder, for an app with one of everything a test can use.</summary>
internal sealed class SampleProject : IDisposable
{
    private const string Document = """
        <Interface>
          <Window width="300" height="200"/>
          <Menu role="file"><MenuItem name="new" title="New"/></Menu>
          <Menu title="Extras" name="extras"><Menu title="More" name="more"><MenuItem name="deep" title="Deep"/></Menu></Menu>
          <Text name="said" x="10" y="10" width="280" text="Nothing"/>
          <Button name="go" x="10" y="40" width="80" text="Go" keys="g"/>
          <Button name="off" x="100" y="40" width="80" text="Off"/>
          <Button name="under" x="10" y="80" width="80" text="Under"/>
          <Button name="over" x="10" y="80" width="80" text="Over"/>
          <Button name="outside" x="400" y="40" width="80" text="Outside"/>
        </Interface>
        """;

    private const string Code = """
        local window = foundation.ui.open("main.uix")
        window:setDisabled("off", true)
        window:on("go", function() window:setText("said", "Went") window:setChecked("go", true) end)
        window:on("new", function() foundation.ui.open("main.uix", { title = "Another" }) end)
        window:on("deep", function() window:setText("said", "Deep") end)
        """;

    private readonly string folder = Path.Combine(Path.GetTempPath(), $"rhodium-sample-{Guid.NewGuid():N}");

    public SampleProject(string? code = null)
    {
        Write("App/Info.xml", """<App version="1"><Info identifier="dev.example.sample" name="A Sample"/></App>""");
        Write("App/Resources/main.uix", Document);
        Write("App/Lua/main.lua", code ?? Code);
    }

    public string Root => Path.Combine(folder, "Sample.rproj");

    /// <summary>Somewhere to build it, which isn't there yet.</summary>
    public string Output => Path.Combine(folder, "built");

    /// <summary>What the last run printed that wasn't a result.</summary>
    public List<string> Printed { get; } = [];

    public void Write(string file, string text)
    {
        var path = Path.Combine(Root, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>Runs a case with this body.</summary>
    /// <returns>Why it failed, or <see langword="null"/>.</returns>
    public string? RunCase(string body, TimeSpan? limit = null) => Assert.Single(Run($"test.case('It works', function(app) {body} end)", limit)).Failure;

    public CaseResult[] Run(string tests, TimeSpan? limit = null)
    {
        Write("Tests/a.lua", tests);
        return RunAll(limit);
    }

    public CaseResult[] RunAll(TimeSpan? limit = null)
    {
        Printed.Clear();
        return
        [
            .. new ProjectTests(AppProject.Open(Root), new SystemVersion("1.2.3", "abc1234", false), new Recorder(Printed))
            {
                Limit = limit ?? TimeSpan.FromSeconds(30),
            }.Run(),
        ];
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private sealed class Recorder(List<string> lines) : IShellOutput
    {
        public void WriteLine(string text) => lines.Add(text);

        public void Clear() => lines.Clear();
    }
}
