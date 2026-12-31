using Rhodium.Airo.Projects;
using Rhodium.Airo.Testing;
using Rhodium.Desktop.Shells;
using Rhodium.Roundhouse.Projects;
using Rhodium.Shell;

namespace Rhodium.Tests.Projects;

public sealed class DraftTests : IDisposable
{
    private readonly Folder folder = new();

    public void Dispose() => folder.Dispose();

    [Theory]
    [InlineData(StartsWith.Window)]
    [InlineData(StartsWith.ShellScreen)]
    [InlineData(StartsWith.Desktop)]
    [InlineData(StartsWith.Panel)]
    public void A_new_project_opens_with_nothing_wrong_and_passes_its_test(StartsWith kind)
    {
        var made = Draft("Rail & Field Guide é") with { Kind = kind };
        Assert.Null(made.Problem());
        Assert.Equal("dev.example.rail-field-guide-e", made.UsedIdentifier);
        var root = made.Make();

        var open = OpenProject.Open(root, Repository.System);
        Assert.Equal("Rail & Field Guide é", open.Name);
        Assert.Equal("main.uix", open.Current.File.Name);
        foreach (var file in open.Files)
        {
            var document = open.Turn(open.PathOf(file));
            Assert.Null(document.Mistake);
            Assert.Empty(document.Notes);
        }

        Assert.Equal(4, open.Files.Count);
        foreach (var shell in Enum.GetValues<ShellKind>())
        {
            var result = Assert.Single(new ProjectTests(AppProject.Open(root), new SystemVersion("0", "0", false), new Nobody()) { Shell = shell }.Run());
            Assert.True(result.HasPassed, result.ToString());
        }

        // Only the project is left, and it's never made over another.
        Assert.Single(Directory.GetFileSystemEntries(folder.Path));
        Assert.Equal(DraftField.Name, made.Problem()!.Field);
        Assert.Throws<InvalidOperationException>(made.Make);
    }

    [Theory]
    [InlineData("a/b", DraftField.Name, false)]
    [InlineData(".a", DraftField.Name, false)]
    [InlineData("a.", DraftField.Name, true)]
    [InlineData("con", DraftField.Name, false)]
    [InlineData("com1.old", DraftField.Name, false)]
    [InlineData("12345678901234567890123456789012345678901", DraftField.Name, false)]
    public void A_name_that_cant_be_a_folder_is_refused(string name, DraftField field, bool mayBeUnfinished)
    {
        var problem = Draft(name).Problem()!;
        Assert.Equal((field, mayBeUnfinished), (problem.Field, problem.MayBeUnfinished));
    }

    [Fact]
    public void An_identifier_or_a_folder_that_wont_do_is_refused()
    {
        Assert.Equal(DraftField.Identifier, (Draft("a") with { Identifier = "one" }).Problem()!.Field);
        Assert.Equal(DraftField.Folder, (Draft("a") with { Folder = "" }).Problem()!.Field);
        Assert.Equal(DraftField.Folder, (Draft("a") with { Folder = "somewhere" }).Problem()!.Field);
        Assert.Equal(DraftField.Folder, (Draft("a") with { Folder = Path.Combine(folder.Path, "none") }).Problem()!.Field);
        Assert.Null(Draft("").Problem());
        Assert.Throws<InvalidOperationException>(Draft(" ").Make);
        Assert.Equal("dev.example.app", Draft("鉄道").UsedIdentifier);
    }

    [Fact]
    public void Every_kind_of_interface_is_one_Rhodium_reads()
    {
        var project = AppProject.Open(Draft("Dice").Make());
        foreach (var kind in Enum.GetValues<InterfaceKind>())
        {
            foreach (var name in (string[])["", "", "R & D 'x'"])
            {
                InterfaceDraft draft = new(project, kind, name.Length == 0 ? "" : $"{name} {kind}.uix");
                Assert.Null(draft.Problem());
                var open = OpenProject.Open(draft.Make(), Repository.System).Current;
                Assert.Null(open.Mistake);
                Assert.Empty(open.Notes);
            }
        }

        Assert.True(File.Exists(Path.Combine(project.AppFolder, "Resources/item-2.uix")));
        InterfaceDraft taken = new(project, InterfaceKind.Window, "main");
        Assert.NotNull(taken.Problem());
        Assert.Throws<InvalidOperationException>(taken.Make);
        Assert.NotNull(new InterfaceDraft(project, InterfaceKind.Window, "a/b").Problem());
    }

    private ProjectDraft Draft(string name) => new(name, StartsWith.Window, "", folder.Path, ProjectDraft.FirstIdentifierStart);

    private sealed class Nobody : IShellOutput
    {
        public void WriteLine(string text)
        {
        }

        public void Clear()
        {
        }
    }
}
