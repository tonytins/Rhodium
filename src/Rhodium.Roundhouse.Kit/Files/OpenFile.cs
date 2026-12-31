using System.Text;

namespace Rhodium.Roundhouse.Files;

/// <summary>Why a file can't be opened, in words for whoever asked.</summary>
public sealed class OpenFileException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>What became of a file outside Roundhouse.</summary>
public enum OutsideChange
{
    None,

    /// <summary>It says something else now, and so does this.</summary>
    Changed,

    /// <summary>It isn't there any more. What it said is still here.</summary>
    Deleted,

    /// <summary>It's something that can't be opened now. What it said is still here, and won't be written over it.</summary>
    Refused,
}

/// <summary>
/// A file someone is working on: its text, its undo, and whether it's on the disk. It keeps no clock and starts nothing by itself. Whoever
/// has it says when to save, and when to look for changes from outside.
/// </summary>
public sealed class OpenFile
{
    /// <summary>The biggest a file can be.</summary>
    public const int MostBytes = 1024 * 1024;

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly byte[] Mark = [0xEF, 0xBB, 0xBF];

    private readonly TextHistory history = new();
    private bool hasMark;
    private string saved;
    private (DateTime Written, long Length)? stamp;

    // Why what's on the disk can't be written over.
    private string? refusal;

    private OpenFile(string path, string text, bool hasMark, (DateTime, long) stamp)
    {
        Path = path;
        (Text, saved, this.hasMark, this.stamp) = (text, text, hasMark, stamp);
    }

    /// <summary>Where it is, as a full path.</summary>
    public string Path { get; }

    public string Name => System.IO.Path.GetFileName(Path);

    public string Text { get; private set; }

    /// <summary>Whether everything typed is on the disk.</summary>
    public bool IsSaved => Text == saved;

    /// <summary>Whether it has been deleted, and nothing has been typed since.</summary>
    public bool IsMissing { get; private set; }

    /// <summary>Why it couldn't be saved the last time, or <see langword="null"/>.</summary>
    public string? SaveProblem { get; private set; }

    public bool CanUndo => history.CanUndo;

    public bool CanRedo => history.CanRedo;

    /// <summary>The text changed some other way than by <see cref="Type"/>, so whatever shows it has to follow.</summary>
    public event Action<TextEdit>? Edited;

    /// <summary>Opens a file.</summary>
    /// <exception cref="OpenFileException">It isn't one that can be worked on.</exception>
    public static OpenFile Open(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        path = System.IO.Path.GetFullPath(path);
        try
        {
            var (text, hasMark, stamp) = Read(path);
            return new OpenFile(path, text, hasMark, stamp);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new OpenFileException(Words.With("notOpened", System.IO.Path.GetFileName(path), Reason(exception)), exception);
        }
    }

    /// <summary>Takes the text as it is after someone typed.</summary>
    /// <param name="now">When, on any clock, so that typing without a pause is one step of undo.</param>
    public void Type(string text, TimeSpan now)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text == Text)
            return;
        history.Add(TextEdit.Between(Text, text), now);
        Text = text;
    }

    /// <summary>Changes the text some other way than by typing, as one step.</summary>
    public void Change(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text == Text)
            return;
        var edit = TextEdit.Between(Text, text);
        history.Add(edit);
        Make(edit);
    }

    public void Undo()
    {
        if (CanUndo)
            Make(history.Undo());
    }

    public void Redo()
    {
        if (CanRedo)
            Make(history.Redo());
    }

    /// <summary>Puts what's been typed on the disk. If the file has changed outside since, that's taken first, as one step to undo.</summary>
    /// <returns>Whether it's all there. If it isn't, <see cref="SaveProblem"/> says why.</returns>
    public bool Save()
    {
        if (IsSaved)
        {
            SaveProblem = null;
            return true;
        }

        if (LookOutside() == OutsideChange.Changed)
            return true;
        SaveProblem = refusal ?? Write();
        return SaveProblem is null;
    }

    /// <summary>Looks at the disk, and takes the file's text if it's different.</summary>
    public OutsideChange LookOutside()
    {
        try
        {
            FileInfo file = new(Path);
            if (!file.Exists)
            {
                if (stamp is null)
                    return OutsideChange.None;
                (stamp, refusal, IsMissing) = (null, null, true);
                return OutsideChange.Deleted;
            }

            if (stamp == (file.LastWriteTimeUtc, file.Length))
                return OutsideChange.None;
            var (text, mark, read) = Read(Path);
            (stamp, refusal, IsMissing, hasMark) = (read, null, false, mark);
            if (text == saved)
                return OutsideChange.None;
            saved = text;
            SaveProblem = null;
            if (text == Text)
                return OutsideChange.None;
            var edit = TextEdit.Between(Text, text);
            history.Add(edit);
            Make(edit);
            return OutsideChange.Changed;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or OpenFileException)
        {
            var before = refusal;
            refusal = exception is OpenFileException ? exception.Message : Reason(exception);
            return before == refusal ? OutsideChange.None : OutsideChange.Refused;
        }
    }

    /// <summary>Why what's on the disk now can't be taken or written over, or <see langword="null"/>.</summary>
    public string? Refusal => refusal;

    private void Make(TextEdit edit)
    {
        Text = edit.ApplyTo(Text);
        Edited?.Invoke(edit);
    }

    // It's written beside the file and takes its place, so nobody ever reads half of it.
    private string? Write()
    {
        var text = Text;
        var target = Path;
        string? beside = null;
        try
        {
            // A link stays a link.
            if (File.Exists(Path))
                target = File.ResolveLinkTarget(Path, returnFinalTarget: true)?.FullName ?? Path;
            FileInfo existing = new(target);
            if (existing is { Exists: true, IsReadOnly: true })
                return Words.Of("onlyRead");

            beside = System.IO.Path.Combine(existing.DirectoryName!, $".{existing.Name}.{Guid.NewGuid():N}.tmp");
            using (FileStream stream = new(beside, FileMode.CreateNew, FileAccess.Write))
            {
                if (hasMark)
                    stream.Write(Mark);
                stream.Write(Utf8.GetBytes(text));
            }

            if (existing.Exists && !OperatingSystem.IsWindows())
                File.SetUnixFileMode(beside, existing.UnixFileMode);
            File.Move(beside, target, overwrite: true);
            FileInfo written = new(target);
            (saved, stamp, IsMissing) = (text, (written.LastWriteTimeUtc, written.Length), false);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or EncoderFallbackException)
        {
            return exception is EncoderFallbackException ? Words.Of("halfCharacter") : Reason(exception);
        }
        finally
        {
            RemoveQuietly(beside);
        }
    }

    private static void RemoveQuietly(string? path)
    {
        try
        {
            if (path is not null)
                File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Why it couldn't be saved is worth more than a stray file.
        }
    }

    private static (string Text, bool HasMark, (DateTime, long) Stamp) Read(string path)
    {
        var name = System.IO.Path.GetFileName(path);

        // Taken before the text, so a change while it's being read is noticed the next time.
        FileInfo file = new(path);
        if (Directory.Exists(path))
            throw new OpenFileException(Words.With("isFolder", name));
        if (file.Exists && file.Length > MostBytes)
            throw new OpenFileException(Words.With("tooBig", name, $"{MostBytes / 1024 / 1024}"));
        var stamp = (file.LastWriteTimeUtc, file.Exists ? file.Length : 0);
        var bytes = File.ReadAllBytes(path);
        var hasMark = bytes.AsSpan().StartsWith(Mark);
        try
        {
            return (Utf8.GetString(hasMark ? bytes.AsSpan(Mark.Length) : bytes), hasMark, stamp);
        }
        catch (DecoderFallbackException exception)
        {
            throw new OpenFileException(Words.With("notUtf8", name), exception);
        }
    }

    // .NET's own reasons name the whole path, which whoever reads this already knows.
    private static string Reason(Exception exception) => exception switch
    {
        FileNotFoundException => Words.Of("fileMissing"),
        DirectoryNotFoundException => Words.Of("folderMissing"),
        UnauthorizedAccessException => Words.Of("notAllowed"),
        _ => exception.Message.TrimEnd('.'),
    };
}
