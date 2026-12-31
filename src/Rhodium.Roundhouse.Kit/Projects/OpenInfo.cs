using Rhodium.Airo.Projects;
using Rhodium.Bundles;
using Rhodium.Interface.Xml;
using Rhodium.Roundhouse.Documents;
using Rhodium.Roundhouse.Files;
using Rhodium.Roundhouse.Xml;
using Rhodium.Scripting;

namespace Rhodium.Roundhouse.Projects;

/// <summary>
/// A project's <c>Info.xml</c>, which says what its app is. It's checked with the reader Rhodium opens apps with. What's in it can be changed
/// an attribute at a time, with the rest left as it was written.
/// </summary>
public sealed class OpenInfo : OpenDocument
{
    private const string Contents = "Contents/";

    private readonly AppProject project;
    private string text = "";
    private FlatXmlDocument? xml;
    private IReadOnlyList<string> notes = [];

    private OpenInfo(OpenFile file, AppProject project)
        : base(file)
    {
        this.project = project;
        Read();
    }

    /// <summary>What the app is, as it was last read, or <see langword="null"/> when nothing could be since it was opened.</summary>
    public FlatXmlElement? Info { get; private set; }

    /// <summary>Whether the text can't be read at all, so there's nothing to change an attribute in.</summary>
    public bool IsUnreadable { get; private set; }

    /// <summary>The attribute that's the mistake, or <see langword="null"/>.</summary>
    public string? MistakenAttribute { get; private set; }

    public override IReadOnlyList<string> Notes => notes;

    public override IReadOnlyList<TextPiece>? Pieces => xml is not null && text == File.Text ? TextPiece.In(text, xml) : null;

    /// <summary>What the app may use, whether or not the names are ones Rhodium knows.</summary>
    public IReadOnlyList<string> Needs => NeedsOf(Info);

    /// <exception cref="OpenFileException">The file can't be worked on.</exception>
    public static OpenInfo Open(AppProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        return new OpenInfo(OpenFile.Open(PathIn(project)), project);
    }

    public static string PathIn(AppProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        return Path.Combine(project.AppFolder, "Info.xml");
    }

    public override void Read()
    {
        (Mistake, MistakenAttribute, var bundle) = Check(File.Text);
        try
        {
            var read = FlatXml.Parse(File.Text);
            IsUnreadable = read.Children.Count(child => child.Name == "Info") != 1;
            if (!IsUnreadable)
                (text, xml, Info) = (File.Text, read, read.Children.First(child => child.Name == "Info"));
        }
        catch (FlatXmlException)
        {
            IsUnreadable = true;
        }

        notes = bundle is null ? [] : [.. NotesOn(bundle)];
    }

    /// <summary>The script it starts with may have come or gone.</summary>
    public override bool HasChangedAround()
    {
        var (before, notesBefore) = (Mistake, notes);
        Read();
        return Mistake != before || !notes.SequenceEqual(notesBefore);
    }

    /// <summary>Changes an attribute, as one step to undo.</summary>
    /// <param name="value">What it says, or <see langword="null"/> to leave it out.</param>
    /// <returns>Why it wasn't changed, or <see langword="null"/>.</returns>
    public string? Set(string attribute, string? value)
    {
        ArgumentException.ThrowIfNullOrEmpty(attribute);
        if (IsUnreadable || xml is null || Info is null || Info[attribute] == value)
            return null;
        var element = xml.Children.ToList().IndexOf(Info);
        var changed = value is null ? FlatXmlEditor.RemoveAttribute(text, xml, element, attribute) : FlatXmlEditor.SetAttribute(text, xml, element, attribute, value);

        // Another attribute's mistake is no reason to refuse this one.
        var (mistake, about, _) = Check(changed);
        if (mistake is not null && about == attribute)
            return mistake.Reason;
        File.Change(changed);
        return null;
    }

    /// <summary>Lets the app use something, or not.</summary>
    /// <returns>Why it wasn't changed, or <see langword="null"/>.</returns>
    public string? SetNeed(ScriptScopes scope, bool isNeeded)
    {
        var name = ScriptScopeNames.Name(scope);
        var needs = Needs.Where(need => !string.Equals(need, name, StringComparison.OrdinalIgnoreCase)).ToList();
        if (isNeeded)
            needs.Add(name);
        return Set("needs", needs.Count == 0 ? null : string.Join(' ', needs));
    }

    /// <summary>The project's file for a path in the app, such as <c>Contents/Lua/main.lua</c>.</summary>
    public static string FileOf(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path.StartsWith(Contents, StringComparison.Ordinal) ? $"App/{path[Contents.Length..]}" : path;
    }

    /// <summary>The app's path for one of the project's files, such as <c>App/Lua/main.lua</c>.</summary>
    public static string PathOf(ProjectFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return Contents + file.Path["App/".Length..];
    }

    private static string[] NeedsOf(FlatXmlElement? info) => (info?["needs"] ?? "").Split([' ', ','], StringSplitOptions.RemoveEmptyEntries);

    private bool HasFile(string path) => System.IO.File.Exists(Path.Combine(project.Root, FileOf(path)));

    private (TextMistake? Mistake, string? Attribute, Bundle? Bundle) Check(string info)
    {
        try
        {
            return (null, null, Bundle.Parse(info, project.Name + Bundle.Extension, HasFile));
        }
        catch (BundleException exception)
        {
            return (new TextMistake(exception.Reason, exception.Line ?? 1), exception.Attribute, null);
        }
    }

    // Rhodium does without these, so they stop nothing.
    private IEnumerable<string> NotesOn(Bundle bundle)
    {
        foreach (var skipped in bundle.IgnoredAttributes)
            yield return Words.With("infoSkips", skipped.Attribute);
        if (Info?["icon"] is { } icon && !HasFile(icon))
            yield return Words.With("infoHasNo", icon);
        if (bundle.HasPanel && !bundle.Needs.HasFlag(ScriptScopes.System))
            yield return Words.Of("panelNeedsSystem");
    }
}
