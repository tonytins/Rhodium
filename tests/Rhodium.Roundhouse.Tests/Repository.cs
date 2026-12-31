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

    private static string FindRoot([CallerFilePath] string file = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "../.."));
}
