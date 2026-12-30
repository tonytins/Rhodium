using Cosmos.Executable.Lua;
using Rhodium.Network;
using Rhodium.Shell.Sessions;
using Rhodium.Time;

namespace Rhodium.Scripting;

/// <summary>
/// The <c>foundation</c> table: what Lua scripts can ask the kernel.
/// </summary>
/// <remarks>
/// <para>Each function returns plain values or tables, so scripts decide how to show them:</para>
/// <list type="bullet">
/// <item><description><c>foundation.version()</c>: <c>{ name, version, commit, modified, cosmos,
/// processor, display }</c>, where <c>commit</c> and <c>processor</c> are <c>nil</c> when they aren't known, and <c>display</c> is all of it as shown.</description></item>
/// <item><description><c>foundation.uptime()</c>: whole seconds since the CPU started counting, or <c>nil</c>.</description></item>
/// <item><description><c>foundation.memory()</c>: <c>{ free, total }</c> in bytes, or <c>nil</c>.</description></item>
/// <item><description><c>foundation.net()</c>: <c>nil</c> without a network adapter, otherwise
/// <c>{ device, mac, link_up, ready, address, subnet, gateway }</c>, where the last three are <c>nil</c> until
/// IPv4 is configured.</description></item>
/// <item><description><c>foundation.time()</c>: the clock, <c>{ set, offset, zone }</c>, and when the hardware clock is
/// set, also <c>text</c>, such as <c>Tue 3:45 PM</c>, <c>year</c>, <c>month</c>, <c>day</c>, <c>hour</c>, <c>minute</c>,
/// <c>second</c>, <c>weekday</c>, and <c>utc</c>; <c>nil</c> without a clock. <c>foundation.setUtcOffset(offset)</c>
/// takes an offset such as <c>"-05:00"</c> and saves it, returning <c>true</c>, with why it wasn't
/// saved if it wasn't, or <c>nil</c> and why.</description></item>
/// <item><description><c>foundation.processes()</c>: the running apps, <c>{ id, name, identifier, state, seconds, kept }</c>
/// each, or <c>nil</c>; and <c>foundation.kill(target)</c>, which ends one by ID, name, or identifier, returning
/// <c>true</c> and whether it's kept, so starts again, or <c>nil</c> and why.</description></item>
/// </list>
/// <para>An exception from <see cref="ISystemInfo"/> becomes a Lua error, which <c>pcall</c> can catch, so a
/// failing device can't stop the system.</para>
/// </remarks>
public static class FoundationLibrary
{
    /// <summary>The global name scripts use.</summary>
    public const string GlobalName = "foundation";

    /// <summary>
    /// Adds the <c>foundation</c> table to <paramref name="state"/>'s globals.
    /// </summary>
    /// <remarks>
    /// Every function is in the table, so a script can see what exists. One outside <paramref name="scopes"/> raises
    /// a Lua error that names the <c>-- Needs:</c> line the script is missing.
    /// </remarks>
    /// <param name="scopes">What the code may reach besides <c>foundation.version()</c>.</param>
    public static void Open(ILuaState state, ISystemInfo system, ScriptScopes scopes = ScriptScopes.All)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(system);

        state.L_NewLib(
        [
            new("version", lua => PushVersion(lua, system)),
            Gated("uptime", ScriptScopes.System, scopes, lua => PushUptime(lua, system)),
            Gated("memory", ScriptScopes.System, scopes, lua => PushMemory(lua, system)),
            Gated("net", ScriptScopes.Network, scopes, lua => PushNetwork(lua, system)),
            Gated("resolve", ScriptScopes.Network, scopes, lua => Resolve(lua, system.NetworkTools)),
            Gated("ping", ScriptScopes.Network, scopes, lua => Ping(lua, system.NetworkTools)),
            Gated("time", ScriptScopes.System, scopes, lua => PushTime(lua, system.WallClock)),
            Gated("setUtcOffset", ScriptScopes.System, scopes, lua => SetUtcOffset(lua, system.WallClock)),
            Gated("processes", ScriptScopes.System, scopes, lua => PushProcesses(lua, system.Processes)),
            Gated("kill", ScriptScopes.System, scopes, lua => Kill(lua, system.Processes)),

            // Replaced by ShellLibrary where the code has a lasting owner; elsewhere they explain why they can't work.
            Gated("command", ScriptScopes.Shell, scopes, lua => NotOwned(lua, "command")),
            Gated("shell", ScriptScopes.Shell, scopes, lua => NotOwned(lua, "shell")),
        ]);

        // An app's own text; CstLibrary replaces this for apps.
        CstLibrary.OpenNotApp(state);
        state.SetGlobal(GlobalName);
    }

    /// <summary>
    /// <c>foundation.processes()</c>: the running apps, oldest first, each <c>{ id, name, identifier, state, seconds,
    /// kept }</c>, where <c>state</c> is <c>"starting"</c> or <c>"running"</c>, <c>seconds</c> is how long it has run,
    /// and <c>kept</c> whether Rhodium starts it again when it ends; or <c>nil</c> on a system without apps.
    /// </summary>
    private static int PushProcesses(ILuaState lua, Processes.Supervisor? supervisor)
    {
        if (supervisor is null)
        {
            lua.PushNil();
            return 1;
        }

        var now = supervisor.Now;
        lua.NewTable();
        var index = 0;
        foreach (var process in supervisor.Processes)
        {
            lua.NewTable();
            SetInteger(lua, "id", (ulong)process.Id);
            SetString(lua, "name", process.Name);
            SetString(lua, "identifier", process.Bundle.Identifier);
            SetString(lua, "state", process.State == Processes.ProcessState.Starting ? "starting" : "running");
            SetInteger(lua, "seconds", (ulong)Math.Max(0, (now - process.Started).TotalSeconds));
            SetBoolean(lua, "kept", process.Policy == Processes.RestartPolicy.Always);
            lua.RawSetI(-2, ++index);
        }

        return 1;
    }

    /// <summary>
    /// <c>foundation.kill(target)</c>: ends a running app's process, named by its ID, its name, or its identifier,
    /// ignoring case. Returns <see langword="true"/>, and whether it'll start again, being kept; or <c>nil</c> and
    /// why, such as when it's the code calling: a process can't end from inside itself.
    /// </summary>
    private static int Kill(ILuaState lua, Processes.Supervisor? supervisor)
    {
        var target = lua.Type(1) == LuaType.LUA_TNUMBER ? lua.ToNumber(1).ToString(System.Globalization.CultureInfo.InvariantCulture)
            : LuaText.Decode(lua.L_CheckString(1));
        if (supervisor is null)
            return Refuse(lua, "this system has no apps to end");

        Processes.AppProcess? found = null;
        if (int.TryParse(target, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id))
        {
            found = supervisor.Find(id);
        }
        else
        {
            foreach (var process in supervisor.Processes)
            {
                if (process.Name.Equals(target, StringComparison.OrdinalIgnoreCase)
                    || process.Bundle.Identifier.Equals(target, StringComparison.OrdinalIgnoreCase))
                {
                    found = process;
                    break;
                }
            }
        }

        if (found is null)
            return Refuse(lua, $"there's no running app {target}");
        if (found.IsBusy)
            return Refuse(lua, $"{found.Name} is running the code asking, and can't end from inside itself");

        supervisor.End(found, Processes.EndingKind.Killed, $"{found.Name} was killed.");
        lua.PushBoolean(true);
        lua.PushBoolean(found.Policy == Processes.RestartPolicy.Always);
        return 2;
    }

    /// <summary>
    /// The error for <c>foundation.command</c> or <c>foundation.shell</c> in code that ends when it finishes, such as a
    /// script command.
    /// </summary>
    public static string NotOwnedMessage(string function) =>
        $"foundation.{function} only works in init.lua and at the lua prompt, which last beyond a single run";

    private static int NotOwned(ILuaState lua, string function)
    {
        lua.PushString(LuaText.Encode(NotOwnedMessage(function)));
        return lua.Error();
    }

    /// <summary>The error a script gets for calling <paramref name="function"/> without declaring its scope.</summary>
    public static string UndeclaredMessage(string function, ScriptScopes scope) =>
        $"foundation.{function} needs the {ScriptScopeNames.Name(scope)} scope: add it to a script's -- Needs: line, or an app's needs in Info.xml";

    /// <summary>
    /// Pushes the <c>foundation</c> table, making it first where there isn't one, for the libraries that add to it.
    /// </summary>
    public static void PushTable(ILuaState state)
    {
        if (state.GetGlobal(GlobalName) == LuaType.LUA_TTABLE)
            return;

        state.Pop(1);
        state.NewTable();
        state.PushValue(-1);
        state.SetGlobal(GlobalName);
    }

    private static NameFuncPair Gated(
        string name, ScriptScopes scope, ScriptScopes granted, CSharpFunctionDelegate function) =>
        (granted & scope) != 0
            ? new(name, function)
            : new(name, lua =>
            {
                // Pushed rather than passed to L_Error, which would treat the message as a format string.
                lua.PushString(LuaText.Encode(UndeclaredMessage(name, scope)));
                return lua.Error();
            });

    private static int PushVersion(ILuaState lua, ISystemInfo system)
    {
        lua.NewTable();
        SetString(lua, "name", SystemVersion.Name);
        SetString(lua, "version", system.Version.Number);
        SetString(lua, "commit", system.Version.Commit.Length > 0 ? system.Version.Commit : null);
        SetBoolean(lua, "modified", system.Version.IsModified);
        SetString(lua, "cosmos", system.CosmosVersion);
        SetString(lua, "processor", system.Processor);
        SetString(lua, "display", system.Version.ToString());
        return 1;
    }

    private static int PushUptime(ILuaState lua, ISystemInfo system)
    {
        if (system.Uptime is { } uptime && uptime >= TimeSpan.Zero)
            lua.PushInteger((long)uptime.TotalSeconds);
        else
            lua.PushNil();

        return 1;
    }

    private static int PushMemory(ILuaState lua, ISystemInfo system)
    {
        if (system.Memory is not { } memory || memory.FreeBytes > memory.TotalBytes)
        {
            lua.PushNil();
            return 1;
        }

        lua.NewTable();
        SetInteger(lua, "free", memory.FreeBytes);
        SetInteger(lua, "total", memory.TotalBytes);
        return 1;
    }

    /// <summary>
    /// <c>foundation.time()</c>: the offset always, and the time with it when the hardware clock is set, so a script can
    /// tell "not set" from a time; <c>nil</c> without a clock.
    /// </summary>
    private static int PushTime(ILuaState lua, WallClock? clock)
    {
        if (clock is null)
        {
            lua.PushNil();
            return 1;
        }

        var offset = clock.UtcOffset;
        lua.NewTable();
        SetString(lua, "offset", WallClock.FormatOffset(offset));
        SetString(lua, "zone", WallClock.FormatZone(offset));
        if (clock.UtcNow is not { } utc)
        {
            SetBoolean(lua, "set", false);
            return 1;
        }

        var now = utc + offset;
        SetBoolean(lua, "set", true);
        SetString(lua, "text", WallClock.FormatShort(now));
        SetString(lua, "weekday", WallClock.DayName(now));
        SetInteger(lua, "year", (ulong)now.Year);
        SetInteger(lua, "month", (ulong)now.Month);
        SetInteger(lua, "day", (ulong)now.Day);
        SetInteger(lua, "hour", (ulong)now.Hour);
        SetInteger(lua, "minute", (ulong)now.Minute);
        SetInteger(lua, "second", (ulong)now.Second);
        SetString(lua, "utc", string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{utc.Year:0000}-{utc.Month:00}-{utc.Day:00}T{utc.Hour:00}:{utc.Minute:00}:{utc.Second:00}Z"));
        return 1;
    }

    /// <summary>
    /// <c>foundation.setUtcOffset(offset)</c>: sets the clock's offset, written like <c>"-05:00"</c>, <c>"+5:30"</c>, or
    /// <c>"UTC"</c>, and saves it. Returns <see langword="true"/>, with why it couldn't be saved when that failed, or
    /// <c>nil</c> and why.
    /// </summary>
    private static int SetUtcOffset(ILuaState lua, WallClock? clock)
    {
        var written = LuaText.Decode(lua.L_CheckString(1));
        if (!WallClock.TryParseOffset(written, out var offset, out var problem))
            return Refuse(lua, problem!);
        if (clock is null)
            return Refuse(lua, "this system has no clock to set");

        lua.PushBoolean(true);
        if (clock.SetUtcOffset(offset) is not { } unsaved)
            return 1;

        lua.PushString(LuaText.Encode(unsaved));
        return 2;
    }

    private static int Refuse(ILuaState lua, string reason)
    {
        lua.PushNil();
        lua.PushString(LuaText.Encode(reason));
        return 2;
    }

    private static int PushNetwork(ILuaState lua, ISystemInfo system)
    {
        if (system.Network is not { } network)
        {
            lua.PushNil();
            return 1;
        }

        lua.NewTable();
        SetString(lua, "device", network.Device);
        SetString(lua, "mac", network.MacAddress);
        SetBoolean(lua, "link_up", network.LinkUp);
        SetBoolean(lua, "ready", network.Ready);
        SetString(lua, "address", network.Address);
        SetString(lua, "subnet", network.SubnetMask);
        SetString(lua, "gateway", network.Gateway);
        SetString(lua, "dns", network.DnsServer);
        return 1;
    }

    // How long resolving and pinging wait by default, and the range a script may ask for, in seconds.
    private const int ResolveSeconds = 3;
    private const int PingSeconds = 2;
    private const int LongestWait = 10;

    /// <summary>
    /// <c>foundation.resolve(name, seconds)</c>: the address a host name has, as text, or <c>nil</c> and why. An address
    /// passes through. It waits up to <paramref name="lua"/>'s second argument, from 1 to 10 seconds, or 3.
    /// </summary>
    private static int Resolve(ILuaState lua, INetworkTools? tools)
    {
        var name = LuaText.Decode(lua.L_CheckString(1));
        if (HostNames.Problem(name) is { } problem)
            return Refuse(lua, problem);
        if (Wait(lua, ResolveSeconds) is not { } timeout)
            return Refuse(lua, $"a wait is a whole number of seconds from 1 to {LongestWait}");
        if (tools is null)
            return Refuse(lua, "there's no network adapter");

        var result = OnNetwork(() => tools.Resolve(name, timeout));
        if (result.Address is not { } address)
            return Refuse(lua, result.Problem ?? $"no answer for {name}");

        lua.PushString(LuaText.Encode(address));
        return 1;
    }

    /// <summary>
    /// <c>foundation.ping(address, seconds)</c>: how many milliseconds one echo request to an IPv4 address took to be
    /// answered, or <c>nil</c> and why. It waits up to the second argument, from 1 to 10 seconds, or 2.
    /// </summary>
    private static int Ping(ILuaState lua, INetworkTools? tools)
    {
        var address = LuaText.Decode(lua.L_CheckString(1));
        if (HostNames.Problem(address) is { } problem)
            return Refuse(lua, problem);
        if (Wait(lua, PingSeconds) is not { } timeout)
            return Refuse(lua, $"a wait is a whole number of seconds from 1 to {LongestWait}");
        if (tools is null)
            return Refuse(lua, "there's no network adapter");

        var result = OnNetwork(() => tools.Ping(address, timeout));
        if (result.Time is not { } time)
            return Refuse(lua, result.Problem ?? $"no reply from {address}");

        lua.PushInteger((long)time.TotalMilliseconds);
        return 1;
    }

    private static readonly Lock network = new();

    // The desktop carries on while a command waits for an answer. Two waits at once would take each other's.
    private static T OnNetwork<T>(Func<T> wait)
    {
        return CommandThread.Current is { } thread ? thread.Apart(OneAtATime) : OneAtATime();

        T OneAtATime()
        {
            lock (network)
                return wait();
        }
    }

    // The wait a script gave as its second argument, or the default; null when it's out of range or not whole.
    private static TimeSpan? Wait(ILuaState lua, int seconds)
    {
        if (lua.IsNoneOrNil(2))
            return TimeSpan.FromSeconds(seconds);

        var given = lua.L_CheckNumber(2);
        return given >= 1 && given <= LongestWait && given == Math.Floor(given) ? TimeSpan.FromSeconds(given) : null;
    }

    // Each helper sets one field on the table at the top of the stack. A null string leaves the field nil.

    private static void SetString(ILuaState lua, string key, string? value)
    {
        if (value is null)
            return;

        // Lua strings are bytes; LuaText turns the text into UTF-8 the way the interpreter expects.
        lua.PushString(LuaText.Encode(value));
        lua.SetField(-2, key);
    }

    private static void SetInteger(ILuaState lua, string key, ulong value)
    {
        // Lua integers are signed 64-bit; a larger value (no real memory size) becomes a float rather than wrapping.
        if (value <= long.MaxValue)
            lua.PushInteger((long)value);
        else
            lua.PushNumber(value);

        lua.SetField(-2, key);
    }

    private static void SetBoolean(ILuaState lua, string key, bool value)
    {
        lua.PushBoolean(value);
        lua.SetField(-2, key);
    }
}
