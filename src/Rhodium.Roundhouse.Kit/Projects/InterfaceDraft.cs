using Rhodium.Airo.Projects;
using Rhodium.Interface.Xml;

namespace Rhodium.Roundhouse.Projects;

/// <summary>The kinds of interface there are.</summary>
public enum InterfaceKind
{
    Window,
    ShellScreen,
    Panel,
    Drawer,
    StatusItem,
}

/// <summary>An interface someone is about to add to a project, as far as they've said.</summary>
/// <param name="Name">What its file is called, or empty for the one that's offered.</param>
public sealed record InterfaceDraft(AppProject Project, InterfaceKind Kind, string Name)
{
    private const string Extension = ".uix";

    /// <summary>The name it gets unless another is typed: its kind's, with a number when that's taken.</summary>
    public string OfferedName
    {
        get
        {
            var start = Kind switch
            {
                InterfaceKind.ShellScreen => "screen",
                InterfaceKind.StatusItem => "item",
                _ => Kind.ToString().ToLowerInvariant(),
            };
            var name = start;
            for (var number = 2; File.Exists(PathFor(name)); number++)
                name = $"{start}-{number}";
            return name;
        }
    }

    public string UsedName
    {
        get
        {
            var typed = Name.Trim();
            if (typed.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
                typed = typed[..^Extension.Length];
            return typed.Length > 0 ? typed : OfferedName;
        }
    }

    /// <summary>What it would make, from the project's folder.</summary>
    public string Target => $"App/Resources/{UsedName}{Extension}";

    /// <summary>Why it can't be made, or <see langword="null"/>.</summary>
    public string? Problem() => FileNames.WhyNot(UsedName)
        ?? (File.Exists(PathFor(UsedName)) ? Words.With("fileThere", UsedName + Extension) : null);

    /// <summary>Makes the file. It won't write over one.</summary>
    /// <returns>Its path.</returns>
    /// <exception cref="InvalidOperationException">It has a problem.</exception>
    /// <exception cref="IOException">It couldn't be written.</exception>
    /// <exception cref="UnauthorizedAccessException">It couldn't be written.</exception>
    public string Make()
    {
        if (Problem() is { } problem)
            throw new InvalidOperationException(problem);
        var path = PathFor(UsedName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using StreamWriter writer = new(new FileStream(path, FileMode.CreateNew, FileAccess.Write));
        writer.Write(Document(Kind, UsedName));
        return path;
    }

    /// <summary>The smallest document of a kind.</summary>
    internal static string Document(InterfaceKind kind, string name)
    {
        var shown = FlatXml.EncodeValue(name, '"');
        var inside = kind switch
        {
            InterfaceKind.Window => """  <Window width="320" height="200"/>""",
            InterfaceKind.ShellScreen => "  <Shell/>",
            InterfaceKind.Panel => """
                  <Panel/>
                  <Shelf name="shelf"/>
                """,
            InterfaceKind.Drawer => """  <Drawer width="260"/>""",

            // It's only allowed a size when it opens something.
            _ => $"""
                  <StatusItem name="{shown}" title="{FlatXml.EncodeValue(char.ToUpperInvariant(name[0]) + name[1..], '"')}" width="240" height="60"/>

                  <Text x="12" y="12" right="12" text="{Words.Of("newText")}"/>
                """,
        };
        return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <Interface version="1">
            {inside}
            </Interface>

            """.ReplaceLineEndings("\n");
    }

    private string PathFor(string name) => Path.Combine(Project.AppFolder, "Resources", name + Extension);
}
