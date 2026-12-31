using Rhodium.Roundhouse.Projects;

namespace Rhodium.Tests.Projects;

public sealed class MemoryTests : IDisposable
{
    private readonly Folder folder = new();
    private readonly List<string> reported = [];

    private string File => Path.Combine(folder.Path, "kept", "memory.json");

    public void Dispose() => folder.Dispose();

    [Fact]
    public void The_latest_comes_first_and_ten_are_kept()
    {
        Memory memory = Open();
        for (var number = 0; number < 12; number++)
            memory.Add($"/a/{number}.rproj");
        memory.Add("/a/5.rproj");
        memory.Remove("/a/10.rproj");

        Assert.Equal(["5", "11", "9", "8", "7", "6", "4", "3", "2"], Open().Recent.Select(place => place.Name));
        Assert.Empty(reported);
    }

    [Fact]
    public void The_next_project_begins_as_the_last_was_made()
    {
        var memory = Open();
        Assert.Equal(("dev.example", StartsWith.Window), (memory.NextProject.IdentifierStart, memory.NextProject.Kind));
        memory.Made(new ProjectDraft("Dice", StartsWith.Panel, "ca.example.rail.dice", folder.Path, "dev.example"));

        var next = Open().NextProject;
        Assert.Equal(("ca.example.rail", StartsWith.Panel, ""), (next.IdentifierStart, next.Kind, next.Name));
        Assert.Equal(folder.Path, HomePath.Full(next.Folder));
    }

    [Fact]
    public void One_that_cant_be_read_is_put_aside_and_said()
    {
        folder.Write("kept/memory.json", "{ \"Recent\": [");
        Assert.Empty(Open().Recent);
        Assert.Single(reported);
        Assert.True(System.IO.File.Exists(File + ".unreadable"));

        folder.Write("kept/memory.json", "{ \"Recent\": null, \"StartsWith\": 40, \"Later\": [1, 2] }");
        var memory = Open();
        Assert.Equal(StartsWith.Window, memory.NextProject.Kind);
        memory.Add("/a/b.uix");
        Assert.Contains("\"Later\"", System.IO.File.ReadAllText(File), StringComparison.Ordinal);
    }

    [Fact]
    public void One_that_cant_be_written_is_only_said()
    {
        folder.Write("kept", "a file where the folder goes");
        Memory memory = Open();
        memory.Add("/a/b.rproj");
        Assert.Equal("b", Assert.Single(memory.Recent).Name);
        Assert.Single(reported);
    }

    [Fact]
    public void Paths_are_shown_as_people_write_them()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.Equal("~", HomePath.Short(home));
        Assert.Equal(home + "x", HomePath.Short(home + "x"));
        Assert.Equal(Path.Combine(home, "a"), HomePath.Full("~/a/"));
        Assert.Null(HomePath.Full("a"));
        Assert.Equal("…/Railways", new RecentPlace("/one/two/three/four/five/six/seven/Railways/A.rproj").Folder[^10..]);
    }

    private Memory Open() => new(File, reported.Add);
}
