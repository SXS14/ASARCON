using System.IO;
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace AsaServerControl.Core;

/// <summary>Source RCON with little-endian frames, one in-flight request and bounded reads.</summary>
public sealed class RconClient : IDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private TcpClient? tcp;
    private NetworkStream? stream;
    private int sequence;
    public bool IsAuthenticated { get; private set; }
    public string Host { get; private set; } = "";
    public int Port { get; private set; }
    public IPAddress? PeerAddress { get; private set; }
    public bool IsLocalConnection => IsAuthenticated && RconTarget.IsLoopbackAddress(PeerAddress);
    public string Endpoint => RconTarget.DisplayEndpoint(Host, Port);
    private const int MaxPacket = 1024 * 1024;
    private const int MaxReply = 4 * 1024 * 1024;

    internal static byte[] Encode(int id, int type, string body)
    {
        if (body.Contains('\0')) throw new ArgumentException("NUL is not allowed in an RCON payload.");
        byte[] payload = Encoding.UTF8.GetBytes(body);
        if (payload.Length > 4096) throw new ArgumentException("RCON payload exceeds 4096 UTF-8 bytes.");
        byte[] frame = new byte[payload.Length + 14];
        BinaryPrimitives.WriteInt32LittleEndian(frame, payload.Length + 10);
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(4), id);
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(8), type);
        payload.CopyTo(frame, 12);
        return frame;
    }

    internal record Packet(int Id, int Type, byte[] Body);
    internal static async Task<Packet> ReadPacketAsync(Stream s, CancellationToken ct)
    {
        byte[] header = new byte[4];
        await s.ReadExactlyAsync(header, ct);
        int size = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (size < 10 || size > MaxPacket) throw new IOException($"Invalid RCON packet length: {size}.");
        byte[] data = new byte[size];
        await s.ReadExactlyAsync(data, ct);
        if (data[^1] != 0 || data[^2] != 0) throw new IOException("Invalid RCON packet terminator.");
        return new Packet(BinaryPrimitives.ReadInt32LittleEndian(data),
            BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(4)), data[8..^2]);
    }

    private int NextId() => sequence = sequence == int.MaxValue ? 1 : sequence + 1;
    private void Close()
    {
        IsAuthenticated = false;
        stream?.Dispose();
        tcp?.Dispose();
        stream = null;
        tcp = null;
        Host = "";
        PeerAddress = null;
        Port = 0;
    }

    public async Task ConnectAsync(string host, int port, string password, CancellationToken ct)
    {
        host = RconTarget.NormalizeHost(host);
        if (port is < 1 or > 65535 || string.IsNullOrEmpty(password)) throw new ArgumentException("Enter a valid port and password.");
        await gate.WaitAsync(ct);
        try
        {
            Close();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
            if (IPAddress.TryParse(host, out IPAddress? address))
            {
                tcp = new TcpClient(address.AddressFamily) { NoDelay = true };
                await tcp.ConnectAsync(address, port, timeout.Token);
            }
            else
            {
                tcp = new TcpClient { NoDelay = true };
                await tcp.ConnectAsync(host, port, timeout.Token);
            }
            PeerAddress = (tcp.Client.RemoteEndPoint as IPEndPoint)?.Address;
            stream = tcp.GetStream();
            int id = NextId();
            await stream.WriteAsync(Encode(id, 3, password), timeout.Token);
            for (int i = 0; i < 12; i++)
            {
                Packet reply = await ReadPacketAsync(stream, timeout.Token);
                if (reply.Id == -1) throw new UnauthorizedAccessException("RCON authentication failed. Check the admin password.");
                if (reply.Type != 2) continue; // optional empty value packet before auth reply
                if (reply.Id != id) throw new IOException("Unexpected authentication request ID.");
                Host = host;
                Port = port;
                IsAuthenticated = true;
                return;
            }
            throw new IOException("No RCON authentication reply.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { Close(); throw new TimeoutException($"RCON connection/authentication timed out for {RconTarget.DisplayEndpoint(host, port)}."); }
        catch { Close(); throw; }
        finally { gate.Release(); }
    }

    public async Task<string> ExecuteAsync(string command, CancellationToken ct, int timeoutSeconds = 12, bool allowPeerClose = false)
    {
        if (string.IsNullOrWhiteSpace(command) || command.Contains('\r') || command.Contains('\n'))
            throw new ArgumentException("Enter one RCON command.");
        await gate.WaitAsync(ct);
        try
        {
            if (!IsAuthenticated || stream is null) throw new InvalidOperationException("Connect to RCON first.");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
            int id = NextId();
            byte[] frame = Encode(id, 2, command);
            await stream.WriteAsync(frame, timeout.Token);
            using var result = new MemoryStream();
            bool received = false;
            // ARK does not reliably implement Valve's end-of-response probe. Collect
            // same-ID frames until the socket is quiet for 350ms. Late IDs are discarded.
            var last = DateTime.UtcNow;
            while (true)
            {
                if (received && !stream.DataAvailable)
                {
                    if (tcp!.Client.Poll(0, SelectMode.SelectRead) && tcp.Available == 0)
                    { Close(); break; } // server closed after returning a response
                    if (DateTime.UtcNow - last >= TimeSpan.FromMilliseconds(350)) break;
                    await Task.Delay(25, timeout.Token);
                    continue;
                }
                Packet p;
                try { p = await ReadPacketAsync(stream, timeout.Token); }
                catch (IOException ex) when (allowPeerClose && IsPeerDisconnect(ex))
                {
                    // DoExit is expected to terminate the connection. Only accept
                    // a read-side disconnect AFTER the full command write succeeded.
                    // A failed write, malformed packet or timeout still throws.
                    Close();
                    break;
                }
                if (p.Id == -1) throw new UnauthorizedAccessException("RCON authorization was lost.");
                if (p.Id != id || p.Type != 0) continue;
                received = true;
                result.Write(p.Body);
                if (result.Length > MaxReply) throw new IOException("RCON reply exceeds 4 MiB.");
                last = DateTime.UtcNow;
            }
            return Encoding.UTF8.GetString(result.ToArray()).TrimEnd('\0');
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { Close(); throw new TimeoutException("RCON command timed out; execution may have occurred. Do not blindly retry."); }
        catch { Close(); throw; }
        finally { gate.Release(); }
    }

    private static bool IsPeerDisconnect(IOException ex) =>
        ex is EndOfStreamException ||
        ex.InnerException is SocketException socket &&
        socket.SocketErrorCode is SocketError.ConnectionReset or SocketError.ConnectionAborted or SocketError.Shutdown;

    public async Task DisconnectAsync()
    {
        await gate.WaitAsync();
        try { Close(); } finally { gate.Release(); }
    }
    public void Dispose() => Close();
}
