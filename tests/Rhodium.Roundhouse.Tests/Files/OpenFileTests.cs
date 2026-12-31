using Rhodium.Roundhouse.Files;

namespace Rhodium.Tests.Files;

public sealed class OpenFileTests : IDisposable
{
    private readonly Folder folder = new();

    public void Dispose() => folder.Dispose();

    [Fact]
    public void Typing_reaches_the_disk_when_its_saved()
    {
        var path = folder.Write("a.uix", "one");
        var file = OpenFile.Open(path);
        file.Type("one two", TimeSpan.Zero);

        Assert.False(file.IsSaved);
        Assert.Equal("one", File.ReadAllText(path));
        Assert.True(file.Save());
        Assert.True(file.IsSaved);
        Assert.Equal("one two", File.ReadAllText(path));
        Assert.Equal(OutsideChange.None, file.LookOutside());
        Assert.Single(Directory.GetFileSystemEntries(folder.Path));
    }

    [Fact]
    public void Typing_without_a_pause_is_one_step()
    {
        var file = OpenFile.Open(folder.Write("a.uix", ""));
        file.Type("a", TimeSpan.Zero);
        file.Type("ab", TimeSpan.FromMilliseconds(200));
        file.Type("abc", TimeSpan.FromSeconds(5));

        file.Undo();
        Assert.Equal("ab", file.Text);
        file.Undo();
        Assert.Equal("", file.Text);
        Assert.False(file.CanUndo);
        file.Redo();
        file.Redo();
        Assert.Equal("abc", file.Text);
        Assert.False(file.CanRedo);
    }

    [Fact]
    public void Typing_after_an_undo_forgets_what_was_undone()
    {
        var file = OpenFile.Open(folder.Write("a.uix", ""));
        file.Type("a", TimeSpan.Zero);
        file.Undo();
        file.Type("b", TimeSpan.Zero);

        Assert.False(file.CanRedo);
    }

    [Fact]
    public void A_change_outside_is_one_step_and_whats_unsaved_is_the_one_before()
    {
        var path = folder.Write("a.uix", "one");
        var file = OpenFile.Open(path);
        file.Type("one typed", TimeSpan.Zero);
        File.WriteAllText(path, "from outside");

        Assert.Equal(OutsideChange.Changed, file.LookOutside());
        Assert.Equal("from outside", file.Text);
        Assert.True(file.IsSaved);
        file.Undo();
        Assert.Equal("one typed", file.Text);
        file.Undo();
        Assert.Equal("one", file.Text);
    }

    [Fact]
    public void Saving_never_writes_over_a_change_nobody_has_seen()
    {
        var path = folder.Write("a.uix", "one");
        var file = OpenFile.Open(path);
        file.Type("mine", TimeSpan.Zero);
        File.WriteAllText(path, "from outside");

        file.Save();

        Assert.Equal("from outside", File.ReadAllText(path));
        Assert.Equal("from outside", file.Text);
        file.Undo();
        Assert.Equal("mine", file.Text);
    }

    [Fact]
    public void A_file_written_again_with_the_same_text_hasnt_changed()
    {
        var path = folder.Write("a.uix", "one");
        var file = OpenFile.Open(path);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(1));

        Assert.Equal(OutsideChange.None, file.LookOutside());
        Assert.False(file.CanUndo);
    }

    [Fact]
    public void A_deleted_file_stays_open_and_typing_makes_it_again()
    {
        var path = folder.Write("a.uix", "one");
        var file = OpenFile.Open(path);
        File.Delete(path);

        Assert.Equal(OutsideChange.Deleted, file.LookOutside());
        Assert.Equal(OutsideChange.None, file.LookOutside());
        Assert.True(file.IsMissing);
        Assert.Equal("one", file.Text);
        file.Type("one two", TimeSpan.Zero);
        Assert.True(file.Save());
        Assert.False(file.IsMissing);
        Assert.Equal("one two", File.ReadAllText(path));
    }

    [Fact]
    public void A_file_that_stops_being_text_isnt_written_over()
    {
        var path = folder.Write("a.uix", "one");
        var file = OpenFile.Open(path);
        byte[] picture = [0x89, 0x50, 0xFF, 0xFE];
        File.WriteAllBytes(path, picture);
        file.Type("one two", TimeSpan.Zero);

        Assert.Equal(OutsideChange.Refused, file.LookOutside());
        Assert.False(file.Save());
        Assert.Contains("UTF-8", file.SaveProblem, StringComparison.Ordinal);
        Assert.Equal(picture, File.ReadAllBytes(path));
        Assert.Equal("one two", file.Text);
    }

    [Fact]
    public void What_cant_be_worked_on_isnt_opened()
    {
        var binary = Path.Combine(folder.Path, "b.uix");
        File.WriteAllBytes(binary, [0xFF, 0xFE, 0x00]);
        var big = folder.Write("big.uix", new string('a', OpenFile.MostBytes + 1));

        Assert.Contains("UTF-8", Assert.Throws<OpenFileException>(() => OpenFile.Open(binary)).Message, StringComparison.Ordinal);
        Assert.Contains("bigger", Assert.Throws<OpenFileException>(() => OpenFile.Open(big)).Message, StringComparison.Ordinal);
        Assert.Contains("isn't there", Assert.Throws<OpenFileException>(() => OpenFile.Open(Path.Combine(folder.Path, "none.uix"))).Message, StringComparison.Ordinal);
        Assert.Contains("a folder", Assert.Throws<OpenFileException>(() => OpenFile.Open(folder.Path)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_file_that_can_only_be_read_says_so_and_saves_once_it_can_be()
    {
        var path = folder.Write("a.uix", "one");
        File.SetAttributes(path, FileAttributes.ReadOnly);
        var file = OpenFile.Open(path);
        file.Type("one two", TimeSpan.Zero);

        Assert.False(file.Save());
        Assert.Equal("it can only be read", file.SaveProblem);
        Assert.Equal("one", File.ReadAllText(path));
        File.SetAttributes(path, FileAttributes.Normal);
        Assert.True(file.Save());
        Assert.Null(file.SaveProblem);
    }

    [Fact]
    public void A_byte_order_mark_and_line_endings_stay()
    {
        var path = Path.Combine(folder.Path, "a.uix");
        File.WriteAllBytes(path, [0xEF, 0xBB, 0xBF, .. "a\r\nb"u8]);
        var file = OpenFile.Open(path);
        Assert.Equal("a\r\nb", file.Text);
        file.Type("a\r\nbc", TimeSpan.Zero);
        file.Save();

        Assert.Equal([0xEF, 0xBB, 0xBF, .. "a\r\nbc"u8], File.ReadAllBytes(path));
    }

    [Fact]
    public void A_link_stays_a_link_and_a_files_mode_stays()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows has no modes, and asks for a right to make links.");
            return;
        }

        var real = folder.Write("real/a.uix", "one");
        File.SetUnixFileMode(real, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead);
        var link = Path.Combine(folder.Path, "link.uix");
        File.CreateSymbolicLink(link, real);
        var file = OpenFile.Open(link);
        file.Type("two", TimeSpan.Zero);

        Assert.True(file.Save());
        Assert.NotNull(new FileInfo(link).LinkTarget);
        Assert.Equal("two", File.ReadAllText(real));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead, File.GetUnixFileMode(real));
    }

    [Theory]
    [InlineData("abc", "abXc")]
    [InlineData("aaa", "aa")]
    [InlineData("", "new")]
    [InlineData("a😀b", "a😁b")]
    [InlineData("one\r\ntwo", "one\ntwo")]
    public void An_edit_makes_one_text_into_the_other_and_back(string before, string after)
    {
        var edit = TextEdit.Between(before, after);

        Assert.Equal(after, edit.ApplyTo(before));
        Assert.Equal(before, edit.Reversed.ApplyTo(after));
        Assert.False(edit.Inserted.Length > 0 && char.IsLowSurrogate(edit.Inserted[0]));
    }
}
