using System.Text;
using Rhodium.Cryptography;
using Rhodium.Storage;

namespace Rhodium.Vdb;

/// <summary>
/// Rhodium's side of one connection: works out who it is, then does what it's asked. It has no socket. It's given the bytes
/// that arrive and the time, and hands back the bytes to send, so the whole conversation can be tested.
/// </summary>
/// <remarks>docs/vdb/protocol.md has the conversation written out.</remarks>
public sealed class VdbSession
{
    // What apps print waits here when it comes faster than it can be sent. Past this, it's counted and left out.
    private const int MostWaiting = 64 * 1024;

    private readonly VdbAccess access;
    private readonly IVdbHost host;
    private readonly VdbInput input = new();
    private readonly Queue<byte[]> outgoing = [];
    private readonly byte[] opened = LargeArray.Of<byte>(VdbProtocol.MostMessage);
    private readonly StringBuilder transcript = new();
    private Stage stage = Stage.Hello;
    private TimeSpan stageStarted;
    private TimeSpan lastHeard;
    private int waitingBytes;

    // Who's there, and what's been said, until the keys are made.
    private VdbHandshake.Keys? keys;
    private VdbKeyPair? once;
    private string number = "";
    private VdbPairing? pairing;
    private bool hasAgreed;

    private VdbChannel? channel;
    private TrustedComputer? computer;
    private VdbInstall? install;
    private Wanted wanted;
    private int disconnections;
    private int unsent;

    // What the last answer gives, and how much of it has gone.
    private byte[]? body;
    private int bodySent;

    /// <summary>Which of the lines apps print it asked for.</summary>
    private enum Wanted
    {
        Nothing,

        /// <summary>All of them.</summary>
        Lines,

        /// <summary>All of them, with the app each is from.</summary>
        LinesByApp,
    }

    private enum Stage
    {
        /// <summary>Nothing has been said.</summary>
        Hello,

        /// <summary>Pairing, and waiting for the computer's number.</summary>
        Number,

        /// <summary>Pairing, and waiting for someone on each side to compare the codes.</summary>
        Comparing,

        /// <summary>It says it's a computer that's trusted, and the first message that opens proves it.</summary>
        Proving,

        /// <summary>It's trusted, and can ask for things.</summary>
        Ready,

        Closed,
    }

    /// <param name="now">The time, on a clock that only goes forward.</param>
    public VdbSession(VdbAccess access, IVdbHost host, TimeSpan now)
    {
        this.access = access ?? throw new ArgumentNullException(nameof(access));
        this.host = host ?? throw new ArgumentNullException(nameof(host));
        stageStarted = lastHeard = now;
    }

    /// <summary>Whether it's over. What's still to be sent can be, and then the connection closes.</summary>
    public bool IsClosed => stage == Stage.Closed;

    /// <summary>How many bytes it can take now.</summary>
    public int Room => input.Room;

    /// <summary>Takes the next bytes to send, in the order they go.</summary>
    public bool TryTakeOutgoing(out byte[] bytes)
    {
        if (!outgoing.TryDequeue(out var next))
        {
            bytes = [];
            return false;
        }

        bytes = next;
        waitingBytes -= next.Length;
        return true;
    }

    /// <summary>Takes bytes that arrived, no more than there's <see cref="Room"/> for, and does what they ask.</summary>
    public void Receive(ReadOnlySpan<byte> bytes, TimeSpan now)
    {
        if (IsClosed)
            return;
        input.Add(bytes);
        while (!IsClosed && (channel is null ? TakeLine(now) : TakeMessage(now)))
        {
        }
    }

    /// <summary>Does what depends on the time, or on what someone chose here.</summary>
    public void Tick(TimeSpan now)
    {
        if (IsClosed)
            return;

        // Nobody could compare the codes.
        if (stage is Stage.Number or Stage.Comparing && host.Refusal is { } refusal)
        {
            End(refusal, now);
            return;
        }

        if (stage == Stage.Comparing)
        {
            if (!access.IsOn)
                End("vdb was turned off", now);
            else if (pairing!.Answer == false)
                End("they didn't trust this computer", now);
            else if (now - stageStarted >= VdbProtocol.PairingLimit)
                End("nobody answered in time", now);
            else if (pairing.Answer == true && hasAgreed)
                FinishPairing(now);
            return;
        }

        if (stage == Stage.Ready)
        {
            if (!access.IsOn || access.Disconnections != disconnections || access.Find(computer!.Key) is null)
                End("Rhodium disconnected this computer", now);
            else if (now - lastHeard >= VdbProtocol.SilenceLimit)
                End($"nothing was heard for {VdbProtocol.SilenceLimit.TotalSeconds:0} seconds", now);
            else
                SayWhatWasLeftOut();
        }
        else if (now - stageStarted >= VdbProtocol.HelloLimit)
        {
            End("that took too long", now);
        }
    }

    /// <summary>Passes on a line an app printed, if the computer asked for them.</summary>
    /// <param name="app">The app's identifier, or <see langword="null"/> when the system says it.</param>
    public void Print(string text, string? app = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (stage != Stage.Ready || wanted == Wanted.Nothing)
            return;
        if (waitingBytes >= MostWaiting)
        {
            unsent++;
            return;
        }

        SayWhatWasLeftOut();
        Send(wanted == Wanted.LinesByApp && app is not null ? $"from {app} {Shorten(text)}" : $"out {Shorten(text)}");
    }

    /// <summary>Ends it with nothing more said, such as when the other side has gone.</summary>
    public void Close(TimeSpan now)
    {
        if (IsClosed)
            return;
        if (stage is Stage.Number or Stage.Comparing)
            access.NextPairing = now + VdbProtocol.PairingWait;
        if (access.Pairer == this)
            (access.Pairer, access.Pairing) = (null, null);
        if (stage == Stage.Ready)
            access.Remove(computer!);
        stage = Stage.Closed;
        StopSending();
        body = null;
        once?.Forget();
    }

    // The first sealed message, which says what it can do.
    private string Welcome => string.Join(' ', ["ok", VdbProtocol.Features, .. host.Commands]);

    // Says why, then ends it.
    private void End(string reason, TimeSpan now)
    {
        Send($"error closing {reason}");
        Close(now);
    }

    private void Send(string text) =>
        Enqueue(channel is null ? Encoding.UTF8.GetBytes(text + "\n") : channel.Seal(Encoding.UTF8.GetBytes(text)));

    private void Enqueue(byte[] bytes)
    {
        waitingBytes += bytes.Length;
        outgoing.Enqueue(bytes);
    }

    // Everything said before the keys are made goes into them, so nobody on the way can have changed any of it.
    private void SendHello(string line)
    {
        transcript.Append(line).Append('\n');
        Send(line);
    }

    private bool TakeLine(TimeSpan now)
    {
        switch (input.TakeLine(out var bytes))
        {
            case VdbInput.Found.NotYet:
                return false;
            case VdbInput.Found.TooLong:
                End("that isn't vdb", now);
                return false;
        }

        var line = Encoding.UTF8.GetString(bytes);
        transcript.Append(line).Append('\n');
        var words = line.Split(' ');
        if (stage == Stage.Number)
            TakeNumber(words, now);
        else
            TakeHello(words, now);
        return true;
    }

    private void TakeHello(string[] words, TimeSpan now)
    {
        if (words[0] != "hello")
        {
            End("that isn't vdb", now);
            return;
        }

        if (words.Length < 2 || words[1] != VdbProtocol.Version)
        {
            End($"Rhodium speaks {VdbProtocol.Version}", now);
            return;
        }

        if (words is not [_, _, "connect" or "pair", var own, var forNow] || !VdbKeyPair.IsPublicKey(own) || !VdbKeyPair.IsPublicKey(forNow))
        {
            End("that hello can't be read", now);
            return;
        }

        if (words[2] == "connect")
            BeginConnection(own, forNow, now);
        else
            BeginPairing(own, forNow, now);
    }

    private void BeginConnection(string own, string forNow, TimeSpan now)
    {
        if (access.Find(own) is not { } known)
        {
            // A word of its own, since vdb has something to say about it.
            Send("unpaired");
            Close(now);
            return;
        }

        MakeKeys(own, forNow);
        SendHello($"hello {VdbProtocol.Version} {keys!.Rhodium} {keys.RhodiumOnce}");
        if (!OpenChannel(now))
            return;
        (computer, stage, stageStarted) = (known, Stage.Proving, now);
        Send(Welcome);
    }

    private void BeginPairing(string own, string forNow, TimeSpan now)
    {
        if (host.Refusal is { } refusal)
        {
            End(refusal, now);
            return;
        }

        if (access.NextPairing > now)
        {
            End($"wait {Math.Ceiling((access.NextPairing - now).TotalSeconds):0} seconds before pairing again", now);
            return;
        }

        if (access.Pairer is not null)
        {
            End("another computer is pairing", now);
            return;
        }

        access.Pairer = this;
        MakeKeys(own, forNow);
        var random = new byte[VdbHandshake.NumberSize];
        access.Random(random);
        number = Hex.Encode(random);
        SendHello($"hello {VdbProtocol.Version} {keys!.Rhodium} {keys.RhodiumOnce} {VdbHandshake.Commit(keys, number)}");
        (stage, stageStarted) = (Stage.Number, now);
    }

    private void TakeNumber(string[] words, TimeSpan now)
    {
        if (words is not ["number", var theirs] || !Hex.IsLowercase(theirs, VdbHandshake.NumberSize * 2))
        {
            End("that number can't be read", now);
            return;
        }

        SendHello($"number {number}");
        if (!OpenChannel(now))
            return;
        access.Pairing = pairing = new VdbPairing(VdbHandshake.Code(keys!, theirs, number));
        (stage, stageStarted) = (Stage.Comparing, now);
    }

    private void MakeKeys(string own, string forNow)
    {
        once = VdbKeyPair.Make(access.Random);
        keys = new VdbHandshake.Keys(own, forNow, access.Own.Public, once.Public);
    }

    private bool OpenChannel(TimeSpan now)
    {
        channel = VdbHandshake.Open(access.Own, once!, keys!, transcript.ToString());
        once!.Forget();
        transcript.Clear();
        if (channel is not null)
            return true;
        End("those keys can't be used", now);
        return false;
    }

    private bool TakeMessage(TimeSpan now)
    {
        switch (input.TakeSealed(out var bytes))
        {
            case VdbInput.Found.NotYet:
                return false;
            case VdbInput.Found.TooLong:
                Close(now);
                return false;
        }

        // Somebody on the way has changed it, or it isn't the computer it says it is. Neither is told anything.
        if (channel!.Open(bytes, opened) is not { } length)
        {
            Close(now);
            return false;
        }

        lastHeard = now;
        var message = opened.AsSpan(0, length);
        var end = message.IndexOf((byte)'\n');
        var text = Encoding.UTF8.GetString(end < 0 ? message : message[..end]);
        ReadOnlySpan<byte> rest = end < 0 ? [] : message[(end + 1)..];

        if (stage == Stage.Proving)
        {
            BeReady(computer!);
        }

        if (text == "bye")
            Close(now);
        else if (stage == Stage.Comparing)
            hasAgreed |= text == "agree";
        else if (text.Length > 0)
            Do(text, rest);
        return true;
    }

    private void FinishPairing(TimeSpan now)
    {
        computer = access.Trust(keys!.Computer);
        (access.Pairer, access.Pairing) = (null, null);
        lastHeard = now;
        BeReady(computer);
        Send(Welcome);
    }

    private void BeReady(TrustedComputer known)
    {
        (stage, disconnections) = (Stage.Ready, access.Disconnections);
        access.Add(known);
    }

    private void Do(string text, ReadOnlySpan<byte> rest)
    {
        var space = text.IndexOf(' ');
        var command = space < 0 ? text : text[..space];
        var argument = space < 0 ? "" : text[(space + 1)..];
        if (host.Refusal is { } refusal)
        {
            Refuse(command, refusal);
            return;
        }

        switch (command)
        {
            case "install":
                StopSending();
                if (access.Sender is not null)
                {
                    Send("error another app is being sent");
                    break;
                }

                if (VdbNames.ProblemWithApp(argument) is { } problem)
                {
                    Send($"error {problem}");
                    break;
                }

                (install, access.Sender) = (new VdbInstall(host, argument), this);
                Send("ok");
                break;
            case "file":
                var split = argument.IndexOf(' ');
                install?.BeginFile(split < 0 ? "" : argument[..split], argument[(split + 1)..]);
                break;
            case "data":
                install?.Add(rest);
                break;
            case "commit":
                var failure = install is null ? "no app was sent" : install.Commit();
                install = null;
                StopSending();
                Send(failure is null ? "ok" : $"error {Shorten(failure)}");
                break;
            case "launch":
                Send((VdbNames.ProblemWithApp(argument) ?? host.Launch(argument)) is { } reason ? $"error {Shorten(reason)}" : "ok");
                break;
            case "log" or "listen":
                wanted = command == "log" ? Wanted.Lines : Wanted.LinesByApp;
                Send("ok");
                break;
            case "next":
                SendNextOfBody();
                break;
            case var known when host.Commands.Contains(known):
                Answer(known, argument, rest);
                break;
            default:
                Send($"error Rhodium doesn't know {Shorten(command)}");
                break;
        }
    }

    // What was part way has to be asked for again. Nothing waits for an answer to the parts of an app.
    private void Refuse(string command, string reason)
    {
        StopSending();
        body = null;
        if (command is not ("file" or "data"))
            Send($"error {reason}");
    }

    // Throws away an app that was part way, and lets the next be sent.
    private void StopSending()
    {
        install?.Abandon();
        install = null;
        if (access.Sender == this)
            access.Sender = null;
    }

    // The latest answer takes the place of one that wasn't asked for to its end.
    private void Answer(string command, string argument, ReadOnlySpan<byte> rest)
    {
        var answer = host.Do(command, argument, Encoding.UTF8.GetString(rest));
        (body, bodySent) = (answer.Body is { Length: > 0 } ? answer.Body : null, 0);
        Send(answer.Problem is { } problem ? $"error {Shorten(problem)}" : answer.Body is null ? "ok" : $"ok {answer.Body.Length}");
    }

    // The computer asks for each part once it has the last. So no more is ever on its way than there's room to send, and one that
    // stops reading can't make the desktop wait for it.
    private void SendNextOfBody()
    {
        if (body is null)
        {
            Send("error there's nothing more to give");
            return;
        }

        var prefix = "data\n"u8;
        var part = body.AsSpan(bodySent, Math.Min(body.Length - bodySent, VdbProtocol.MostMessage - prefix.Length));
        Enqueue(channel!.Seal([.. prefix, .. part]));
        bodySent += part.Length;
        if (bodySent == body.Length)
            body = null;
    }

    private void SayWhatWasLeftOut()
    {
        if (unsent == 0 || waitingBytes >= MostWaiting)
            return;
        Send($"skipped {unsent}");
        unsent = 0;
    }

    // Anything an app prints fits in a message, and so does its line break, which would otherwise end it.
    private static string Shorten(string text)
    {
        const int Most = 2000;
        if (text.Length > Most)
            text = text[..Most] + "…";
        return text.Contains('\n') || text.Contains('\r') ? text.Replace("\r", "", StringComparison.Ordinal).Replace('\n', ' ') : text;
    }
}
