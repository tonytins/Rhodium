using Cosmos.Kernel.System.Network;
using Rhodium.Scripting;

namespace Rhodium.Kernel.Network;

/// <summary>Resolves names and pings, for scripts, with Cosmos' clients.</summary>
/// <remarks>
/// A failure comes back as a reason, whatever Cosmos throws. Both clients check for an answer every 10 ms until the
/// timeout, so a quick reply reads as 0 or 10 ms. Before either sends anything, Cosmos may take several seconds of its own
/// to find a machine on the local network that isn't there.
/// </remarks>
internal sealed class NetworkTools : INetworkTools
{
    private ushort sequence;

    public ResolveResult Resolve(string name, TimeSpan timeout)
    {
        try
        {
            if (Address.Parse(name) is { } literal)
                return new ResolveResult(literal.ToString(), null);
            if (DnsConfig.Nameservers.Count == 0)
                return new ResolveResult(null, "there's no DNS server");

            using DnsClient client = new();
            client.Connect(DnsConfig.Nameservers[0]);
            client.SendQuery(name.TrimEnd('.'));
            return client.Receive(Milliseconds(timeout)) is { } address
                ? new ResolveResult(address.ToString(), null)
                : new ResolveResult(null, $"no address for {name} within {timeout.TotalSeconds:0} s");
        }
        catch (Exception exception)
        {
            return new ResolveResult(null, $"couldn't look up {name}: {exception.Message}");
        }
    }

    public PingResult Ping(string address, TimeSpan timeout)
    {
        try
        {
            if (Address.Parse(address) is not { } target)
                return new PingResult(null, $"\"{address}\" isn't an address");
            if (!target.IsIpv4)
                return new PingResult(null, "ping only reaches IPv4 addresses");

            using IcmpClient client = new();
            client.Connect(target);
            client.SendEcho(id: 1, sequence: ++sequence);
            EndPoint source = new(target, 0);
            var elapsed = client.Receive(ref source, Milliseconds(timeout));
            return elapsed < 0
                ? new PingResult(null, $"no reply within {timeout.TotalSeconds:0} s")
                : new PingResult(TimeSpan.FromMilliseconds(elapsed), null);
        }
        catch (Exception exception)
        {
            return new PingResult(null, exception.Message);
        }
    }

    // Kept within what a script may ask for, so the cast is safe whoever calls.
    private static int Milliseconds(TimeSpan timeout) => (int)Math.Clamp(timeout.TotalMilliseconds, 10, 10_000);
}
