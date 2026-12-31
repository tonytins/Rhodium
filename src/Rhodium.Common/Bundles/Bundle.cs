using Rhodium.Scripting;
using Rhodium.Interface.Xml;

namespace Rhodium.Bundles;

/// <summary>An attribute a reader didn't know and skipped, which may be a typo; see <see cref="Bundle.IgnoredAttributes"/>.</summary>
public sealed record IgnoredAttribute(string Element, string Attribute, int Line);

/// <summary>Why a bundle couldn't be read.</summary>
public sealed class BundleException(string message) : Exception(message)
{
    /// <summary>The line of its <c>Info.xml</c> that's the reason, or <see langword="null"/>.</summary>
    public int? Line { get; init; }

    /// <summary>The attribute of <c>&lt;Info&gt;</c> that's the reason, or <see langword="null"/>.</summary>
    public string? Attribute { get; init; }

    /// <summary>The reason by itself, without which app or line it's about.</summary>
    public string Reason { get; init; } = message;
}

/// <summary>
/// An app: a folder that acts as one thing, <c>Name.app</c>, read from its <c>Contents/Info.xml</c>, which says who it is
/// and where its parts are.
/// </summary>
/// <remarks>
/// <code>
/// Notes.app/
/// └── Contents/
///     ├── Info.xml      &lt;App version="1"&gt;&lt;Info identifier=... name=... /&gt;&lt;/App&gt;
///     ├── Lua/          code; main.lua runs when the app opens
///     └── Resources/    images, string tables, and so on
/// </code>
/// <para>A format <c>version</c> newer than 1, or a <c>requires</c> feature or an element this reader doesn't know,
/// refuses the bundle. An attribute it doesn't know is skipped and listed in <see cref="IgnoredAttributes"/>. A bundle
/// reads completely or throws.</para>
/// <para><c>&lt;Info&gt;</c> takes <c>identifier</c> (required, reverse-DNS such as <c>dev.tonytins.notes</c>),
/// <c>name</c> (required), <c>version</c>, <c>needs</c> (scopes, as in <c>-- Needs:</c>), <c>main</c> (the
/// first script, by default <c>Contents/Lua/main.lua</c>), <c>icon</c>, <c>description</c>, and
/// <c>desktop="true"</c> for one that can have the desktop, and <c>panel="true"</c> for one that's only the panel, which isn't listed
/// with the apps to open. Paths are relative to the bundle and must stay inside it.</para>
/// </remarks>
public sealed class Bundle
{
    /// <summary>The newest <c>Info.xml</c> format version this reader understands.</summary>
    public const int SupportedVersion = 1;

    /// <summary>What a bundle's folder ends with.</summary>
    public const string Extension = ".app";

    /// <summary>Where the first script is, when <c>main</c> doesn't say.</summary>
    public const string DefaultMain = "Contents/Lua/main.lua";

    private const string InfoPath = "Contents/Info.xml";

    private static readonly string[] InfoAttributes = ["identifier", "name", "version", "needs", "main", "icon", "description", "desktop", "panel"];

    private Bundle(
        string path,
        string identifier,
        string name,
        string? version,
        ScriptScopes needs,
        string main,
        string? icon,
        IReadOnlyList<IgnoredAttribute> ignoredAttributes)
    {
        Path = path;
        Identifier = identifier;
        Name = name;
        Version = version;
        Needs = needs;
        Main = main;
        Icon = icon;
        IgnoredAttributes = ignoredAttributes;
    }

    /// <summary>The bundle folder, such as <c>/mnt/system/apps/Notes.app</c>.</summary>
    public string Path { get; }

    /// <summary>Its reverse-DNS identity, such as <c>dev.tonytins.notes</c>.</summary>
    public string Identifier { get; }

    /// <summary>Its name as people see it, such as <c>Notes</c>.</summary>
    public string Name { get; }

    /// <summary>Its own version, such as <c>1.0</c>, or <see langword="null"/>.</summary>
    public string? Version { get; }

    /// <summary>What it's for, in a sentence, or <see langword="null"/>.</summary>
    public string? Description { get; init; }

    /// <summary>Whether it has a desktop to show behind the windows, so it can be chosen for one.</summary>
    public bool HasDesktop { get; init; }

    /// <summary>Whether it's the panel of a shell and nothing else, so there's no reason to open it.</summary>
    public bool HasPanel { get; init; }

    /// <summary>The scopes it declares, for all its code.</summary>
    public ScriptScopes Needs { get; }

    /// <summary>The full path of its first script.</summary>
    public string Main { get; }

    /// <summary>The full path of its icon, or <see langword="null"/>.</summary>
    public string? Icon { get; }

    /// <summary>Attributes the reader didn't know and skipped. Worth logging while developing, to catch typos.</summary>
    public IReadOnlyList<IgnoredAttribute> IgnoredAttributes { get; }

    /// <summary>
    /// Reads the bundle at <paramref name="path"/>.
    /// </summary>
    /// <param name="path">The bundle folder, as a full path with <c>/</c> between folders.</param>
    /// <exception cref="BundleException">It isn't a readable bundle; the message says why.</exception>
    public static Bundle Read(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        var root = path.TrimEnd('/');
        var label = System.IO.Path.GetFileName(root);
        if (!Directory.Exists(root))
            throw new BundleException($"There's no bundle at {root}.");

        var infoPath = $"{root}/{InfoPath}";
        if (!File.Exists(infoPath))
            throw new BundleException($"{label} has no {InfoPath}.");

        FlatXmlDocument document;
        try
        {
            document = FlatXml.Load(infoPath);
        }
        catch (FlatXmlException exception)
        {
            throw Problem(label, exception.Line, exception.Reason);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new BundleException($"{label}'s {InfoPath} couldn't be read: {exception.Message}");
        }

        return FromInfo(root, label, document, path => File.Exists($"{root}/{path}"));
    }

    /// <summary>Reads an <c>Info.xml</c> that may not be in a bundle yet, as <see cref="Read"/> would once it was.</summary>
    /// <param name="info">What it says.</param>
    /// <param name="path">The bundle it's for.</param>
    /// <param name="hasFile">Whether the bundle has a file, by its path inside, such as <c>Contents/Lua/main.lua</c>.</param>
    /// <exception cref="BundleException">It isn't one a bundle can have; the message says why.</exception>
    public static Bundle Parse(string info, string path, Func<string, bool> hasFile)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(hasFile);
        var root = path.TrimEnd('/');
        var label = System.IO.Path.GetFileName(root);
        try
        {
            return FromInfo(root, label, FlatXml.Parse(info), hasFile);
        }
        catch (FlatXmlException exception)
        {
            throw Problem(label, exception.Line, exception.Reason);
        }
    }

    private static Bundle FromInfo(string root, string label, FlatXmlDocument document, Func<string, bool> hasFile)
    {
        if (document.Root.Name != "App")
            throw Problem(label, document.Root.Line, $"The root element must be <App>, not <{document.Root.Name}>.");
        CheckVersion(document.Root, label);

        List<IgnoredAttribute> ignored = [];
        FlatXmlElement? info = null;
        foreach (var child in document.Children)
        {
            if (child.Name != "Info")
                throw Problem(label, child.Line, $"<{child.Name}> isn't something Rhodium knows.");
            if (info is not null)
                throw Problem(label, child.Line, "There's more than one <Info>.");
            info = child;
        }

        if (info is null)
            throw new BundleException($"{label}'s {InfoPath} has no <Info>.") { Line = document.Root.Line, Reason = "There's no <Info>." };

        foreach (var (attribute, _) in info.Attributes)
        {
            if (Array.IndexOf(InfoAttributes, attribute) < 0)
                ignored.Add(new IgnoredAttribute("Info", attribute, info.Line));
        }

        var identifier = Required(info, "identifier", label);
        if (!IsIdentifier(identifier))
            throw Problem(label, info.Line,
                $"\"{identifier}\" isn't a reverse-DNS identifier, such as dev.example.notes: use letters, digits, and hyphens, between dots.", "identifier");

        var name = Required(info, "name", label);
        var needs = ReadNeeds(info, label);
        var icon = info["icon"] is { } iconPath ? Inside(root, iconPath, "icon", label, info.Line) : null;

        var main = Inside(root, info["main"] ?? DefaultMain, "main", label, info.Line);
        if (!hasFile(main[(root.Length + 1)..]))
        {
            var missing = main[(root.Length + 1)..];
            throw new BundleException($"{label} has no {missing} to run.") { Line = info.Line, Attribute = "main", Reason = $"There's no {missing} to run." };
        }

        foreach (var flag in (ReadOnlySpan<string>)["desktop", "panel"])
        {
            if (info[flag] is not (null or "true" or "false"))
                throw Problem(label, info.Line, $"{flag}=\"{info[flag]}\" has to be true or false.", flag);
        }

        return new Bundle(root, identifier, name, info["version"], needs, main, icon, ignored)
        {
            Description = string.IsNullOrWhiteSpace(info["description"]) ? null : info["description"]!.Trim(),
            HasDesktop = info["desktop"] == "true",
            HasPanel = info["panel"] == "true",
        };
    }

    private static void CheckVersion(FlatXmlElement root, string label)
    {
        if (root["version"] is { } text
            && (!int.TryParse(text, out var version) || version < 1))
            throw Problem(label, root.Line, $"version=\"{text}\" isn't a format version, such as 1.");

        if (root["version"] is { } newer && int.Parse(newer) > SupportedVersion)
            throw Problem(label, root.Line,
                $"It's format version {newer}, and Rhodium reads up to {SupportedVersion}.");

        // No features are defined yet, so any required one is one this reader doesn't know.
        if (root["requires"] is { } requires
            && requires.Split(' ', StringSplitOptions.RemoveEmptyEntries) is { Length: > 0 } features)
            throw Problem(label, root.Line,
                $"It requires \"{features[0]}\", which Rhodium doesn't support.");
    }

    private static ScriptScopes ReadNeeds(FlatXmlElement info, string label)
    {
        var needs = ScriptScopes.None;
        foreach (var name in (info["needs"] ?? "").Split([' ', ','], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!ScriptScopeNames.TryParse(name, out var scope, out var error))
                throw Problem(label, info.Line, $"needs: {error}", "needs");
            needs |= scope;
        }

        return needs;
    }

    private static string Required(FlatXmlElement info, string attribute, string label) =>
        string.IsNullOrWhiteSpace(info[attribute])
            ? throw Problem(label, info.Line, $"<Info> needs {attribute}=\"...\".", attribute)
            : info[attribute]!.Trim();

    /// <summary>The full path of a path inside the bundle, refusing one that would leave it.</summary>
    private static string Inside(string root, string relative, string attribute, string label, int line)
    {
        if (!SystemDirectory.IsValidPath(relative))
            throw Problem(label, line,
                $"{attribute}=\"{relative}\" must be a path inside the bundle, such as Contents/Resources/AppIcon.png.", attribute);
        return $"{root}/{relative}";
    }

    /// <summary>Whether this is an identity an app can have: letters, digits, and hyphens, between dots.</summary>
    public static bool IsIdentifier(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        var parts = identifier.Split('.');
        if (parts.Length < 2)
            return false;

        foreach (var part in parts)
        {
            if (part.Length == 0 || part[0] == '-' || part[^1] == '-')
                return false;
            foreach (var character in part)
            {
                if (!char.IsAsciiLetterOrDigit(character) && character != '-')
                    return false;
            }
        }

        return true;
    }

    private static BundleException Problem(string label, int line, string message, string? attribute = null) =>
        new($"{label}'s {InfoPath}, line {line}: {message}") { Line = line, Attribute = attribute, Reason = message };
}
