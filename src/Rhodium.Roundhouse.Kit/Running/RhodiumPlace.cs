using Rhodium.Vdb;

namespace Rhodium.Roundhouse.Running;

/// <summary>Where Rhodium is, and where the keys for it are kept.</summary>
public sealed record RhodiumPlace(string Host, int Port, RhodiumKeys Keys)
{
    /// <summary>The one in QEMU on this computer, with the keys <c>vdb</c> uses.</summary>
    public static RhodiumPlace OnThisComputer { get; } = new("127.0.0.1", VdbProtocol.Port, new RhodiumKeys(RhodiumKeys.DefaultFolder));

    /// <summary>What it's kept under, which is what <c>vdb</c> calls it too.</summary>
    internal string Address => $"{Host.ToLowerInvariant()}:{Port}";
}
