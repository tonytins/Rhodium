using Rhodium.Roundhouse.Documents;
using Rhodium.Roundhouse.Files;
using Rhodium.Roundhouse.Interfaces;
using Rhodium.Roundhouse.Projects;
using Rhodium.Scripting;

namespace Rhodium.Tests.Projects;

public sealed class OpenProjectTests : IDisposable
{
    private const string Info = """
        <App version="1">
          <!-- Kept. -->
          <Info identifier="dev.example.dice" name="Dice"
                description="Rolls."/>
        </App>
        """;

    private readonly Folder folder = new();
    private readonly string root;

    public OpenProjectTests()
    {
        root = Path.Combine(folder.Path, "Dice.rproj");
        folder.Write("Dice.rproj/App/Info.xml", Info);
        folder.Write("Dice.rproj/App/Lua/main.lua", "print(1)\n");
        folder.Write("Dice.rproj/App/Resources/main.uix", "<Interface><Window width=\"100\" height=\"50\"/></Interface>");
        folder.Write("Dice.rproj/App/Resources/_1_dice.cst", "roll ^Roll^\n");
        folder.Write("Dice.rproj/App/Resources/AppIcon.png", "not really");
        folder.Write("Dice.rproj/App/.DS_Store", "");
        folder.Write("Dice.rproj/Tests/rolls.lua", "test.case(\"Rolls\", function(app) end)\n");
        folder.Write("Dice.rproj/README.md", "");
    }

    public void Dispose() => folder.Dispose();

    [Fact]
    public void A_project_lists_its_files_and_opens_its_interface()
    {
        var open = OpenProject.Open(root, Repository.System);

        Assert.Equal(["App/Info.xml", "App/Lua/main.lua", "App/Resources/AppIcon.png", "App/Resources/main.uix", "App/Resources/_1_dice.cst", "Tests/rolls.lua"], open.Files.Select(file => file.Path));
        Assert.Equal(["App/Resources/AppIcon.png"], open.Files.Where(file => !file.IsText).Select(file => file.Path));
        Assert.IsType<OpenInterface>(open.Current);
        Assert.Equal("Dice", open.Name);
        Assert.Equal(root, open.Location);
    }

    [Theory]
    [InlineData("App/Lua/main.lua", "main.lua")]
    [InlineData("App/Info.xml", "Info.xml")]
    [InlineData("App", "main.uix")]
    [InlineData("App/Resources/AppIcon.png", "main.uix")]
    public void Something_in_a_project_opens_the_project(string path, string shown)
    {
        var open = OpenProject.Open(Path.Combine(root, path), Repository.System);
        Assert.Equal(root, open.Project!.Root);
        Assert.Equal(shown, open.Current.File.Name);
    }

    [Fact]
    public void A_file_by_itself_has_no_project()
    {
        var path = folder.Write("lock.uix", "<Interface><Shell/></Interface>");
        var open = OpenProject.Open(path, Repository.System);
        Assert.Null(open.Project);
        Assert.Empty(open.Files);
        Assert.Equal((path, "lock.uix"), (open.Location, open.Name));
        Assert.Throws<OpenFileException>(() => OpenProject.Open(folder.Path, Repository.System));
        Assert.Throws<OpenFileException>(() => OpenProject.Open(Path.Combine(folder.Path, "none.rproj"), Repository.System));
        Directory.CreateDirectory(Path.Combine(folder.Path, "Empty.rproj/App"));
        Assert.Throws<OpenFileException>(() => OpenProject.Open(Path.Combine(folder.Path, "Empty.rproj"), Repository.System));
    }

    [Fact]
    public void Each_file_keeps_its_own_undo()
    {
        var open = OpenProject.Open(root, Repository.System);
        var first = open.Current;
        first.Type(first.File.Text + " ", 0, TimeSpan.Zero);
        var code = open.Turn(Path.Combine(root, "App/Lua/main.lua"));
        Assert.False(code.File.CanUndo);
        Assert.Same(first, open.Turn(first.File.Path));
        Assert.True(open.Current.File.CanUndo);

        Assert.Throws<OpenFileException>(() => open.Turn(Path.Combine(root, "App/Lua/none.lua")));
        Assert.Same(first, open.Current);
    }

    [Fact]
    public void A_mistake_anywhere_is_trouble_and_the_one_showing_comes_first()
    {
        var open = OpenProject.Open(root, Repository.System);
        Assert.Null(open.Trouble);
        open.Info!.Type(Info.Replace("name=\"Dice\"", "", StringComparison.Ordinal), 0, TimeSpan.Zero);
        Assert.Equal((open.Info, 3), (open.Trouble!.Value.Document, open.Trouble.Value.Mistake.Line));

        var code = open.Turn(Path.Combine(root, "App/Lua/main.lua"));
        code.Type("print(", 0, TimeSpan.Zero);
        Assert.Same(code, open.Trouble!.Value.Document);
    }

    [Fact]
    public void A_mistake_goes_with_its_file()
    {
        var open = OpenProject.Open(root, Repository.System);
        var code = open.Turn(Path.Combine(root, "App/Lua/main.lua"));
        code.Type("print(", 0, TimeSpan.Zero);
        Assert.True(code.File.Save());
        open.Turn(Path.Combine(root, "App/Resources/main.uix"));
        File.Delete(code.File.Path);
        code.File.LookOutside();
        open.LookAtFiles();
        Assert.DoesNotContain(code, open.Documents);

        // It's gone for the app too, which starts with it.
        open.Info!.Read();
        Assert.Same(open.Info, open.Trouble!.Value.Document);
    }

    [Fact]
    public void Files_that_come_and_go_are_noticed()
    {
        var open = OpenProject.Open(root, Repository.System);
        Assert.False(open.LookAtFiles());
        folder.Write("Dice.rproj/App/Lua/more/dice.lua", "");
        Assert.True(open.LookAtFiles());
        Assert.Contains(open.Files, file => file.Folder == "App/Lua/more");
        File.Delete(open.Current.File.Path);
        Assert.True(open.LookAtFiles());
        Assert.Null(open.CurrentFile);

        // The folder can go too, such as with its drive.
        Directory.Delete(root, recursive: true);
        Assert.True(open.LookAtFiles());
        Assert.Empty(open.Files);
    }

    [Fact]
    public void An_attribute_changes_and_the_rest_stays_as_it_was_written()
    {
        var info = OpenProject.Open(root, Repository.System).Info!;
        Assert.Null(info.Set("name", "R & D"));
        Assert.Equal(Info.Replace("\"Dice\"", "\"R &amp; D\"", StringComparison.Ordinal), info.File.Text);
        Assert.Null(info.SetNeed(ScriptScopes.Files, isNeeded: true));
        Assert.Null(info.SetNeed(ScriptScopes.System, isNeeded: true));
        Assert.Equal(["files", "system"], info.Needs);
        Assert.Null(info.SetNeed(ScriptScopes.Files, isNeeded: false));
        Assert.Null(info.SetNeed(ScriptScopes.System, isNeeded: false));
        Assert.Null(info.Info!["needs"]);
        while (info.File.CanUndo)
            info.File.Undo();
        Assert.Equal(Info, info.File.Text);
    }

    [Theory]
    [InlineData("name", "")]
    [InlineData("name", null)]
    [InlineData("identifier", "dice")]
    [InlineData("main", "Contents/Lua/none.lua")]
    [InlineData("desktop", "maybe")]
    [InlineData("needs", "everything")]
    public void What_Rhodium_would_refuse_isnt_changed(string attribute, string? value)
    {
        var info = OpenProject.Open(root, Repository.System).Info!;
        Assert.NotNull(info.Set(attribute, value));
        Assert.Equal(Info, info.File.Text);
        Assert.Null(info.Mistake);
    }

    [Fact]
    public void One_mistake_doesnt_keep_another_attribute_from_being_changed()
    {
        var info = OpenProject.Open(root, Repository.System).Info!;
        info.Type(Info.Replace("name=\"Dice\"", "name=\"\"", StringComparison.Ordinal), 0, TimeSpan.Zero);
        Assert.Equal("name", info.MistakenAttribute);
        Assert.Null(info.Set("version", "2.0"));
        Assert.Null(info.Set("name", "Dice"));
        Assert.Null(info.Mistake);

        info.Type("<App", 0, TimeSpan.Zero);
        Assert.True(info.IsUnreadable);
        Assert.Equal("Dice", info.Info!["name"]);
        Assert.Null(info.Set("name", "Other"));
        Assert.Equal("<App", info.File.Text);
    }

    [Fact]
    public void What_Rhodium_does_without_is_only_noted()
    {
        var info = OpenProject.Open(root, Repository.System).Info!;
        info.Type(Info.Replace("name=", "colour=\"red\" panel=\"true\" icon=\"Contents/Resources/none.png\" name=", StringComparison.Ordinal), 0, TimeSpan.Zero);
        Assert.Null(info.Mistake);
        Assert.Equal(3, info.Notes.Count);

        // Its first script can go while it's open.
        Assert.False(info.HasChangedAround());
        File.Delete(Path.Combine(root, "App/Lua/main.lua"));
        Assert.True(info.HasChangedAround());
        Assert.Equal("main", info.MistakenAttribute);
    }
}
