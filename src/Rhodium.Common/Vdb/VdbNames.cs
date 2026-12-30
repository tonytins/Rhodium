using System.Globalization;
using Rhodium.Bundles;

namespace Rhodium.Vdb;

/// <summary>Checks the names and sizes that arrive over a vdb connection.</summary>
public static class VdbNames
{
    /// <summary>Why a text can't name an app's folder, such as <c>Dice.app</c>, or <see langword="null"/> when it can.</summary>
    public static string? ProblemWithApp(string app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (!app.EndsWith(Bundle.Extension, StringComparison.OrdinalIgnoreCase) || app.Length == Bundle.Extension.Length)
            return $"\"{app}\" isn't an app's folder, such as Dice.app";
        if (app.Length > VdbProtocol.MostPath)
            return $"an app's name is at most {VdbProtocol.MostPath} characters";
        return app.StartsWith('.') || app.Contains('/') || HasBadCharacter(app) ? $"\"{app}\" has a character an app's name can't have" : null;
    }

    /// <summary>
    /// Why a text can't be a path inside an app, such as <c>Contents/Lua/main.lua</c>, or <see langword="null"/> when it can.
    /// No part can be empty, <c>.</c>, or <c>..</c>, so it only ever names something inside.
    /// </summary>
    public static string? ProblemWithPath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (path.Length is 0 or > VdbProtocol.MostPath)
            return $"a path is from 1 to {VdbProtocol.MostPath} characters";
        if (HasBadCharacter(path))
            return $"\"{path}\" has a character a path can't have";
        foreach (var part in path.Split('/'))
        {
            if (part is "" or "." or "..")
                return $"\"{path}\" isn't a path inside an app";
        }

        return null;
    }

    /// <summary>Reads a file's size: digits alone, from 0 to the largest an app can be.</summary>
    public static bool TryReadSize(string text, out int size)
    {
        ArgumentNullException.ThrowIfNull(text);
        size = 0;
        if (text.Length is 0 or > 9)
            return false;
        foreach (var character in text)
        {
            if (!char.IsAsciiDigit(character))
                return false;
        }

        size = int.Parse(text, CultureInfo.InvariantCulture);
        return size <= VdbProtocol.MostBytes;
    }

    // What a file system may read as something else, and what stands in for bytes that weren't text.
    private static bool HasBadCharacter(string text)
    {
        foreach (var character in text)
        {
            if (char.IsControl(character) || character is '\\' or ':' or '*' or '?' or '"' or '<' or '>' or '|' or '\uFFFD')
                return true;
        }

        return false;
    }
}
