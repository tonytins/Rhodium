using System.Globalization;
using System.Text;
using Rhodium.Cryptography;
using Rhodium.Vdb;

namespace Rhodium.Tests.Vdb;

/// <summary>
/// Plays back the conversations in docs/vdb/conversations, which vdb's own tests play from the other side. The keys and
/// numbers in them are fixed, so every byte has to match.
/// </summary>
/// <remarks>Set RHODIUM_RECORD to a repository's root to write them again, after a deliberate change to the protocol.</remarks>
public sealed class ConversationTests : IDisposable
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "conversations");

    private readonly string root = Path.Combine(Path.GetTempPath(), $"rhodium-talk-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    public static TheoryData<string> Names => ["pair", "install", "use"];

    [Theory]
    [MemberData(nameof(Names))]
    public void RhodiumSaysWhatWasRecorded(string name)
    {
        if (Environment.GetEnvironmentVariable("RHODIUM_RECORD") is { Length: > 0 } repository)
        {
            File.WriteAllText($"{repository}/docs/vdb/conversations/{name}.txt", Record(name));
            return;
        }

        var lines = File.ReadAllLines(Path.Combine(Folder, $"{name}.txt"));
        var facts = lines.Where(line => line.StartsWith('=')).Select(line => line[2..].Split(' ')).ToDictionary(words => words[0], words => words[1]);
        var (access, session, host) = Begin(facts, isTrusted: name != "pair");

        foreach (var line in lines)
        {
            if (line.Length == 0 || line[0] is '#' or '=')
                continue;
            var said = line[3..];
            if (name == "use")
                host.Answers = AnswerInUse;
            switch (line[..2])
            {
                case "> ":
                    session.Receive(Encoding.UTF8.GetBytes(line[2..] + "\n"), default);
                    break;
                case "< ":
                    Assert.True(session.TryTakeOutgoing(out var plain));
                    Assert.Equal(line[2..] + "\n", Encoding.UTF8.GetString(plain));
                    break;
                case ">>":
                    session.Receive(Bytes(said[..said.IndexOf(' ')]), default);
                    break;
                case "<<":
                    Assert.True(session.TryTakeOutgoing(out var bytes), line);
                    Assert.Equal(said[..said.IndexOf(' ')], Hex.Encode(bytes));
                    break;
                case "! " when line == "! trust":
                    Assert.Equal(facts["code"], access.Pairing!.Code.Replace(" ", "", StringComparison.Ordinal));
                    access.Pairing.Choose(true);
                    session.Tick(default);
                    break;
                case "! " when line.StartsWith("! from ", StringComparison.Ordinal):
                    var from = line.Split(' ', 4);
                    session.Print(from[3], from[2]);
                    break;
                case "! ":
                    session.Print(line["! print ".Length..]);
                    break;
                default:
                    Assert.Fail($"{name} has a line that isn't one: {line}");
                    break;
            }
        }

        Assert.False(session.TryTakeOutgoing(out _));
        if (name == "install")
        {
            Assert.Equal(["Dice.app"], host.Launched);
            Assert.Equal("print(\"six\")\n", File.ReadAllText($"{host.AppsFolder}/Dice.app/Contents/Lua/main.lua"));
        }
    }

    // The desktop's side of the last conversation. The windows take more than one message, which is what it's there to show.
    private static VdbAnswer AnswerInUse(string command, string argument, string text) => (command, argument, text) switch
    {
        ("windows", "", "") => VdbAnswer.With(string.Concat(Enumerable.Range(1, 900).Select(number => $"window {number} \"Café {number}\"\n"))),
        ("fill", "1 who", "Ada\nLovelace") => VdbAnswer.Done,
        _ => VdbAnswer.Refused("there's nothing called \"whom\" in Dice"),
    };

    private (VdbAccess, VdbSession, TestHost) Begin(Dictionary<string, string> facts, bool isTrusted)
    {
        Directory.CreateDirectory(root);
        Queue<string> random = new([facts["rhodium"], facts["rhodium-once"], .. facts.TryGetValue("rhodium-number", out var number) ? [number] : (string[])[]]);

        // Rhodium's own keys are made first, as they would be by an earlier connection.
        VdbAccess access = new(bytes => Hex.Decode(random.Dequeue(), bytes));
        access.TurnOn();
        _ = access.Own;
        if (isTrusted)
            access.Trust(new VdbKeyPair(Bytes(facts["computer"])).Public);
        TestHost host = new(root);
        return (access, new VdbSession(access, host, default), host);
    }

    private string Record(string name)
    {
        TestRandom random = new(name.Length);
        string Next()
        {
            var bytes = new byte[32];
            random.Fill(bytes);
            return Hex.Encode(bytes);
        }

        Dictionary<string, string> facts = new() { ["computer"] = Next(), ["computer-once"] = Next(), ["rhodium"] = Next(), ["rhodium-once"] = Next() };
        var isPairing = name == "pair";
        if (isPairing)
            (facts["computer-number"], facts["rhodium-number"]) = (Next(), Next());
        var (access, session, host) = Begin(facts, !isPairing);
        host.Answers = name == "use" ? AnswerInUse : null;
        TestComputer computer = new(new VdbKeyPair(Bytes(facts["computer"])), new VdbKeyPair(Bytes(facts["computer-once"])));
        StringBuilder talk = new();

        void Plain(byte[] line)
        {
            talk.Append("> ").Append(Encoding.UTF8.GetString(line));
            session.Receive(line, default);
            Assert.True(session.TryTakeOutgoing(out var answer));
            talk.Append("< ").Append(Encoding.UTF8.GetString(answer));
            computer.Take(answer);
        }

        void Answers()
        {
            session.Tick(default);
            while (session.TryTakeOutgoing(out var bytes))
            {
                computer.Take(bytes);
                talk.Append(CultureInfo.InvariantCulture, $"<< {Hex.Encode(bytes)} {computer.Heard.Last().Replace("\n", "\\n", StringComparison.Ordinal)}\n");
            }
        }

        void Say(string text)
        {
            var bytes = computer.Seal(text);
            talk.Append(CultureInfo.InvariantCulture, $">> {Hex.Encode(bytes)} {text.Replace("\n", "\\n", StringComparison.Ordinal)}\n");
            session.Receive(bytes, default);
            Answers();
        }

        Plain(computer.Hello(isPairing ? "pair" : "connect"));
        if (isPairing)
        {
            Plain(computer.Line($"number {facts["computer-number"]}"));
            computer.OpenChannel(facts["computer-number"]);
            facts["code"] = computer.Code!;
            Say("agree");
            talk.Append("! trust\n");
            access.Pairing!.Choose(true);
            Answers();
        }
        else if (name == "use")
        {
            computer.OpenChannel();
            Answers();
            Say("listen");
            Say("windows");
            Say("next");
            talk.Append("! from dev.example.dice six\n");
            session.Print("six", "dev.example.dice");
            talk.Append("! print Dice closed\n");
            session.Print("Dice closed");
            Say("next");
            Say("fill 1 who\nAda\nLovelace");
            Say("fill 1 whom\nAda");
        }
        else
        {
            const string Info = "<App version=\"1\"><Info identifier=\"dev.example.dice\" name=\"Dice\"/></App>\n";
            const string Main = "print(\"six\")\n";
            computer.OpenChannel();
            Answers();
            Say("log");
            Say("install Dice.app");
            Say($"file {Info.Length} Contents/Info.xml");
            Say($"data\n{Info}");
            Say($"file {Main.Length} Contents/Lua/main.lua");
            Say($"data\n{Main}");
            Say("commit");
            Say("launch Dice.app");
            talk.Append("! print six\n");
            session.Print("six");
            Answers();
            Say("launch Cards");
        }

        Say("bye");
        var heading = name switch
        {
            "pair" => "# A computer pairs with Rhodium. Someone compares the codes, and agrees on both sides.",
            "install" => "# A computer that's trusted sends Dice, opens it, and hears what it prints.",
            _ => "# A computer that's trusted reads which windows are open, a part at a time, hears which app prints, and types in one.",
        };
        return $"{heading}\n# protocol.md, beside this folder, says how to read it. The keys are for this recording alone.\n\n"
            + string.Concat(facts.Select(fact => $"= {fact.Key} {fact.Value}\n")) + "\n" + talk;
    }

    private static byte[] Bytes(string text)
    {
        var bytes = new byte[text.Length / 2];
        Hex.Decode(text, bytes);
        return bytes;
    }
}
