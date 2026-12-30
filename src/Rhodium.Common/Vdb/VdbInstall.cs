using Rhodium.Bundles;
using Rhodium.Storage;

namespace Rhodium.Vdb;

/// <summary>
/// One app on its way here. Its files wait in a folder of their own, and the apps folder only changes once all of them have
/// arrived and the app can be read.
/// </summary>
/// <remarks>
/// The first thing that goes wrong is kept, and what comes after it is passed over, so the computer can send a whole app
/// without waiting for an answer to each part.
/// </remarks>
internal sealed class VdbInstall
{
    private readonly IVdbHost host;
    private readonly string app;
    private readonly string waiting;
    private readonly HashSet<string> paths = new(StringComparer.OrdinalIgnoreCase);
    private int total;
    private string? problem;

    // The file that's arriving.
    private string path = "";
    private byte[]? file;
    private int received;

    /// <param name="app">Its folder's name, which has been checked.</param>
    public VdbInstall(IVdbHost host, string app)
    {
        this.host = host;
        this.app = app;
        waiting = $"{host.IncomingFolder}/{app}";
        Try("couldn't be started", () =>
        {
            Clear();
            Directory.CreateDirectory(waiting);
        });
    }

    /// <summary>Starts a file, whose bytes follow.</summary>
    public void BeginFile(string size, string name)
    {
        if (problem is not null)
            return;
        if (file is not null)
            problem = $"{path} is {received} bytes, not {file.Length}";
        else if (VdbNames.ProblemWithPath(name) is { } wrong)
            problem = wrong;
        else if (!VdbNames.TryReadSize(size, out var length) || length > VdbProtocol.MostBytes - total)
            problem = $"an app is at most {VdbProtocol.MostBytes / (1024 * 1024)} MiB";
        else if (paths.Count == VdbProtocol.MostFiles)
            problem = $"an app has at most {VdbProtocol.MostFiles} files";
        else if (!paths.Add(name))
            problem = $"{name} was sent twice";
        else
            MakeRoom(name, length);
    }

    private void MakeRoom(string name, int length)
    {
        try
        {
            (path, file, received) = (name, LargeArray.Of<byte>(length), 0);
        }
        catch (OutOfMemoryException)
        {
            problem = $"there isn't enough memory in one piece for {name}";
            return;
        }

        total += length;
        if (length == 0)
            Finish();
    }

    /// <summary>Adds the next of the file's bytes, and writes it once that's all of them.</summary>
    public void Add(ReadOnlySpan<byte> bytes)
    {
        if (problem is not null)
            return;
        if (file is null)
            problem = "there were bytes that belong to no file";
        else if (bytes.Length > file.Length - received)
            problem = $"{path} is more than {file.Length} bytes";
        else
        {
            bytes.CopyTo(file.AsSpan(received));
            received += bytes.Length;
            if (received == file.Length)
                Finish();
        }
    }

    /// <summary>Installs the app, in place of any copy that's there, which is closed first.</summary>
    /// <returns>Why it couldn't, or <see langword="null"/>. Either way, nothing is left waiting.</returns>
    public string? Commit()
    {
        if (problem is null && file is not null)
            problem = $"{path} is {received} bytes, not {file.Length}";
        if (problem is null)
            Try("couldn't be installed", PutInPlace);
        Abandon();
        return problem;
    }

    /// <summary>Throws away whatever has arrived.</summary>
    public void Abandon()
    {
        file = null;
        Try("couldn't be cleared away", Clear);
    }

    private void Clear()
    {
        if (Directory.Exists(host.IncomingFolder))
            Directory.Delete(host.IncomingFolder, recursive: true);
    }

    private void Finish()
    {
        var bytes = file!;
        file = null;
        Try($"couldn't keep {path}", () =>
        {
            var target = $"{waiting}/{path}";
            Directory.CreateDirectory(target[..target.LastIndexOf('/')]);
            File.WriteAllBytes(target, bytes);
        });
    }

    private void PutInPlace()
    {
        var bundle = Bundle.Read(waiting);
        var installed = $"{host.AppsFolder}/{app}";
        if (host.IsSystemApp(bundle.Identifier))
        {
            problem = $"{bundle.Identifier} is one of Rhodium's own apps";
            return;
        }

        // The copy that's there may be a different app in a folder of the same name, and it's closed too.
        problem = host.CloseApp(bundle.Identifier);
        if (problem is null && Directory.Exists(installed) && IdentifierOf(installed) is { } other && other != bundle.Identifier)
            problem = host.CloseApp(other);
        if (problem is not null)
            return;

        // The old copy steps aside, and comes back if the new one can't take its place.
        var aside = $"{host.IncomingFolder}/replaced";
        Directory.CreateDirectory(host.AppsFolder);
        var isReplacing = Directory.Exists(installed);
        if (isReplacing)
            Directory.Move(installed, aside);
        try
        {
            Directory.Move(waiting, installed);
        }
        catch when (isReplacing && !Directory.Exists(installed))
        {
            Directory.Move(aside, installed);
            throw;
        }
    }

    private static string? IdentifierOf(string folder)
    {
        try
        {
            return Bundle.Read(folder).Identifier;
        }
        catch (BundleException)
        {
            return null;
        }
    }

    // Keeps the first problem, which is the one that explains the rest.
    private void Try(string what, Action action)
    {
        try
        {
            action();
        }
        catch (BundleException exception)
        {
            problem ??= exception.Message;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            problem ??= $"{app} {what}: {exception.Message}";
        }
    }
}
