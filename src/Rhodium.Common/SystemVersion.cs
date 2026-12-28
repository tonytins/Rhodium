namespace Rhodium;

/// <summary>Which build of Rhodium this is, so a boot, a panic, or a bug report can say.</summary>
/// <param name="Number">The version, such as <c>0.1.4</c>.</param>
/// <param name="Commit">The commit it was built from, or empty when that isn't known.</param>
/// <param name="IsModified">Whether it was built with changes that weren't committed, which the commit can't show.</param>
public sealed record SystemVersion(string Number, string Commit, bool IsModified)
{
    /// <summary>The system's name.</summary>
    public const string Name = "Rhodium";

    /// <summary>The name and version as shown, such as <c>Rhodium 0.1.4 (43df49c, modified)</c>.</summary>
    public override string ToString()
    {
        var details = (Commit.Length > 0, IsModified) switch
        {
            (true, true) => $" ({Commit}, modified)",
            (true, false) => $" ({Commit})",
            (false, true) => " (modified)",
            (false, false) => "",
        };
        return $"{Name} {Number}{details}";
    }
}
