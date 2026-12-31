using Rhodium.Airo;
using Rhodium.Airo.Projects;
using Rhodium.Bundles;
using Rhodium.Vdb;

namespace Rhodium.Roundhouse.Running;

/// <summary>A project's app as it's sent: built, read back as Rhodium would, and held to what Rhodium takes. Rhodium still checks it.</summary>
/// <param name="FileName">What it's called there, such as <c>Dice.app</c>.</param>
/// <param name="Bundle">What it says about itself.</param>
internal sealed record AppFiles(string FileName, Bundle Bundle, IReadOnlyList<(string Path, byte[] Contents)> Files)
{
    /// <exception cref="ProjectException">It can't be built.</exception>
    /// <exception cref="RhodiumException">It can't be sent.</exception>
    /// <exception cref="IOException">It couldn't be written or read.</exception>
    /// <exception cref="UnauthorizedAccessException">It couldn't be written or read.</exception>
    public static AppFiles From(AppProject project)
    {
        using ScratchFolder scratch = new();
        var bundle = project.Build(scratch.Path);
        var name = project.Name + Bundle.Extension;
        if (VdbNames.ProblemWithApp(name) is { } badName)
            throw Problem(badName);

        var root = Path.Combine(scratch.Path, name);
        List<(string, byte[])> files = [];
        long total = 0;
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            // Finder leaves these anywhere it has been.
            if (Path.GetFileName(file) == ".DS_Store")
                continue;
            var path = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (VdbNames.ProblemWithPath(path) is { } badPath)
                throw Problem(badPath);

            // Before it's read, so the wrong folder can't fill the memory.
            total += new FileInfo(file).Length;
            if (total > VdbProtocol.MostBytes || files.Count == VdbProtocol.MostFiles)
                throw new RhodiumException(RhodiumFault.Here, Words.With("appTooBig", project.Name, $"{VdbProtocol.MostFiles}", $"{VdbProtocol.MostBytes / 1024 / 1024}"));
            files.Add((path, File.ReadAllBytes(file)));
        }

        return new AppFiles(name, bundle, files);

        RhodiumException Problem(string why) => new(RhodiumFault.Here, Words.With("notSendable", project.Name, why));
    }
}
