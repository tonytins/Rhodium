using System.Security.Cryptography;
using System.Text;
using Rhodium.Cryptography;
using Rhodium.Vdb;

namespace Rhodium.Roundhouse.Running;

/// <summary>
/// This computer's key pair, and the key of each Rhodium it has paired with. They're the files <c>vdb</c> has, so a computer that's paired in
/// one is paired in both.
/// </summary>
public sealed class RhodiumKeys(string folder)
{
    /// <summary><c>vdb</c> in the configuration folder: <c>%APPDATA%</c> on Windows, and <c>$XDG_CONFIG_HOME</c> or <c>~/.config</c> elsewhere.</summary>
    public static string DefaultFolder
    {
        get
        {
            if (OperatingSystem.IsWindows())
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "vdb");
            var named = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            return Path.Combine(string.IsNullOrEmpty(named) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config") : named, "vdb");
        }
    }

    private string KeyFile => Path.Combine(folder, "key");

    private string PairedFile => Path.Combine(folder, "paired");

    /// <summary>This computer's own pair, which is made the first time.</summary>
    /// <exception cref="RhodiumException">It can't be read, or couldn't be kept.</exception>
    public VdbKeyPair Own()
    {
        if (Read(KeyFile) is { } text)
            return PairFrom(text);
        var made = new byte[X25519.KeySize];
        RandomNumberGenerator.Fill(made);
        Write(KeyFile, Hex.Encode(made) + "\n", replace: false);
        CryptographicOperations.ZeroMemory(made);

        // vdb may have made one at the same moment, and there can only be one.
        return PairFrom(Read(KeyFile) ?? "");
    }

    /// <summary>The key of the Rhodium that was paired with at an address, or <see langword="null"/>.</summary>
    public string? Paired(string address) => PairedLines().LastOrDefault(line => line.Address == address).Key;

    /// <summary>Keeps the key of the Rhodium at an address, in place of the one before.</summary>
    public void Pair(string address, string key) =>
        Write(PairedFile, string.Concat(PairedLines().Where(line => line.Address != address).Append((address, key)).Select(line => $"{line.Item1} {line.Item2}\n")), replace: true);

    // It isn't replaced when it's damaged, since whatever trusts the old one would have to be paired again.
    private VdbKeyPair PairFrom(string text)
    {
        text = text.Trim();
        if (!Hex.IsLowercase(text, VdbKeyPair.TextLength))
            throw new RhodiumException(RhodiumFault.Here, Words.With("keyDamaged", KeyFile));
        var key = new byte[X25519.KeySize];
        Hex.Decode(text, key);
        VdbKeyPair pair = new(key);
        CryptographicOperations.ZeroMemory(key);
        return pair;
    }

    private IEnumerable<(string Address, string Key)> PairedLines() =>
        (Read(PairedFile) ?? "").Split('\n').Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Where(words => words.Length == 2)
            .Select(words => (words[0], words[1].TrimEnd('\r'))).ToList();

    private static string? Read(string file)
    {
        try
        {
            return File.Exists(file) ? File.ReadAllText(file) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new RhodiumException(RhodiumFault.Here, Words.With("keysNotRead", file, exception.Message.TrimEnd('.')), exception);
        }
    }

    // Made with nobody else able to read it, then moved into place, so there's never half a file or a moment when it's open to others.
    private void Write(string file, string text, bool replace)
    {
        var beside = Path.Combine(folder, $".{Path.GetFileName(file)}.{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(folder);
            FileStreamOptions options = new() { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (FileStream stream = new(beside, options))
                stream.Write(Encoding.UTF8.GetBytes(text));
            if (replace || !File.Exists(file))
                File.Move(beside, file, replace);
        }
        catch (IOException) when (!replace && File.Exists(file))
        {
            // Someone else's got there first.
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new RhodiumException(RhodiumFault.Here, Words.With("keysNotKept", file, exception.Message.TrimEnd('.')), exception);
        }
        finally
        {
            if (File.Exists(beside))
                File.Delete(beside);
        }
    }
}
