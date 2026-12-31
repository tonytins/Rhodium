using Rhodium.Airo.Projects;

namespace Rhodium.Roundhouse.Projects;

/// <summary>What a project's files were at one moment, to tell whether any has changed since, whoever changed it.</summary>
public sealed class ProjectStamp : IEquatable<ProjectStamp>
{
    private readonly List<(string Path, long Length, DateTime Written)> files;

    private ProjectStamp(List<(string, long, DateTime)> files) => this.files = files;

    /// <returns>The stamp, or <see langword="null"/> while the files can't be looked at.</returns>
    public static ProjectStamp? Of(AppProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        try
        {
            return new ProjectStamp([.. ProjectFile.In(project).Select(file =>
            {
                FileInfo info = new(Path.Combine(project.Root, file.Path));
                return (file.Path, info.Length, info.LastWriteTimeUtc);
            })]);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public bool Equals(ProjectStamp? other) => other is not null && files.SequenceEqual(other.files);

    public override bool Equals(object? obj) => Equals(obj as ProjectStamp);

    public override int GetHashCode() => files.Count;
}
