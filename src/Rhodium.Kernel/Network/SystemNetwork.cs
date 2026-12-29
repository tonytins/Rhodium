using Cosmos.Kernel.System.Network;
using Rhodium.Scripting;

namespace Rhodium.Kernel.Network;

/// <summary>The machine's first network adapter, which is the one Cosmos sends through.</summary>
internal static class SystemNetwork
{
    /// <summary>Asks for an address over DHCP. Each of its two answers is waited for up to 5 seconds, by Cosmos.</summary>
    /// <returns>Why there's no network, or <see langword="null"/> when there is.</returns>
    public static string? Connect()
    {
        if (NetworkManager.DeviceCount == 0)
            return "No network adapter was found.";

        using DhcpClient client = new();
        return client.SendDiscoverPacket() < 0 ? "No address came from DHCP." : null;
    }

    /// <summary>The adapter as it is now, or <see langword="null"/> without one.</summary>
    public static NetworkInfo? Describe()
    {
        // Primary is a handle that names nothing when there's no adapter, so it's only read after counting them.
        if (NetworkManager.DeviceCount == 0)
            return null;

        var config = NetworkManager.Primary.IPConfig;
        return new NetworkInfo(
            NetworkManager.Name ?? "unknown",
            NetworkManager.MacAddress?.ToString() ?? "unknown",
            NetworkManager.LinkUp,
            NetworkManager.Ready,
            config?.Address.ToString(),
            config?.SubnetMask.ToString(),
            config?.DefaultGateway.ToString(),
            DnsConfig.Nameservers.Count > 0 ? DnsConfig.Nameservers[0].ToString() : null);
    }
}
