using System.Text.Json;
using System.Text.Json.Serialization;
using Rhodium.Airo.Projects;

namespace Rhodium.Roundhouse.Projects;

/// <summary>Something that was worked on before.</summary>
/// <param name="Path">A project's folder, or a file.</param>
public sealed record RecentPlace(string Path)
{
    private bool IsProject => Path.EndsWith(AppProject.Extension, StringComparison.OrdinalIgnoreCase);

    public string Name => IsProject ? System.IO.Path.GetFileNameWithoutExtension(Path) : System.IO.Path.GetFileName(Path);

    /// <summary>The folder it's in, as people write it. A long one keeps its last part, which tells two projects apart.</summary>
    public string Folder
    {
        get
        {
            var folder = HomePath.Short(System.IO.Path.GetDirectoryName(Path) ?? "");
            return folder.Length <= 32 ? folder : $"{(folder[0] == '~' ? "~/" : "")}…/{System.IO.Path.GetFileName(folder)}";
        }
    }

    /// <summary>Whether it's still there. Its drive may only be unplugged.</summary>
    public bool IsThere => IsProject ? Directory.Exists(Path) : File.Exists(Path);

    /// <summary>The app's picture, or <see langword="null"/>.</summary>
    public string? Icon => IsProject && System.IO.Path.Combine(Path, "App", "Resources", "AppIcon.png") is var icon && File.Exists(icon) ? icon : null;
}

/// <summary>
/// What Roundhouse remembers between times: what was worked on last, and what was chosen for the last new project. Losing it loses no work, so a
/// file that can't be read is put aside, and one that can't be written is only reported.
/// </summary>
public sealed class Memory
{
    /// <summary>How many places are kept.</summary>
    public const int Most = 10;

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    private readonly string file;
    private readonly Action<string> report;
    private Kept kept = new();

    /// <param name="file">Where it's kept.</param>
    /// <param name="report">Hears about what couldn't be read or written.</param>
    public Memory(string file, Action<string> report)
    {
        ArgumentException.ThrowIfNullOrEmpty(file);
        ArgumentNullException.ThrowIfNull(report);
        (this.file, this.report) = (file, report);
        Read();
    }

    /// <summary>Where a person's own is.</summary>
    public static string DefaultFile =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Rhodium", "Roundhouse", "memory.json");

    /// <summary>What was worked on, the latest first.</summary>
    public IReadOnlyList<RecentPlace> Recent => [.. kept.Recent.Select(path => new RecentPlace(path))];

    /// <summary>A new project to begin with, as the last one was made.</summary>
    public ProjectDraft NextProject => new(
        "",
        kept.StartsWith,
        "",
        HomePath.Short(kept.Folder ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),
        kept.IdentifierStart ?? ProjectDraft.FirstIdentifierStart);

    /// <summary>Puts something at the top of what was worked on.</summary>
    public void Add(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        kept.Recent = [path, .. kept.Recent.Where(one => one != path).Take(Most - 1)];
        Write();
    }

    /// <summary>Takes something off the list. Its files stay.</summary>
    public void Remove(string path)
    {
        kept.Recent = [.. kept.Recent.Where(one => one != path)];
        Write();
    }

    /// <summary>Remembers how a project was made.</summary>
    public void Made(ProjectDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        kept.StartsWith = draft.Kind;
        kept.Folder = HomePath.Full(draft.Folder);
        kept.IdentifierStart = draft.UsedIdentifier[..draft.UsedIdentifier.LastIndexOf('.')];
        Write();
    }

    private void Read()
    {
        try
        {
            if (!File.Exists(file))
                return;
            kept = JsonSerializer.Deserialize<Kept>(File.ReadAllText(file), Options) ?? new Kept();

            // Someone may have edited it.
            kept.Recent = [.. (kept.Recent ?? []).Where(path => !string.IsNullOrEmpty(path)).Distinct(StringComparer.Ordinal).Take(Most)];
            if (!Enum.IsDefined(kept.StartsWith))
                kept.StartsWith = StartsWith.Window;
        }
        catch (JsonException exception)
        {
            report($"{file} couldn't be read, so it was put aside: {exception.Message}");
            kept = new Kept();
            Try(() => File.Move(file, file + ".unreadable", overwrite: true));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            report($"{file} couldn't be read: {exception.Message}");
        }
    }

    private void Write() => Try(() =>
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var beside = $"{file}.{Guid.NewGuid():N}.tmp";
        File.WriteAllText(beside, JsonSerializer.Serialize(kept, Options));
        File.Move(beside, file, overwrite: true);
    });

    private void Try(Action write)
    {
        try
        {
            write();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            report($"{file} couldn't be written: {exception.Message}");
        }
    }

    private sealed class Kept
    {
        public IReadOnlyList<string> Recent { get; set; } = [];

        public string? Folder { get; set; }

        public string? IdentifierStart { get; set; }

        public StartsWith StartsWith { get; set; }

        /// <summary>What a newer Roundhouse put here, which is written back as it was.</summary>
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Others { get; set; }
    }
}
