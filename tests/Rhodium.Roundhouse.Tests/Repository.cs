using System.Runtime.CompilerServices;
using Rhodium.Roundhouse;
using Rhodium.Roundhouse.Interfaces;

namespace Rhodium.Tests;

/// <summary>What tests share: Rhodium's own files, and where the repository is.</summary>
internal static class Repository
{
    public static string Root { get; } = FindRoot();

    /// <summary>Rhodium's files. One that can't be read fails the test that asked for it.</summary>
    public static SystemFiles System { get; } = new(problem => throw new InvalidOperationException(problem));

    /// <summary>Opens an interface with this text, by itself.</summary>
    public static OpenInterface Open(Folder folder, string text) => OpenInterface.Open(folder.Write("test.uix", text), System);

    /// <summary>Opens one that's in the repository, where it is, for its words and pictures. Nothing is written unless it's saved, so don't.</summary>
    public static OpenInterface OpenBuiltIn(string path) => OpenInterface.Open(Path.Combine(Root, path), System);

    /// <summary>Every interface there is.</summary>
    public static IEnumerable<string> FindInterfaces() =>
        new[] { "apps", "samples", "rootfs/system" }
            .SelectMany(part => Directory.GetFiles(Path.Combine(Root, part), "*.uix", SearchOption.AllDirectories))
            .Where(path => !path.Split('/', '\\').Any(part => part is "bin" or "obj" || part.EndsWith(".app", StringComparison.Ordinal)))
            .Select(path => Path.GetRelativePath(Root, path)).Order(StringComparer.Ordinal);

    private static string FindRoot([CallerFilePath] string file = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "../.."));
}
