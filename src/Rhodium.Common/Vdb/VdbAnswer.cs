using System.Text;

namespace Rhodium.Vdb;

/// <summary>What came of something a trusted computer asked for: it was done, it was refused, or here's what it asked for.</summary>
/// <param name="Problem">Why it was refused, or <see langword="null"/>.</param>
/// <param name="Body">What it asked for, or <see langword="null"/> when there's nothing to give.</param>
public sealed record VdbAnswer(string? Problem = null, byte[]? Body = null)
{
    /// <summary>It was done, and there's nothing more to say.</summary>
    public static VdbAnswer Done { get; } = new();

    public static VdbAnswer Refused(string problem) => new(problem);

    public static VdbAnswer With(byte[] body) => new(Body: body);

    public static VdbAnswer With(string text) => new(Body: Encoding.UTF8.GetBytes(text));
}
