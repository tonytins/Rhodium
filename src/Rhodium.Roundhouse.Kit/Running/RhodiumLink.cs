using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;
using Rhodium.Cryptography;
using Rhodium.Vdb;

namespace Rhodium.Roundhouse.Running;

/// <summary>
/// One connection to Rhodium, from the computer's side of vdb. It's either connected or paired once, and then asked for one thing at a time.
/// What apps print can come at any moment, and is passed on from the thread it's read on.
/// </summary>
/// <remarks>docs/vdb/protocol.md has the conversation written out. <c>vdb</c> has another of these, in Swift.</remarks>
internal sealed class RhodiumLink : IDisposable
{
    // A forwarded port takes a connection whether or not Rhodium is listening behind it, so silence is an answer too.
    private static readonly TimeSpan HelloLimit = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan AnswerLimit = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan CommitLimit = TimeSpan.FromSeconds(60);

    private readonly RhodiumPlace place;
    private readonly Action<string, string?> print;
    private readonly TcpClient client;
    private readonly NetworkStream stream;
    private readonly VdbKeyPair own;
    private readonly VdbKeyPair once = VdbKeyPair.Make(RandomNumberGenerator.Fill);
    private readonly StringBuilder transcript = new();
    private readonly SemaphoreSlim sending = new(1, 1);
    private readonly CancellationTokenSource closing = new();
    private readonly Channel<string> answers = Channel.CreateUnbounded<string>();
    private readonly TaskCompletionSource<RhodiumException?> ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private VdbChannel? channel;
    private HashSet<string> features = [];

    private RhodiumLink(RhodiumPlace place, TcpClient client, VdbKeyPair own, Action<string, string?> print)
    {
        (this.place, this.client, this.own, this.print) = (place, client, own, print);
        stream = client.GetStream();
    }

    /// <summary>Finishes when it's over, with why, or <see langword="null"/> when it was closed here.</summary>
    public Task<RhodiumException?> Ended => ended.Task;

    /// <summary>Whether a line comes with the app it's from.</summary>
    public bool KnowsApps => features.Contains("listen");

    // Where nobody else on the network can be.
    private bool IsLocal => client.Client.RemoteEndPoint is IPEndPoint { Address: var address } && IPAddress.IsLoopback(address);

    /// <summary>Reaches whatever is listening.</summary>
    /// <param name="print">Hears each line that's printed, and the app's identifier when it's known. It's called on any thread.</param>
    public static async Task<RhodiumLink> OpenAsync(RhodiumPlace place, Action<string, string?> print, CancellationToken stop)
    {
        var own = place.Keys.Own();
        TcpClient client = new() { NoDelay = true };
        try
        {
            using var limit = Limit(HelloLimit, stop);
            await client.ConnectAsync(place.Host, place.Port, limit.Token).ConfigureAwait(false);
            return new RhodiumLink(place, client, own, print);
        }
        catch (Exception exception) when (exception is SocketException or OperationCanceledException)
        {
            client.Dispose();
            stop.ThrowIfCancellationRequested();
            throw NoAnswer(place, exception);
        }
    }

    /// <summary>Connects to a Rhodium that trusts this computer.</summary>
    public async Task ConnectAsync(CancellationToken stop)
    {
        var (keys, _) = await HelloAsync("connect", 4, stop).ConfigureAwait(false);

        // One that was built to trust this computer can't prove which it is, so it's only taken at its word here.
        if (keys.Rhodium != place.Keys.Paired(place.Address) && !IsLocal)
            throw new RhodiumException(RhodiumFault.Unpaired, Words.Of("notPaired"));
        OpenChannel(keys);
        await BeginAsync(HelloLimit, stop).ConfigureAwait(false);
    }

    /// <summary>Pairs with Rhodium, which then stays connected.</summary>
    /// <param name="compare">Shows someone the code, and gives whether Rhodium shows the same one.</param>
    /// <exception cref="OperationCanceledException">They said it doesn't.</exception>
    public async Task PairAsync(Func<string, Task<bool>> compare, CancellationToken stop)
    {
        var (keys, commitment) = await HelloAsync("pair", 5, stop).ConfigureAwait(false);
        var random = new byte[VdbHandshake.NumberSize];
        RandomNumberGenerator.Fill(random);
        var number = Hex.Encode(random);
        await SendLineAsync($"number {number}", stop).ConfigureAwait(false);
        if ((await LineAsync(stop).ConfigureAwait(false)).Split(' ') is not ["number", var theirs] || !Hex.IsLowercase(theirs, number.Length))
            throw NotRhodium();

        // Rhodium promised this number before it saw ours, so nobody could choose one that makes the codes match.
        if (VdbHandshake.Commit(keys, theirs) != commitment)
            throw Tampered();
        OpenChannel(keys);

        // Someone there can end it before anyone answers here.
        var answer = compare(VdbHandshake.Code(keys, number, theirs));
        if (await Task.WhenAny(answer, ended.Task).WaitAsync(stop).ConfigureAwait(false) != answer)
            throw await EndAsync().ConfigureAwait(false);
        if (!await answer.ConfigureAwait(false))
            throw new OperationCanceledException();
        await SayAsync("agree", stop).ConfigureAwait(false);
        await BeginAsync(VdbProtocol.PairingLimit + TimeSpan.FromSeconds(5), stop).ConfigureAwait(false);
        place.Keys.Pair(place.Address, keys.Rhodium);
    }

    /// <summary>Asks for what apps print from now on, with the app each line is from when Rhodium can say.</summary>
    public Task ListenAsync(CancellationToken stop) => AskAsync(KnowsApps ? "listen" : "log", AnswerLimit, stop);

    /// <summary>Sends an app, in place of any copy that's there.</summary>
    public async Task InstallAsync(AppFiles app, CancellationToken stop)
    {
        await AskAsync($"install {app.FileName}", AnswerLimit, stop).ConfigureAwait(false);
        var most = VdbProtocol.MostMessage - "data\n"u8.Length;
        foreach (var (path, contents) in app.Files)
        {
            await SayAsync($"file {contents.Length} {path}", stop).ConfigureAwait(false);
            foreach (var part in contents.Chunk(most))
                await SealAsync([.. "data\n"u8, .. part], stop).ConfigureAwait(false);
        }

        await AskAsync("commit", CommitLimit, stop).ConfigureAwait(false);
    }

    /// <summary>Opens an app that's there, or brings it forward.</summary>
    public Task LaunchAsync(string app, CancellationToken stop) => AskAsync($"launch {app}", AnswerLimit, stop);

    /// <summary>Says goodbye and ends it. What's still arriving isn't passed on.</summary>
    public void Dispose()
    {
        if (closing.IsCancellationRequested)
            return;
        ended.TrySetResult(null);
        closing.Cancel();
        _ = LeaveAsync();
    }

    // It's only polite, so it isn't waited for.
    private async Task LeaveAsync()
    {
        try
        {
            using CancellationTokenSource limit = new(TimeSpan.FromSeconds(1));
            if (channel is not null)
                await SayAsync("bye", limit.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is RhodiumException or OperationCanceledException or ObjectDisposedException)
        {
            // It has gone already.
        }
        finally
        {
            client.Dispose();
        }
    }

    private async Task<(VdbHandshake.Keys Keys, string Commitment)> HelloAsync(string how, int words, CancellationToken stop)
    {
        await SendLineAsync($"hello {VdbProtocol.Version} {how} {own.Public} {once.Public}", stop).ConfigureAwait(false);
        var parts = (await LineAsync(stop).ConfigureAwait(false)).Split(' ');
        if (parts.Length != words || parts[0] != "hello" || parts[1] != VdbProtocol.Version || !parts[2..].All(VdbKeyPair.IsPublicKey))
            throw NotRhodium();
        return (new VdbHandshake.Keys(own.Public, once.Public, parts[2], parts[3]), parts[^1]);
    }

    private void OpenChannel(VdbHandshake.Keys keys)
    {
        channel = VdbHandshake.OpenAsComputer(own, once, keys, transcript.ToString()) ?? throw Tampered();
        _ = ReadAsync(channel);
        _ = StayAsync();
    }

    // Its first sealed message is what proves it has the private half of its key.
    private async Task BeginAsync(TimeSpan limit, CancellationToken stop) =>
        features = [.. (await AnswerAsync(limit, stop).ConfigureAwait(false)).Split(' ')];

    private async Task AskAsync(string text, TimeSpan limit, CancellationToken stop)
    {
        await SayAsync(text, stop).ConfigureAwait(false);
        await AnswerAsync(limit, stop).ConfigureAwait(false);
    }

    private async Task<string> AnswerAsync(TimeSpan most, CancellationToken stop)
    {
        using var limit = Limit(most, stop);
        try
        {
            var said = await answers.Reader.ReadAsync(limit.Token).ConfigureAwait(false);
            if (said == "ok" || said.StartsWith("ok ", StringComparison.Ordinal))
                return said.Length > 3 ? said[3..] : "";
            if (said.StartsWith("error ", StringComparison.Ordinal))
                throw new RhodiumException(RhodiumFault.Refused, said["error ".Length..]);
            throw NotRhodium();
        }
        catch (ChannelClosedException)
        {
            throw await EndAsync().ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (!stop.IsCancellationRequested)
        {
            throw new RhodiumException(RhodiumFault.Ended, Words.Of("rhodiumSilent"), exception);
        }
    }

    private async Task<Exception> EndAsync() => await ended.Task.ConfigureAwait(false) ?? (Exception)new OperationCanceledException();

    private async Task ReadAsync(VdbChannel from)
    {
        RhodiumException? why;
        try
        {
            var length = new byte[VdbChannel.LengthSize];
            var arrived = new byte[VdbChannel.MostSealed];
            var opened = new byte[VdbProtocol.MostMessage];
            do
            {
                await stream.ReadExactlyAsync(length, closing.Token).ConfigureAwait(false);
                var size = BinaryPrimitives.ReadUInt16LittleEndian(length);
                if (size > arrived.Length)
                    throw Tampered();
                await stream.ReadExactlyAsync(arrived.AsMemory(0, size), closing.Token).ConfigureAwait(false);
                var count = from.Open(arrived.AsSpan(0, size), opened) ?? throw Tampered();
                why = Take(Encoding.UTF8.GetString(opened, 0, count));
            }
            while (why is null);
        }
        catch (RhodiumException exception)
        {
            why = exception;
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException or ObjectDisposedException)
        {
            why = Broke(exception);
        }

        ended.TrySetResult(why);
        answers.Writer.TryComplete();

        // When it's being closed here, there's still a goodbye to send.
        if (!closing.IsCancellationRequested)
            client.Dispose();
    }

    /// <returns>Why it's over, when that's what it says.</returns>
    private RhodiumException? Take(string said)
    {
        if (WhyClosing(said) is { } why)
            return why;
        if (said.StartsWith("out ", StringComparison.Ordinal))
            print(said[4..], null);
        else if (said.StartsWith("from ", StringComparison.Ordinal) && said.Split(' ', 3) is [_, var app, var text])
            print(text, app);
        else if (said.StartsWith("skipped ", StringComparison.Ordinal))
            print(Words.With("linesLeftOut", said[8..]), null);
        else
            answers.Writer.TryWrite(said);
        return null;
    }

    // Rhodium lets one that's quiet for too long go.
    private async Task StayAsync()
    {
        using PeriodicTimer timer = new(VdbProtocol.SilenceLimit / 3);
        try
        {
            while (await timer.WaitForNextTickAsync(closing.Token).ConfigureAwait(false) && !ended.Task.IsCompleted)
                await SayAsync("", closing.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is OperationCanceledException or RhodiumException)
        {
            // Whoever is reading finds out why.
        }
    }

    private async Task SendLineAsync(string line, CancellationToken stop)
    {
        transcript.Append(line).Append('\n');
        await WriteAsync(Encoding.UTF8.GetBytes(line + "\n"), stop).ConfigureAwait(false);
    }

    private Task SayAsync(string text, CancellationToken stop) => SealAsync(Encoding.UTF8.GetBytes(text), stop);

    // One at a time, since each message is sealed with how many there were before it. One that was cut off can't be carried on from.
    private async Task SealAsync(byte[] message, CancellationToken stop)
    {
        await sending.WaitAsync(stop).ConfigureAwait(false);
        try
        {
            await WriteAsync(channel!.Seal(message), stop).ConfigureAwait(false);
        }
        finally
        {
            sending.Release();
        }
    }

    private async Task WriteAsync(byte[] bytes, CancellationToken stop)
    {
        try
        {
            await stream.WriteAsync(bytes, stop).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            // Rhodium may have said why before it closed.
            if (channel is not null && await Task.WhenAny(ended.Task, Task.Delay(TimeSpan.FromSeconds(1), stop)).ConfigureAwait(false) == ended.Task
                && await ended.Task.ConfigureAwait(false) is { } why)
                throw why;
            throw Broke(exception);
        }
    }

    // A byte at a time, so nothing that comes after the line is taken with it.
    private async Task<string> LineAsync(CancellationToken stop)
    {
        using var limit = Limit(HelloLimit, stop);
        List<byte> line = [];
        var next = new byte[1];
        try
        {
            while (true)
            {
                await stream.ReadExactlyAsync(next, limit.Token).ConfigureAwait(false);
                if (next[0] == '\n')
                    break;
                line.Add(next[0]);
                if (line.Count > VdbProtocol.MostLine)
                    throw NotRhodium();
            }
        }
        catch (Exception exception) when (exception is IOException || (exception is OperationCanceledException && !stop.IsCancellationRequested))
        {
            throw NoAnswer(place, exception);
        }

        var said = Encoding.UTF8.GetString([.. line]);
        transcript.Append(said).Append('\n');
        if (WhyClosing(said) is { } why)
            throw why;
        return said == "unpaired" ? throw new RhodiumException(RhodiumFault.Unpaired, Words.Of("notPaired")) : said;
    }

    private static RhodiumException? WhyClosing(string said)
    {
        const string Closing = "error closing ";
        return said.StartsWith(Closing, StringComparison.Ordinal) ? new RhodiumException(RhodiumFault.Ended, Words.With("rhodiumEnded", said[Closing.Length..])) : null;
    }

    private static CancellationTokenSource Limit(TimeSpan most, CancellationToken stop)
    {
        var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(most);
        return limit;
    }

    private static RhodiumException NoAnswer(RhodiumPlace place, Exception inner) =>
        new(RhodiumFault.NoAnswer, Words.With("noAnswer", $"{place.Port}"), inner);

    private RhodiumException NotRhodium() => new(RhodiumFault.NoAnswer, Words.With("notRhodium", $"{place.Port}"));

    private static RhodiumException Tampered() => new(RhodiumFault.Ended, Words.Of("tampered"));

    private static RhodiumException Broke(Exception inner) => new(RhodiumFault.Ended, Words.Of("connectionBroke"), inner);
}
