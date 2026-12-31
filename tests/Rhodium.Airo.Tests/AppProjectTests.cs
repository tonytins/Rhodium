using Rhodium.Airo.Projects;

namespace Rhodium.Tests;

public sealed class AppProjectTests : IDisposable
{
    private readonly SampleProject sample = new();

    public void Dispose() => sample.Dispose();

    [Fact]
    public void BuildsAnAppNamedAfterItsFolderWithoutItsTests()
    {
        sample.Write("Tests/a.lua", "");

        var app = AppProject.Open(sample.Root + "/").Build(sample.Output);

        Assert.Equal("A Sample", app.Name);
        Assert.Equal([Path.Combine(sample.Output, "Sample.app")], Directory.GetFileSystemEntries(sample.Output));
        Assert.Equal(
            ["Contents/Info.xml", "Contents/Lua/main.lua", "Contents/Resources/main.uix"],
            Directory.GetFiles(app.Path, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(app.Path, file).Replace('\\', '/')).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ReplacesAnAppOnlyWhenTold()
    {
        var project = AppProject.Open(sample.Root);
        project.Build(sample.Output);
        sample.Write("App/Lua/main.lua", "-- new");
        File.Delete(Path.Combine(sample.Root, "App/Resources/main.uix"));
        var built = Path.Combine(sample.Output, "Sample.app/Contents");

        Assert.Contains("already a Sample.app", Assert.Throws<ProjectException>(() => project.Build(sample.Output)).Message);
        Assert.NotEqual("-- new", File.ReadAllText(Path.Combine(built, "Lua/main.lua")));

        project.Build(sample.Output, replace: true);
        Assert.Equal("-- new", File.ReadAllText(Path.Combine(built, "Lua/main.lua")));
        Assert.False(File.Exists(Path.Combine(built, "Resources/main.uix")));
    }

    [Fact]
    public void LeavesTheOldAppWhenTheNewOneCannotBeRead()
    {
        var project = AppProject.Open(sample.Root);
        project.Build(sample.Output);
        sample.Write("App/Info.xml", "<App><Info");

        var problem = Assert.Throws<ProjectException>(() => project.Build(sample.Output, replace: true));

        Assert.StartsWith("Sample.app's Contents/Info.xml, line 1", problem.Message);
        Assert.Equal([Path.Combine(sample.Output, "Sample.app")], Directory.GetFileSystemEntries(sample.Output));
        Assert.NotEqual("<App><Info", File.ReadAllText(Path.Combine(sample.Output, "Sample.app/Contents/Info.xml")));
    }

    [Theory]
    [InlineData("App")]
    [InlineData("App/built")]
    public void WillNotBuildIntoItsOwnApp(string folder)
    {
        Assert.Throws<ProjectException>(() => AppProject.Open(sample.Root).Build(Path.Combine(sample.Root, folder)));
        Assert.Equal(3, Directory.GetFileSystemEntries(Path.Combine(sample.Root, "App")).Length);
    }

    [Fact]
    public void SaysWhyAFolderIsNotAProject()
    {
        Assert.Contains("no project at", Problem(sample.Root + "x"));
        Assert.Contains("isn't a project", Problem(Path.Combine(sample.Root, "App")));

        Directory.Delete(Path.Combine(sample.Root, "App"), recursive: true);
        Assert.Contains("has no App folder", Problem(sample.Root));

        static string Problem(string folder) => Assert.Throws<ProjectException>(() => AppProject.Open(folder)).Message;
    }

    [Theory]
    [InlineData("Sample.app/Contents/Lua/main.lua:3: broken", "App/Lua/main.lua:3: broken")]
    [InlineData("Lua error: ...me That Goes On.app/Contents/Lua/main.lua:3: broken", "Lua error: App/Lua/main.lua:3: broken")]
    [InlineData("Other.app/Contents/Lua/main.lua:3: broken", "Other.app/Contents/Lua/main.lua:3: broken")]
    public void WhatTheSystemSaysNamesTheProjectsFiles(string said, string named)
    {
        using SampleProject sample = new();

        Assert.Equal(named, AppProject.Open(sample.Root).WithFilesNamed(said));
    }
}
