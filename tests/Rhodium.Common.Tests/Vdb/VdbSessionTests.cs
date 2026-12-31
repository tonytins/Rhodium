using System.Text;
using Rhodium.Vdb;

namespace Rhodium.Tests.Vdb;

/// <summary>Whole conversations with Rhodium's side of vdb, and everything that can go wrong with the bytes on the way.</summary>
public sealed class VdbSessionTests : IDisposable
{
    private static readonly byte[] Info = "<App version=\"1\"><Info identifier=\"dev.example.dice\" name=\"Dice\"/></App>"u8.ToArray();

    private readonly string root = Path.Combine(Path.GetTempPath(), $"rhodium-vdb-{Guid.NewGuid():N}");
    private readonly VdbAccess access = new(new TestRandom(1).Fill);
    private readonly TestHost host;

    public VdbSessionTests()
    {
        Directory.CreateDirectory(root);
        host = new TestHost(root);
        access.TurnOn();
    }

    public void Dispose() => Directory.Delete(root, recursive: true);

    private static (string, byte[])[] Dice(string code = "print('six')") =>
        [("Contents/Info.xml", Info), ("Contents/Lua/main.lua", Encoding.UTF8.GetBytes(code))];

    private string Installed(string path) => File.ReadAllText($"{host.AppsFolder}/Dice.app/{path}");

    private TestConnection Connected()
    {
        var computer = TestComputer.Make(5);
        access.Trust(computer.Own.Public);
        var connection = new TestConnection(access, host, computer).Connect();
        connection.Say("");
        return connection;
    }

    private TestConnection New(int seed = 5) => new(access, host, TestComputer.Make(seed));

    [Fact]
    public void BothSidesShowTheSameCodeAndKeepEachOthersKeys()
    {
        var connection = New().Compare();

        Assert.Equal($"{connection.Computer.Code![..3]} {connection.Computer.Code[3..]}", access.Pairing!.Code);
        connection.Say("agree");
        Assert.Empty(access.Computers);

        access.Pairing.Choose(true);
        connection.Tick();

        Assert.Equal("ok install launch log listen windows fill", connection.Last);
        Assert.Equal(connection.Computer.Own.Public, Assert.Single(access.Computers).Key);
        Assert.Equal("Computer 1", Assert.Single(access.Connected).Name);
        Assert.Null(access.Pairing);
    }

    [Fact]
    public void TrustHereAloneIsNotEnough()
    {
        var connection = New().Compare();
        access.Pairing!.Choose(true);
        connection.Tick();
        Assert.Empty(access.Computers);

        connection.Say("agree");
        Assert.Single(access.Computers);
    }

    [Fact]
    public void NothingCanBeAskedForBeforeItIsTrusted()
    {
        var connection = New().Compare();
        connection.Say("agree");
        connection.SendApp("Dice.app", Dice());

        Assert.False(Directory.Exists(host.AppsFolder));
        Assert.Empty(host.Launched);
        Assert.Empty(access.Connected);
    }

    [Fact]
    public void ARefusalIsSaidAndTheNextPairingHasToWait()
    {
        var connection = New().Compare();
        connection.Say("agree");
        access.Pairing!.Choose(false);
        connection.Tick();
        Assert.Equal("error closing they didn't trust this computer", connection.Last);
        Assert.True(connection.Session.IsClosed);
        Assert.Empty(access.Computers);
        Assert.Null(access.Pairing);

        TestConnection again = new(access, host, TestComputer.Make(6), TimeSpan.FromSeconds(10));
        again.Give(again.Computer.Hello("pair"));
        Assert.Equal("error closing wait 20 seconds before pairing again", again.Last);

        // Being told to wait doesn't start the wait over.
        TestConnection later = new(access, host, TestComputer.Make(7), TimeSpan.FromSeconds(30));
        Assert.NotNull(later.Compare().Computer.Code);
    }

    [Fact]
    public void LeavingPartWayThroughAPairingCountsAsARefusal()
    {
        var connection = New().Compare();
        connection.Session.Close(connection.Now);
        Assert.Null(access.Pairing);

        var again = New(6);
        again.Give(again.Computer.Hello("pair"));
        Assert.Equal("error closing wait 30 seconds before pairing again", again.Last);
    }

    [Fact]
    public void ALockedScreenRefusesEverythingAndKeepsTheConnection()
    {
        var connection = Connected();
        host.Refusal = "the screen is locked";
        foreach (var asked in (string[])["windows", "fill front name\ntext", "launch Dice.app", "install Dice.app", "log", "next", "anything"])
        {
            connection.Say(asked);
            Assert.Equal("error the screen is locked", connection.Last);
        }

        Assert.Empty(host.Asked);
        Assert.Empty(host.Launched);
        Assert.False(connection.Session.IsClosed);

        host.Refusal = null;
        connection.Say("launch Dice.app");
        Assert.Equal("ok", connection.Last);
    }

    [Fact]
    public void AnAppThatsOnItsWayWhenTheScreenLocksIsThrownAway()
    {
        var connection = Connected();
        connection.Say("install Dice.app");
        connection.Say($"file {Info.Length} Contents/Info.xml");
        host.Refusal = "the screen is locked";
        var heard = connection.Computer.Heard.Count;
        connection.Give(connection.Computer.SealData(Info));
        Assert.Equal(heard, connection.Computer.Heard.Count);
        connection.Say("commit");
        Assert.Equal("error the screen is locked", connection.Last);

        host.Refusal = null;
        connection.Say("commit");
        Assert.Equal("error no app was sent", connection.Last);
        Assert.False(Directory.Exists($"{host.IncomingFolder}/Dice.app"));
    }

    [Fact]
    public void NobodyCanPairWhileTheScreenIsLocked()
    {
        host.Refusal = "the screen is locked";
        var early = New();
        early.Give(early.Computer.Hello("pair"));
        Assert.Equal("error closing the screen is locked", early.Last);
        Assert.Null(access.Pairing);

        // It didn't get as far as asking anybody, so there's no wait.
        host.Refusal = null;
        var late = New(6).Compare();
        host.Refusal = "the screen is locked";
        late.Tick();
        Assert.Equal("error closing the screen is locked", late.Last);
        Assert.Null(access.Pairing);
    }

    [Fact]
    public void AnUnansweredPairingEndsAfterAMinute()
    {
        var connection = New().Compare();
        connection.Now = TimeSpan.FromSeconds(59);
        connection.Tick();
        Assert.False(connection.Session.IsClosed);

        connection.Now = TimeSpan.FromSeconds(60);
        connection.Tick();
        Assert.Equal("error closing nobody answered in time", connection.Last);
        Assert.Null(access.Pairing);
    }

    // Somebody in the middle has to use keys of their own on each side, so what each side shows is different.
    [Fact]
    public void SomebodyInTheMiddleGivesEachSideADifferentCode()
    {
        // The computer thinks this is Rhodium, and Rhodium thinks it's the computer.
        VdbAccess theirs = new(new TestRandom(99).Fill);
        theirs.TurnOn();
        var toComputer = new TestConnection(theirs, host, TestComputer.Make(5)).Compare();
        var toRhodium = New(66).Compare();

        Assert.NotEqual(toComputer.Computer.Code, toRhodium.Computer.Code);
        Assert.NotEqual(theirs.Pairing!.Code, access.Pairing!.Code);

        access.Pairing.Choose(false);
        toRhodium.Tick();
        Assert.Empty(access.Computers);
    }

    [Fact]
    public void ANumberThatIsNotTheOnePromisedIsNoticed()
    {
        var connection = New();
        connection.Give(connection.Computer.Hello("pair"));
        connection.Session.Receive(connection.Computer.Line($"number {TestConnection.Number}"), default);
        Assert.True(connection.Session.TryTakeOutgoing(out _));
        connection.Computer.Take(Encoding.UTF8.GetBytes($"number {TestConnection.Number}\n"));
        connection.Computer.OpenChannel(TestConnection.Number);
        Assert.True(connection.Computer.WasCheated);
    }

    [Fact]
    public void AComputerNobodyTrustsIsToldSo()
    {
        var connection = New();
        connection.Give(connection.Computer.Hello("connect"));
        Assert.Equal("unpaired", connection.Last);
        Assert.True(connection.Session.IsClosed);
    }

    // Its public key isn't a secret, so anyone can say they're the computer. Only its private key can seal a message.
    [Fact]
    public void KnowingAComputersPublicKeyIsNotEnough()
    {
        var known = TestComputer.Make(5);
        access.Trust(known.Own.Public);
        TestConnection connection = new(access, host, TestComputer.Make(66));
        connection.Session.Receive(Encoding.UTF8.GetBytes($"hello vdb/2 connect {known.Own.Public} {TestComputer.Make(66).Own.Public}\n"), default);
        connection.Session.TryTakeOutgoing(out var hello);
        connection.Computer.Take(hello);
        connection.Computer.OpenChannel();
        connection.Pass();
        Assert.True(connection.Computer.WasCheated);
        Assert.Empty(access.Connected);

        connection.Say("log");
        Assert.True(connection.Session.IsClosed);
        Assert.Empty(access.Connected);
    }

    [Theory]
    [InlineData("GET / HTTP/1.1", "error closing that isn't vdb")]
    [InlineData("hello vdb/1 0123456789abcdef 0123", "error closing Rhodium speaks vdb/2")]
    [InlineData("hello", "error closing Rhodium speaks vdb/2")]
    [InlineData("hello vdb/2 connect", "error closing that hello can't be read")]
    [InlineData("hello vdb/2 connect ABC DEF", "error closing that hello can't be read")]
    [InlineData("", "error closing that isn't vdb")]
    public void AHelloThatIsNotOneIsRefused(string line, string answer)
    {
        var connection = New();
        connection.Give(Encoding.UTF8.GetBytes(line + "\n"));
        Assert.Equal(answer, connection.Last);
        Assert.True(connection.Session.IsClosed);
    }

    [Fact]
    public void ALineThatNeverEndsIsRefused()
    {
        var connection = New();
        connection.Give(Encoding.UTF8.GetBytes(new string('h', VdbProtocol.MostLine + 1)));
        Assert.Equal("error closing that isn't vdb", connection.Last);
    }

    [Fact]
    public void AKeyThatGivesAwayTheSecretIsRefused()
    {
        var zero = new string('0', 64);
        access.Trust(zero);
        var connection = New();
        connection.Session.Receive(Encoding.UTF8.GetBytes($"hello vdb/2 connect {zero} {zero}\n"), default);
        connection.Pass();
        Assert.Equal("error closing those keys can't be used", connection.Last);
    }

    [Fact]
    public void OneThatSaysNothingIsLetGo()
    {
        var connection = New();
        connection.Now = VdbProtocol.HelloLimit;
        connection.Tick();
        Assert.True(connection.Session.IsClosed);
    }

    [Fact]
    public void AnAppIsInstalledAndOpened()
    {
        var connection = Connected();
        connection.SendApp("Dice.app", Dice());
        Assert.Equal("ok", connection.Last);
        Assert.Equal("print('six')", Installed("Contents/Lua/main.lua"));
        Assert.False(Directory.Exists(host.IncomingFolder));

        connection.Say("launch Dice.app");
        Assert.Equal(["Dice.app"], host.Launched);
    }

    [Fact]
    public void EverythingWorksAByteAtATime()
    {
        var computer = TestComputer.Make(5);
        access.Trust(computer.Own.Public);
        TestConnection connection = new(access, host, computer);
        Trickle(connection, computer.Hello("connect"));
        Assert.True(connection.Session.TryTakeOutgoing(out var hello));
        computer.Take(hello);
        computer.OpenChannel();
        connection.Pass();
        foreach (var message in (byte[][])[computer.Seal("install Dice.app"), computer.Seal($"file {Info.Length} Contents/Info.xml"),
                     computer.SealData(Info), computer.Seal("file 0 Contents/Lua/main.lua"), computer.Seal("commit")])
            Trickle(connection, message);
        connection.Pass();
        Assert.Equal("ok", connection.Last);
        Assert.Equal("", Installed("Contents/Lua/main.lua"));

        static void Trickle(TestConnection connection, byte[] bytes)
        {
            foreach (var one in bytes)
                connection.Session.Receive([one], default);
        }
    }

    [Fact]
    public void ALargeFileArrivesWhole()
    {
        var large = new byte[300_000];
        new Random(3).NextBytes(large);
        var connection = Connected();
        connection.SendApp("Dice.app", [.. Dice(), ("Contents/Resources/large.bin", large)]);
        Assert.Equal("ok", connection.Last);
        Assert.Equal(large, File.ReadAllBytes($"{host.AppsFolder}/Dice.app/Contents/Resources/large.bin"));
    }

    [Fact]
    public void AReplacedAppIsClosedFirstAndNothingOfItIsLeft()
    {
        var connection = Connected();
        connection.SendApp("Dice.app", [.. Dice("print('one')"), ("Contents/Resources/old.txt", [1])]);
        connection.SendApp("Dice.app", Dice("print('two')"));

        Assert.Equal("ok", connection.Last);
        Assert.Equal(["dev.example.dice", "dev.example.dice"], host.Closed);
        Assert.Equal("print('two')", Installed("Contents/Lua/main.lua"));
        Assert.False(File.Exists($"{host.AppsFolder}/Dice.app/Contents/Resources/old.txt"));
    }

    [Fact]
    public void AnAppThatCannotCloseKeepsItsOldCopy()
    {
        var connection = Connected();
        connection.SendApp("Dice.app", Dice("print('one')"));
        host.CloseProblem = "Dice can't close while its own code is running";
        connection.SendApp("Dice.app", Dice("print('two')"));

        Assert.Equal("error Dice can't close while its own code is running", connection.Last);
        Assert.Equal("print('one')", Installed("Contents/Lua/main.lua"));
        Assert.False(Directory.Exists(host.IncomingFolder));
    }

    [Fact]
    public void ASystemAppCannotBeReplaced()
    {
        host.SystemApps.Add("dev.example.dice");
        var connection = Connected();
        connection.SendApp("Dice.app", Dice());
        Assert.Equal("error dev.example.dice is one of Rhodium's own apps", connection.Last);
        Assert.False(Directory.Exists(host.AppsFolder));
    }

    public static TheoryData<string, string> BadApps => new()
    {
        { "install Dice|commit", "\"Dice\" isn't an app's folder" },
        { "install ../Dice.app|commit", "has a character an app's name can't have" },
        { "install Dice.app|commit", "Dice.app has no Contents/Info.xml" },
        { "install Dice.app|file 1 ../evil.lua|commit", "isn't a path inside an app" },
        { "install Dice.app|file 1 /evil.lua|commit", "isn't a path inside an app" },
        { "install Dice.app|file 1 a//b|commit", "isn't a path inside an app" },
        { "install Dice.app|file 1 C:evil.lua|commit", "has a character a path can't have" },
        { "install Dice.app|file 0 a|file 0 A|commit", "A was sent twice" },
        { "install Dice.app|file 0 a|file 0 a/b|commit", "Dice.app couldn't keep a/b" },
        { "install Dice.app|file 5 a|commit", "a is 0 bytes, not 5" },
        { "install Dice.app|file 5 a|file 5 b|commit", "a is 0 bytes, not 5" },
        { "install Dice.app|file 16777217 a|commit", "an app is at most 16 MiB" },
        { "install Dice.app|file 99999999999 a|commit", "an app is at most 16 MiB" },
        { "install Dice.app|file -1 a|commit", "an app is at most 16 MiB" },
        { "install Dice.app|file a|commit", "an app is at most 16 MiB" },
        { "install Dice.app|data\nabc|commit", "there were bytes that belong to no file" },
        { "install Dice.app|file 2 a|data\nabc|commit", "a is more than 2 bytes" },
        { "commit", "no app was sent" },
        { "launch ../../system/apps/Files.app", "has a character an app's name can't have" },
        { "format", "Rhodium doesn't know format" },
    };

    [Theory]
    [MemberData(nameof(BadApps))]
    public void WhatCannotBeDoneSaysWhyAndLeavesNothing(string messages, string reason)
    {
        var connection = Connected();
        foreach (var message in messages.Split('|'))
            connection.Say(message);

        Assert.Contains(connection.Computer.Heard, line => line.StartsWith("error ", StringComparison.Ordinal) && line.Contains(reason, StringComparison.Ordinal));
        Assert.False(connection.Session.IsClosed);
        Assert.False(Directory.Exists(host.AppsFolder));
        Assert.False(Directory.Exists(host.IncomingFolder));
        Assert.False(File.Exists($"{root}/evil.lua"));

        // It's still good for the next one.
        connection.SendApp("Dice.app", Dice());
        Assert.Equal("ok", connection.Last);
    }

    [Fact]
    public void TooManyFilesAreRefused()
    {
        var connection = Connected();
        connection.Say("install Dice.app");
        for (var index = 0; index <= VdbProtocol.MostFiles; index++)
            connection.Say($"file 0 {index}");
        connection.Say("commit");
        Assert.Equal("error an app has at most 256 files", connection.Last);
    }

    [Theory]
    [InlineData("changed")]
    [InlineData("repeated")]
    [InlineData("dropped")]
    [InlineData("swapped")]
    [InlineData("shortened")]
    [InlineData("too long")]
    [InlineData("plain")]
    public void AnythingDoneToAMessageOnTheWayEndsItWithNothingInstalled(string how)
    {
        var connection = Connected();
        connection.Say("install Dice.app");
        connection.Say($"file {Info.Length} Contents/Info.xml");
        connection.Give(connection.Computer.SealData(Info));
        connection.Say("file 5 Contents/Lua/main.lua");
        var heard = connection.Computer.Heard.Count;

        var next = connection.Computer.SealData("print"u8);
        var after = connection.Computer.Seal("commit");
        switch (how)
        {
            case "changed":
                next[8] ^= 1;
                break;
            case "repeated":
                after = next;
                break;
            case "dropped":
                next = [];
                break;
            case "swapped":
                (next, after) = (after, next);
                break;
            case "shortened":
                next = [5, 0, 1, 2, 3, 4, 5];
                break;
            case "too long":
                next = [0xff, 0xff];
                break;
            case "plain":
                next = "commit\n"u8.ToArray();
                break;
        }

        connection.Give(next);
        connection.Give(after);

        Assert.True(connection.Session.IsClosed);
        Assert.Equal(heard, connection.Computer.Heard.Count);
        Assert.False(Directory.Exists(host.AppsFolder));
        Assert.False(Directory.Exists(host.IncomingFolder));
        Assert.Empty(access.Connected);
    }

    [Fact]
    public void LeavingPartWayThroughAnAppThrowsItAway()
    {
        var connection = Connected();
        connection.Say("install Dice.app");
        connection.Say("file 0 a");
        Assert.True(Directory.Exists(host.IncomingFolder));

        connection.Say("bye");
        Assert.True(connection.Session.IsClosed);
        Assert.False(Directory.Exists(host.IncomingFolder));
    }

    [Fact]
    public void OneThatGoesQuietIsLetGoAndAnEmptyMessageKeepsIt()
    {
        var connection = Connected();
        connection.Now = TimeSpan.FromSeconds(29);
        connection.Say("");
        connection.Now = TimeSpan.FromSeconds(58);
        connection.Tick();
        Assert.False(connection.Session.IsClosed);
        connection.Now = TimeSpan.FromSeconds(59);
        connection.Tick();
        Assert.Equal("error closing nothing was heard for 30 seconds", connection.Last);
    }

    [Theory]
    [InlineData("off")]
    [InlineData("disconnect")]
    [InlineData("forget")]
    public void SomeoneHereCanLetItGo(string how)
    {
        var connection = Connected();
        Assert.Single(access.Connected);
        if (how == "off")
            access.TurnOff();
        else if (how == "disconnect")
            access.Disconnect();
        else
            access.Forget(access.Connected[0]);
        connection.Tick();
        Assert.Equal("error closing Rhodium disconnected this computer", connection.Last);
        Assert.Empty(access.Connected);

        // A disconnected computer can come back. It's only the other two that keep it out.
        if (how == "disconnect")
            Assert.False(Connected().Session.IsClosed);
    }

    [Fact]
    public void WhatAppsPrintIsOnlySentWhenAskedFor()
    {
        var connection = Connected();
        connection.Session.Print("before");
        connection.Say("log");
        connection.Session.Print("one\ntwo");
        connection.Pass();
        Assert.Equal(["ok", "out one two"], connection.Computer.Heard.TakeLast(2));
        Assert.DoesNotContain("out before", connection.Computer.Heard);
    }

    [Fact]
    public void OneThatListensHearsWhichAppPrinted()
    {
        var connection = Connected();
        connection.Say("listen");
        connection.Session.Print("one\ntwo", "dev.example.dice");
        connection.Session.Print("the system's");
        connection.Pass();
        Assert.Equal(["ok", "from dev.example.dice one two", "out the system's"], connection.Computer.Heard.TakeLast(3));

        connection.Say("log");
        connection.Session.Print("three", "dev.example.dice");
        connection.Pass();
        Assert.Equal("out three", connection.Last);
    }

    [Fact]
    public void TwoCanBeConnectedAndOneLeavingLeavesTheOther()
    {
        var first = Connected();
        var second = Connected();
        Assert.Equal(["Computer 1", "Computer 1"], access.Connected.Select(computer => computer.Name));

        var before = access.Connected;
        first.Say("bye");
        Assert.Single(access.Connected);
        Assert.NotSame(before, access.Connected);
        second.Say("launch Dice.app");
        Assert.Equal("ok", second.Last);
    }

    [Fact]
    public void DisconnectingLetsEveryoneGo()
    {
        var first = Connected();
        var second = Connected();
        access.Disconnect();
        first.Tick();
        second.Tick();
        Assert.True(first.Session.IsClosed);
        Assert.True(second.Session.IsClosed);
        Assert.Empty(access.Connected);
    }

    [Theory]
    [InlineData("commit")]
    [InlineData("bye")]
    [InlineData("locked")]
    public void OneAppIsSentAtATime(string how)
    {
        var first = Connected();
        var second = Connected();
        first.Say("install Dice.app");
        first.Say($"file {Info.Length} Contents/Info.xml");
        first.Give(first.Computer.SealData(Info));

        second.SendApp("Cards.app", Dice());
        Assert.Equal(["error another app is being sent", "error no app was sent"], second.Computer.Heard.TakeLast(2));

        // The refused one takes nothing from the one that's on its way.
        if (how == "locked")
        {
            host.Refusal = "the screen is locked";
            first.Say("windows");
            host.Refusal = null;
        }
        else
        {
            first.Say("file 5 Contents/Lua/main.lua");
            first.Give(first.Computer.SealData("print"u8));
            first.Say(how);
        }

        Assert.Equal(how == "commit", Directory.Exists($"{host.AppsFolder}/Dice.app"));
        second.SendApp("Cards.app", Dice());
        Assert.Equal("ok", second.Last);
        Assert.True(Directory.Exists($"{host.AppsFolder}/Cards.app"));
    }

    [Fact]
    public void OneComputerPairsAtATimeAndTheOtherDoesNotHaveToWait()
    {
        var first = New().Compare();
        var alert = access.Pairing;

        var second = New(6);
        second.Give(second.Computer.Hello("pair"));
        Assert.Equal("error closing another computer is pairing", second.Last);
        Assert.Same(alert, access.Pairing);

        first.Say("agree");
        alert!.Choose(true);
        first.Tick();
        Assert.Single(access.Computers);
        Assert.NotNull(New(7).Compare().Computer.Code);
    }

    [Fact]
    public void AnAppThatPrintsTooMuchIsCountedInsteadOfFillingTheMemory()
    {
        var connection = Connected();
        connection.Say("log");
        for (var line = 0; line < 1000; line++)
            connection.Session.Print(new string('x', 1000));
        var sent = connection.Computer.Heard.Count;
        connection.Tick();
        Assert.InRange(connection.Computer.Heard.Count - sent, 50, 80);

        connection.Tick();
        Assert.StartsWith("skipped ", connection.Last);
    }

    [Fact]
    public void WhatTheDesktopKnowsIsPassedToIt()
    {
        var connection = Connected();
        connection.Say("fill 3 Start Over\nCaf\u00e9\nand more");
        Assert.Equal(("fill", "3 Start Over", "Caf\u00e9\nand more"), Assert.Single(host.Asked));
        Assert.Equal("ok", connection.Last);

        host.Answer = VdbAnswer.Refused("no\nluck");
        connection.Say("fill");
        Assert.Equal("error no luck", connection.Last);

        connection.Say("dance");
        Assert.Equal("error Rhodium doesn't know dance", connection.Last);
    }

    [Fact]
    public void ALongAnswerIsAskedForAPartAtATime()
    {
        var connection = Connected();
        var text = string.Concat(Enumerable.Range(0, 5000).Select(number => $"{number},"));
        host.Answer = VdbAnswer.With(text);
        connection.Say("windows");
        Assert.Equal($"ok {text.Length}", connection.Last);

        var before = connection.Computer.Heard.Count;
        connection.Say("next");
        Assert.Equal(before + 1, connection.Computer.Heard.Count);
        connection.Say("next");
        Assert.Equal(text, string.Concat(connection.Computer.Heard.Skip(before).Select(part => part["data\n".Length..])));

        connection.Say("next");
        Assert.Equal("error there's nothing more to give", connection.Last);
    }

    [Fact]
    public void AnAnswerThatIsLeftUnfinishedIsForgotten()
    {
        var connection = Connected();
        host.Answer = VdbAnswer.With(new byte[40_000]);
        connection.Say("windows");
        connection.Say("next");
        host.Answer = VdbAnswer.With("");
        connection.Say("windows");
        Assert.Equal("ok 0", connection.Last);
        connection.Say("next");
        Assert.Equal("error there's nothing more to give", connection.Last);
    }
}
