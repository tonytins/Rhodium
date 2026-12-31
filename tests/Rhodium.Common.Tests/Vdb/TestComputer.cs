using System.Buffers.Binary;
using System.Text;
using Rhodium.Cryptography;
using Rhodium.Vdb;

namespace Rhodium.Tests.Vdb;

/// <summary>The computer's side of a connection, as the Swift tool does it, for the tests to hold against Rhodium's.</summary>
internal sealed class TestComputer(VdbKeyPair own, VdbKeyPair once)
{
    private readonly StringBuilder transcript = new();
    private readonly List<byte> arrived = [];
    private VdbChannel? channel;

    public VdbKeyPair Own { get; } = own;

    /// <summary>Everything Rhodium has said, opened when it was sealed.</summary>
    public List<string> Heard { get; } = [];

    /// <summary>The code it would show.</summary>
    public string? Code { get; private set; }

    /// <summary>Rhodium's own public key, as it heard it.</summary>
    public string? RhodiumKey { get; private set; }

    /// <summary>Whether something arrived that it couldn't open.</summary>
    public bool WasCheated { get; private set; }

    public static TestComputer Make(int seed) => new(VdbKeyPair.Make(new TestRandom(seed).Fill), VdbKeyPair.Make(new TestRandom(seed + 1000).Fill));

    public byte[] Hello(string how) => Line($"hello vdb/2 {how} {Own.Public} {once.Public}");

    public byte[] Line(string text)
    {
        transcript.Append(text).Append('\n');
        return Encoding.UTF8.GetBytes(text + "\n");
    }

    public byte[] Seal(string text) => channel!.Seal(Encoding.UTF8.GetBytes(text));

    public byte[] SealData(ReadOnlySpan<byte> bytes) => channel!.Seal([.. "data\n"u8, .. bytes]);

    /// <summary>Takes what Rhodium sent. The hello, and the number when pairing, are answered by whoever calls.</summary>
    public void Take(byte[] bytes)
    {
        arrived.AddRange(bytes);
        if (channel is null)
        {
            var end = arrived.IndexOf((byte)'\n');
            var line = Encoding.UTF8.GetString(arrived.ToArray(), 0, end);
            arrived.RemoveRange(0, end + 1);
            transcript.Append(line).Append('\n');
            Heard.Add(line);
            return;
        }

        while (arrived.Count >= 2)
        {
            var length = BinaryPrimitives.ReadUInt16LittleEndian(arrived.ToArray());
            if (arrived.Count < 2 + length)
                return;
            var opened = new byte[VdbProtocol.MostMessage];
            var count = channel.Open(arrived.ToArray().AsSpan(2, length), opened);
            arrived.RemoveRange(0, 2 + length);
            if (count is null)
            {
                WasCheated = true;
                return;
            }

            Heard.Add(Encoding.UTF8.GetString(opened, 0, count.Value));
        }
    }

    /// <summary>Makes the keys, once everything before them has been said.</summary>
    public void OpenChannel(string? number = null)
    {
        var hello = Heard.First(line => line.StartsWith("hello", StringComparison.Ordinal)).Split(' ');
        RhodiumKey = hello[2];
        VdbHandshake.Keys keys = new(Own.Public, once.Public, hello[2], hello[3]);
        if (number is not null)
        {
            var theirs = Heard.Last().Split(' ')[1];
            if (VdbHandshake.Commit(keys, theirs) != hello[4])
                WasCheated = true;
            Code = VdbHandshake.Code(keys, number, theirs);
        }

        var secrets = new byte[96];
        Assert.True(once.TryAgree(keys.RhodiumOnce, secrets.AsSpan(0, 32)));
        Assert.True(Own.TryAgree(keys.RhodiumOnce, secrets.AsSpan(32, 32)));
        Assert.True(once.TryAgree(keys.Rhodium, secrets.AsSpan(64, 32)));
        channel = VdbChannel.ForComputer(secrets, Sha256.Hash(Encoding.UTF8.GetBytes(transcript.ToString())));
    }
}

/// <summary>The same bytes for the same seed, so a conversation can be played again.</summary>
internal sealed class TestRandom(int seed)
{
    private readonly Random random = new(seed);

    public void Fill(Span<byte> bytes) => random.NextBytes(bytes);
}

/// <summary>What a trusted computer can reach, in a temporary folder.</summary>
internal sealed class TestHost(string root) : IVdbHost
{
    public List<string> Launched { get; } = [];

    public List<string> Closed { get; } = [];

    public HashSet<string> SystemApps { get; } = [];

    public string? CloseProblem { get; set; }

    public string? LaunchProblem { get; set; }

    public string? Refusal { get; set; }

    public IReadOnlyList<string> Commands => ["windows", "fill"];

    /// <summary>What it's asked for, and what it answers.</summary>
    public List<(string Command, string Argument, string Text)> Asked { get; } = [];

    public VdbAnswer Answer { get; set; } = VdbAnswer.Done;

    /// <summary>What it answers instead, when that depends on what's asked.</summary>
    public Func<string, string, string, VdbAnswer>? Answers { get; set; }

    public string IncomingFolder => $"{root}/incoming";

    public string AppsFolder => $"{root}/apps";

    public bool IsSystemApp(string identifier) => SystemApps.Contains(identifier);

    public string? CloseApp(string identifier)
    {
        if (CloseProblem is null)
            Closed.Add(identifier);
        return CloseProblem;
    }

    public VdbAnswer Do(string command, string argument, string text)
    {
        Asked.Add((command, argument, text));
        return Answers?.Invoke(command, argument, text) ?? Answer;
    }

    public string? Launch(string app)
    {
        if (LaunchProblem is null)
            Launched.Add(app);
        return LaunchProblem;
    }
}

/// <summary>Rhodium and a computer, with nothing between them but this.</summary>
internal sealed class TestConnection
{
    public const string Number = "00112233445566778899aabbccddeeff00112233445566778899aabbccddeeff";

    public TestConnection(VdbAccess access, IVdbHost host, TestComputer computer, TimeSpan now = default)
    {
        (Access, Computer, Now) = (access, computer, now);
        Session = new VdbSession(access, host, now);
    }

    public VdbAccess Access { get; }

    public TestComputer Computer { get; }

    public VdbSession Session { get; }

    public TimeSpan Now { get; set; }

    public string Last => Computer.Heard.Last();

    public void Give(byte[] bytes)
    {
        for (var at = 0; at < bytes.Length && !Session.IsClosed;)
        {
            var count = Math.Min(Session.Room, bytes.Length - at);
            Session.Receive(bytes.AsSpan(at, count), Now);
            at += count;
        }

        Tick();
    }

    public void Say(string text) => Give(Computer.Seal(text));

    public void Tick()
    {
        Session.Tick(Now);
        Pass();
    }

    public void Pass()
    {
        while (Session.TryTakeOutgoing(out var bytes))
            Computer.Take(bytes);
    }

    /// <summary>Connects a computer that's trusted, up to its first command.</summary>
    public TestConnection Connect()
    {
        Session.Receive(Computer.Hello("connect"), Now);
        Assert.True(Session.TryTakeOutgoing(out var hello));
        Computer.Take(hello);
        Computer.OpenChannel();
        Pass();
        return this;
    }

    /// <summary>Pairs, up to where both sides show the code.</summary>
    public TestConnection Compare()
    {
        Give(Computer.Hello("pair"));
        Give(Computer.Line($"number {Number}"));
        Computer.OpenChannel(Number);
        return this;
    }

    public void SendApp(string app, params (string Path, byte[] Bytes)[] files)
    {
        Say($"install {app}");
        foreach (var (path, bytes) in files)
        {
            Say($"file {bytes.Length} {path}");
            foreach (var part in bytes.Chunk(VdbProtocol.MostMessage - 5))
                Give(Computer.SealData(part));
        }

        Say("commit");
    }
}
