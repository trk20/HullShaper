using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace HullShaper.Mod.Testing;

/// <summary>
/// Loopback connection that a test scenario sends commands on. Commands are lines of tab-separated words. Replies are any
/// number of "| " data lines, then a line that starts with "ok" or "error".
/// </summary>
internal sealed class TestChannel : IDisposable
{
    private readonly TcpListener _listener;
    private readonly ConcurrentQueue<Command> _received = new();

    private TestChannel(TcpListener listener) => _listener = listener;

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public static TestChannel Listen(int port)
    {
        var channel = new TestChannel(new TcpListener(IPAddress.Loopback, port));
        channel._listener.Start();
        new Thread(channel.AcceptClients) { IsBackground = true, Name = "HullShaper test control" }.Start();
        return channel;
    }

    public Command? NextCommand() => _received.TryDequeue(out Command? command) ? command : null;

    public void Dispose() => _listener.Stop();

    private void AcceptClients()
    {
        try
        {
            while (true)
            {
                using TcpClient client = _listener.AcceptTcpClient();
                ReceiveFrom(client);
            }
        }
        catch (SocketException) { } // The listener was stopped.
        catch (ObjectDisposedException) { }
    }

    private void ReceiveFrom(TcpClient client)
    {
        using NetworkStream stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
        try
        {
            while (reader.ReadLine() is { } line) _received.Enqueue(new Command(line.Split('\t'), writer));
        }
        catch (IOException) { } // The scenario disconnected, and another can connect.
    }

    internal sealed record Command(string[] Words, StreamWriter Writer)
    {
        public void Answer(Reply reply)
        {
            try
            {
                foreach (string line in reply.Data) Writer.WriteLine("| " + line);
                Writer.WriteLine(reply.Outcome);
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException) { } // The scenario disconnected.
        }
    }
}
