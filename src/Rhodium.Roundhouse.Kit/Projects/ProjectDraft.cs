using System.Globalization;
using System.Text;
using Rhodium.Airo.Projects;
using Rhodium.Bundles;
using Rhodium.Interface.Xml;

namespace Rhodium.Roundhouse.Projects;

/// <summary>What a new project's app starts with.</summary>
public enum StartsWith
{
    Window,
    ShellScreen,
    Desktop,
    Panel,
}

/// <summary>Which of the things asked for is wrong.</summary>
public enum DraftField
{
    Name,
    Identifier,
    Folder,
}

/// <summary>What's wrong with a draft.</summary>
/// <param name="MayBeUnfinished">Whether someone may only be part way through typing it.</param>
public sealed record DraftProblem(DraftField Field, string Reason, bool MayBeUnfinished = false);

/// <summary>A project someone is about to make, as far as they've said.</summary>
/// <param name="Name">What it's called.</param>
/// <param name="Kind">What it starts with.</param>
/// <param name="Identifier">Its identity, or empty for the one that's offered.</param>
/// <param name="Folder">Where it goes, as it was typed.</param>
/// <param name="IdentifierStart">What an offered identity starts with, such as <c>dev.example</c>.</param>
public sealed record ProjectDraft(string Name, StartsWith Kind, string Identifier, string Folder, string IdentifierStart)
{
    /// <summary>What an identity starts with until someone gives one.</summary>
    public const string FirstIdentifierStart = "dev.example";

    /// <summary>The identity it gets unless another is typed: the name's letters and digits, with hyphens between words. It's empty until there's a name.</summary>
    public string OfferedIdentifier => Trimmed.Length == 0 ? "" : $"{IdentifierStart}.{Tail(Trimmed)}";

    public string UsedIdentifier => Identifier.Trim() is { Length: > 0 } typed ? typed : OfferedIdentifier;

    /// <summary>What it would make, as people write it.</summary>
    public string Target => $"{HomePath.Short(HomePath.Full(Folder) ?? Folder.Trim())}{Path.DirectorySeparatorChar}{Trimmed}{AppProject.Extension}";

    private string Trimmed => Name.Trim();

    /// <summary>What's wrong with it, or <see langword="null"/>. An empty name isn't a mistake, and still can't be made.</summary>
    public DraftProblem? Problem()
    {
        if (Trimmed.Length > 0 && FileNames.WhyNot(Trimmed) is { } odd)
            return new DraftProblem(DraftField.Name, odd, Trimmed.EndsWith('.'));
        if (Identifier.Trim() is { Length: > 0 } typed && !Bundle.IsIdentifier(typed))
            return new DraftProblem(DraftField.Identifier, Words.Of("identifierRule"), true);
        if (Folder.Trim().Length == 0)
            return new DraftProblem(DraftField.Folder, Words.Of("needsFolder"), true);
        if (HomePath.Full(Folder) is not { } folder || !Directory.Exists(folder))
            return new DraftProblem(DraftField.Folder, Words.With("noSuchFolder", Folder.Trim()), true);
        if (Trimmed.Length > 0 && Path.Combine(folder, Trimmed + AppProject.Extension) is var target && Path.Exists(target))
            return new DraftProblem(DraftField.Name, Words.With("projectThere", Path.GetFileName(target), HomePath.Short(folder)));
        return null;
    }

    /// <summary>Makes the project, whole or not at all.</summary>
    /// <returns>Its folder.</returns>
    /// <exception cref="InvalidOperationException">It has a problem, or no name.</exception>
    /// <exception cref="IOException">It couldn't be written.</exception>
    /// <exception cref="UnauthorizedAccessException">It couldn't be written.</exception>
    public string Make()
    {
        if (Trimmed.Length == 0 || Problem() is not null)
            throw new InvalidOperationException("The draft isn't one that can be made.");
        var folder = HomePath.Full(Folder)!;
        var target = Path.Combine(folder, Trimmed + AppProject.Extension);
        var scratch = Path.Combine(folder, $".{Trimmed}-{Guid.NewGuid():N}");
        try
        {
            Write(scratch, "App/Info.xml", Info());
            Write(scratch, "App/Resources/main.uix", InterfaceDraft.Document(Kind switch
            {
                StartsWith.Window => InterfaceKind.Window,
                StartsWith.Panel => InterfaceKind.Panel,
                _ => InterfaceKind.ShellScreen,
            }, "main"));
            Write(scratch, "App/Lua/main.lua", Code());
            Write(scratch, "Tests/opening.lua", Test());
            Directory.Move(scratch, target);
            return target;
        }
        finally
        {
            if (Directory.Exists(scratch))
                Directory.Delete(scratch, recursive: true);
        }
    }

    private static void Write(string folder, string path, string text)
    {
        var full = Path.Combine(folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    private static string Tail(string name)
    {
        StringBuilder tail = new();
        foreach (var one in name.Normalize(NormalizationForm.FormD))
        {
            if (char.IsAsciiLetterOrDigit(one))
                tail.Append(char.ToLowerInvariant(one));
            else if (CharUnicodeInfo.GetUnicodeCategory(one) != UnicodeCategory.NonSpacingMark && tail.Length > 0 && tail[^1] != '-')
                tail.Append('-');
        }

        return tail.ToString().Trim('-') is { Length: > 0 } made ? made : "app";
    }

    private string Info()
    {
        var more = Kind switch
        {
            StartsWith.Desktop => " desktop=\"true\"",
            StartsWith.Panel => " needs=\"system\" panel=\"true\"",
            _ => "",
        };
        return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <App version="1">
              <Info identifier="{UsedIdentifier}" name="{FlatXml.EncodeValue(Trimmed, '"')}" version="1.0"{more}/>
            </App>

            """.ReplaceLineEndings("\n");
    }

    private string Code() => Kind == StartsWith.Desktop
        ? """
            -- The system asks for the desktop when someone chooses this app for it.
            foundation.ui.onShow(function(part)
              if part == "desktop" or not part then foundation.ui.open("main.uix") end
            end)

            if foundation.ui.part ~= "desktop" then foundation.ui.open("main.uix") end

            """.ReplaceLineEndings("\n")
        : "local window = foundation.ui.open(\"main.uix\")\n";

    // A name has no quotation marks or backslashes in it.
    private string Test() => (Kind switch
    {
        StartsWith.Desktop => """
            test.case("Can have the desktop", function(app)
              -- Opened by itself, it covers the desktop until it's minimized.
              app:key("Ctrl+M")
              app:desktop()
              test.equal(app:windows(), 1)
            end)

            """,
        StartsWith.Panel => """
            test.case("Has an empty shelf", function(app)
              test.equal(#app:items("shelf"), 0)
            end)

            """,
        _ => $"""
            test.case("Opens", function(app)
              test.equal(app:title(), "{Trimmed}")
            end)

            """,
    }).ReplaceLineEndings("\n");
}
