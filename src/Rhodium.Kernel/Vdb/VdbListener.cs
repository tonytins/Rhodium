using System.Net;
using System.Net.Sockets;
using Cosmos.Kernel.System.Network;
using Rhodium.Desktop.Apps;
using Rhodium.Vdb;

namespace Rhodium.Kernel.Vdb;

/// <summary>
/// The socket vdb is heard on while the desktop shows, a frame at a time. <see cref="VdbSession"/> does what's asked.
/// </summary>
/// <remarks>
/// Cosmos' sockets are safe on one thread, which is the desktop's, so nothing here waits for the network. Nothing that goes
/// wrong here stops the desktop: it ends the connection, or turns vdb off and says why.
/// </remarks>
internal sealed class VdbListener(VdbAccess access, IVdbHost host, HeldOutput output)
{
    // How long one frame can spend on the network, so that sending an app doesn't stop the pointer.
    private static readonly TimeSpan Turn = TimeSpan.FromMilliseconds(8);

    // How long after something arrives to wait for more of it. An app comes in many pieces, and sleeping until the next
    // interrupt between them makes it take several times as long.
    private static readonly TimeSpan Lull = TimeSpan.FromMilliseconds(100);

    // How long a write can wait for room. A computer that has stopped reading leaves none, and is let go rather than waited for.
    private static readonly TimeSpan LongestWrite = TimeSpan.FromSeconds(1);

    // How long a second connection waits for the first to end. A command right after another can arrive before word that the other
    // has gone.
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(1);

    private readonly byte[] buffer = new byte[4096];
    private TcpListener? listener;
    private Connection? connection;
    private TimeSpan heard;
    private TimeSpan? waitingSince;

    private sealed record Connection(TcpClient Client, NetworkStream Stream, VdbSession Session);

    // On the clock that started with the machine, since a wait between pairings outlasts a visit to the desktop.
    private static TimeSpan Now => Stopwatch.GetElapsedTime(0);

    /// <summary>Does a frame's work.</summary>
    /// <returns>Whether there's more to do at once.</returns>
    public bool Tick()
    {
        try
        {
            return Step();
        }
        catch (Exception exception)
        {
            // Nothing is underneath to catch it, and the desktop can go on without this.
            KernelLog.WriteSerialLine($"vdb stopped ({exception.GetType().Name}): {exception.Message}");
            access.TurnOff($"It stopped: {exception.Message}");
            Stop();
            return false;
        }
    }

    /// <summary>Ends any connection and stops listening, as the desktop closes.</summary>
    public void Stop()
    {
        End();
        if (listener is null)
            return;

        try
        {
            listener.Stop();
        }
        catch (Exception exception)
        {
            KernelLog.WriteSerialLine($"vdb couldn't stop listening: {exception.Message}");
        }

        listener = null;
        KernelLog.WriteSerialLine("vdb stopped listening.");
    }

    private bool Step()
    {
        if (!access.IsOn && listener is null)
            return false;
        if (listener is null && !Listen())
            return false;

        var isBusy = connection is { } open && Serve(open);
        if (!access.IsOn || !listener!.Pending())
        {
            waitingSince = null;
        }
        else if (connection is null || Now - (waitingSince ??= Now) >= LongestWait)
        {
            waitingSince = null;
            Accept();
            isBusy = true;
        }

        if (!access.IsOn && connection is null)
            Stop();
        return isBusy;
    }

    private bool Listen()
    {
        if (NetworkManager.DeviceCount == 0)
        {
            access.TurnOff("There's no network.");
            return false;
        }

        listener = new TcpListener(IPAddress.Any, VdbProtocol.Port);
        listener.Start();
        KernelLog.WriteSerialLine($"vdb is listening on port {VdbProtocol.Port}.");
        return true;
    }

    private void Accept()
    {
        var client = listener!.AcceptTcpClient();
        if (connection is null)
        {
            client.Client.SendTimeout = (int)LongestWrite.TotalMilliseconds;
            connection = new Connection(client, client.GetStream(), new VdbSession(access, host, Now));
            output.Written += connection.Session.Print;
            return;
        }

        try
        {
            client.GetStream().Write("error closing another vdb is connected\n"u8);
        }
        catch (Exception exception) when (exception is IOException or SocketException or InvalidOperationException)
        {
            // It's being turned away. Whether it heard why makes no difference here.
        }

        client.Close();
    }

    private bool Serve(Connection open)
    {
        var (client, stream, session) = open;
        var started = Stopwatch.GetTimestamp();
        try
        {
            while (!session.IsClosed && Stopwatch.GetElapsedTime(started) < Turn && HasMore(open))
            {
                var count = stream.Read(buffer, 0, Math.Min(buffer.Length, session.Room));
                if (count <= 0)
                    break;
                heard = Now;
                session.Receive(buffer.AsSpan(0, count), heard);
            }

            session.Tick(Now);
            while (client.Client.Poll(TimeSpan.Zero, SelectMode.SelectWrite) && session.TryTakeOutgoing(out var bytes))
            {
                stream.Write(bytes, 0, bytes.Length);
                if (Stopwatch.GetElapsedTime(started) >= Turn)
                    return true;
            }

            if (!session.IsClosed && (client.Connected || stream.DataAvailable))
                return IsArriving;
        }
        catch (Exception exception) when (exception is IOException or SocketException or InvalidOperationException)
        {
            KernelLog.WriteSerialLine($"vdb: the connection broke: {exception.Message}");
        }

        End();
        return false;
    }

    private bool IsArriving => Now - heard < Lull;

    // Waits a moment for more only while something is arriving, and lets Cosmos' network thread run as it does.
    private bool HasMore(Connection open) =>
        open.Stream.DataAvailable
        || (IsArriving && open.Client.Client.Poll(TimeSpan.FromMilliseconds(4), SelectMode.SelectRead) && open.Stream.DataAvailable);

    private void End()
    {
        if (connection is not { } open)
            return;

        connection = null;
        output.Written -= open.Session.Print;
        open.Session.Close(Now);
        try
        {
            open.Client.Close();
        }
        catch (Exception exception)
        {
            KernelLog.WriteSerialLine($"vdb couldn't close a connection: {exception.Message}");
        }
    }
}
