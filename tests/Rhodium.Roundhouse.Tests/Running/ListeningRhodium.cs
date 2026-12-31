using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Rhodium.Vdb;

namespace Rhodium.Tests.Running;

/// <summary>Rhodium's own side of vdb, on a port of this computer, with nothing behind it but a folder.</summary>
internal sealed class ListeningRhodium : IVdbHost, IDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly Folder folder = new();
    private readonly List<(TcpClient Client, VdbSession Session)> open = [];
    private readonly ConcurrentQueue<Action> asked = new();
    private readonly CancellationTokenSource stopping = new();
    private readonly Task serving;

    public ListeningRhodium()
    {
        Access.TurnOn();
        listener.Start();
        serving = Task.Run(ServeAsync);
    }

    public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

    public VdbAccess Access { get; } = new(RandomNumberGenerator.Fill);

    /// <summary>What someone there does about the code: <see langword="null"/> leaves it be.</summary>
    public bool? Trusts { get; set; } = true;

    /// <summary>What opening an app does there, and why it didn't open.</summary>
    public Func<string, string?> Opens { get; set; } = _ => null;

    public string? Refusal { get; set; }

    public ConcurrentQueue<string> Launched { get; } = new();

    public string IncomingFolder => $"{folder.Path}/incoming";

    public string AppsFolder => $"{folder.Path}/apps";

    public IReadOnlyList<string> Commands => [];

    /// <summary>Has an app print something, or the system say it.</summary>
    public void Print(string text, string? app) => asked.Enqueue(() => PrintNow(text, app));

    /// <summary>The same, while an app is being opened.</summary>
    public void PrintNow(string text, string? app)
    {
        foreach (var (_, session) in open)
            session.Print(text, app);
    }

    /// <summary>Breaks every connection, as stopping QEMU would.</summary>
    public void Drop() => asked.Enqueue(() =>
    {
        foreach (var (client, _) in open)
            client.Close();
    });

    public bool IsSystemApp(string identifier) => false;

    public string? CloseApp(string identifier) => null;

    public string? Launch(string app)
    {
        Launched.Enqueue(app);
        return Opens(app);
    }

    public VdbAnswer Do(string command, string argument, string text) => VdbAnswer.Done;

    public void Dispose()
    {
        stopping.Cancel();
        serving.Wait(TimeSpan.FromSeconds(5));
        listener.Stop();
        folder.Dispose();
    }

    private async Task ServeAsync()
    {
        var buffer = new byte[4096];
        while (!stopping.IsCancellationRequested)
        {
            if (listener.Pending())
            {
                var client = await listener.AcceptTcpClientAsync();
                open.Add((client, new VdbSession(Access, this, Now)));
            }

            while (asked.TryDequeue(out var action))
                action();
            for (var index = open.Count - 1; index >= 0; index--)
            {
                if (!Serve(open[index].Client, open[index].Session, buffer))
                {
                    open[index].Session.Close(Now);
                    open[index].Client.Close();
                    open.RemoveAt(index);
                }
            }

            await Task.Delay(1);
        }

        foreach (var (client, _) in open)
            client.Close();
    }

    private static TimeSpan Now => Stopwatch.GetElapsedTime(0);

    private bool Serve(TcpClient client, VdbSession session, byte[] buffer)
    {
        try
        {
            var stream = client.GetStream();
            while (stream.DataAvailable && !session.IsClosed)
                session.Receive(buffer.AsSpan(0, stream.Read(buffer, 0, Math.Min(buffer.Length, session.Room))), Now);
            if (Access.Pairing is { Answer: null } pairing && Trusts is { } answer)
                pairing.Choose(answer);

            session.Tick(Now);
            while (session.TryTakeOutgoing(out var bytes))
                stream.Write(bytes);
            return !session.IsClosed && !(client.Client.Poll(0, SelectMode.SelectRead) && client.Client.Available == 0);
        }
        catch (Exception exception) when (exception is IOException or SocketException or InvalidOperationException)
        {
            return false;
        }
    }
}
