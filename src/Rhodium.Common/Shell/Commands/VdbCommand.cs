using System.Globalization;
using Rhodium.Vdb;

namespace Rhodium.Shell.Commands;

/// <summary>Turns vdb on and off, and says which computers can connect.</summary>
/// <param name="access">Whether computers can connect, and which.</param>
/// <param name="address">This machine's address, or <see langword="null"/> when it has none.</param>
public sealed class VdbCommand(VdbAccess access, Func<string?> address) : IShellCommand
{
    public string Name => "vdb";
    public string Summary => "Let a computer install and open apps here.";
    public string Usage => "vdb [on | off | forget <computer>]";
    public int MinArguments => 0;
    public int MaxArguments => 3;

    public void Execute(ShellContext context, IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(arguments);
        var output = context.Output;
        switch (arguments.Count > 0 ? arguments[0].ToLowerInvariant() : "")
        {
            case "" when arguments.Count == 0:
                Describe(output);
                break;
            case "on" when arguments.Count == 1:
                access.TurnOn();
                Describe(output);
                break;
            case "off" when arguments.Count == 1:
                access.TurnOff();
                output.WriteLine("vdb is off.");
                break;
            case "forget" when arguments.Count > 1:
                Forget(output, string.Join(' ', arguments.Skip(1)));
                break;
            default:
                output.WriteLine($"Usage: {Usage}");
                break;
        }
    }

    private void Describe(IShellOutput output)
    {
        output.WriteLine(access.IsOn
            ? $"vdb is on. It listens at {address() ?? "no address yet"}, port {VdbProtocol.Port}, while the desktop shows."
            : access.Problem is { } problem ? $"vdb is off: {problem}" : "vdb is off.");
        foreach (var computer in access.Computers)
        {
            var isConnected = access.Connected.Contains(computer) ? ", connected" : "";
            output.WriteLine($"  {computer.Name}  {(computer.IsBuiltIn ? "trusted by this build" : "paired")}{isConnected}");
        }
    }

    // Its number is enough, since they're all called Computer.
    private void Forget(IShellOutput output, string name)
    {
        var number = int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? $"Computer {value}" : name;
        if (access.Computers.FirstOrDefault(computer => computer.Name.Equals(number, StringComparison.OrdinalIgnoreCase)) is not { } found)
        {
            output.WriteWarning($"vdb: there's no {number}.");
            return;
        }

        access.Forget(found);
        output.WriteLine($"{found.Name} isn't trusted now.");
    }
}
