using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using SetParam.Core.OpenUtau;

namespace SetParam.App;

/// <summary>
/// VLabeler 兼容的 ZeroMQ REP 服务（OpenUtau 的 VLabelerClient 会连 tcp://localhost:32342）。
///
/// 为什么不用 NetMQ：NetMQ 依赖 AsyncIO 的 AcceptEx 动态委托，NativeAOT 下直接抛
/// <c>NotSupportedException</c>（已在 AOT 产物上复现）。这里实现 ZMTP 3.1 NULL 机制所需的
/// 最小服务端子集：greeting → READY → REQ/REP 空分隔帧 + JSON。
/// </summary>
internal sealed class VLabelerServer : IDisposable
{
    private readonly object _gate = new();
    private readonly List<TcpListener> _listeners = [];
    private readonly List<Thread> _threads = [];
    private volatile bool _running;
    private Action<VLabelerOpenRequest>? _handler;
    private VLabelerOpenRequest? _pending;

    public bool IsRunning => _running;

    public string? LastError { get; private set; }

    public bool TryStart()
    {
        // IPv4 和 IPv6 回环都绑：NetMQ 客户端连 localhost 时可能先解析到 ::1。
        var ok4 = TryBind(IPAddress.Loopback);
        var ok6 = TryBind(IPAddress.IPv6Loopback);
        if (!ok4 && !ok6)
        {
            return false;
        }

        _running = true;
        for (var i = 0; i < _listeners.Count; i++)
        {
            var listener = _listeners[i];
            var thread = new Thread(() => AcceptLoop(listener))
            {
                IsBackground = true,
                Name = $"setParam-VLabeler-{i}",
            };
            _threads.Add(thread);
            thread.Start();
        }

        return true;
    }

    private bool TryBind(IPAddress address)
    {
        try
        {
            var listener = new TcpListener(address, VLabelerProtocol.Port);
            // 只监听回环，避免与系统临时端口（例如某个出站连接占用 32342）冲突。
            listener.Start(backlog: 8);
            _listeners.Add(listener);
            return true;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            IntegrationLog.Write($"VLabeler bind {address} failed: {ex.Message}");
            return false;
        }
    }

    /// <summary>注册 UI 处理回调；如果启动早期已经收到请求，会立刻补发。</summary>
    public void SetHandler(Action<VLabelerOpenRequest> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);

        VLabelerOpenRequest? pending;
        lock (_gate)
        {
            _handler = handler;
            pending = _pending;
            _pending = null;
        }

        if (pending is not null)
        {
            handler(pending);
        }
    }

    private void AcceptLoop(TcpListener listener)
    {
        while (_running)
        {
            TcpClient? client = null;
            try
            {
                client = listener.AcceptTcpClient();
                client.NoDelay = true;
                using var stream = client.GetStream();
                stream.ReadTimeout = 3000;
                stream.WriteTimeout = 3000;
                ServeConnection(stream);
            }
            catch (SocketException)
            {
                // listener 已停止，或客户端中途断开
            }
            catch (IOException)
            {
                // 读超时 / 对端关闭
            }
            catch (Exception ex)
            {
                IntegrationLog.Write($"VLabeler connection error: {ex.GetType().Name}: {ex.Message}");
            }
            finally
            {
                client?.Dispose();
            }
        }
    }

    private void ServeConnection(NetworkStream stream)
    {
        // 1) greeting：直接发完整 64 字节，再读客户端 64 字节。
        //    两边都主动发，避免“等对端先发签名”的死锁。
        stream.Write(BuildSignature());
        stream.Write(BuildGreetingRest());
        stream.Flush();

        var clientGreeting = new byte[64];
        ReadExactly(stream, clientGreeting);
        if (clientGreeting[0] != 0xFF || clientGreeting[9] != 0x7F)
        {
            return;
        }

        // 2) 双方各发一个 READY 命令（NULL 机制）。
        WriteFrame(stream, flags: 0x04, BuildReady("REP"));
        stream.Flush();

        // 3) 消费客户端的 READY（以及可能出现的命令帧）。
        var frames = new List<byte[]>();
        while (true)
        {
            if (!TryReadMessage(stream, frames, out var firstFlags))
            {
                return;
            }

            if ((firstFlags & 0x04) != 0)
            {
                if (frames.Count > 0 && IsReady(frames[0]))
                {
                    break;
                }

                continue;
            }

            // 客户端在 READY 之前发数据：协议错误，直接断开。
            return;
        }

        // 4) REQ/REP 数据帧循环。
        while (_running)
        {
            frames.Clear();
            if (!TryReadMessage(stream, frames, out var firstFlags))
            {
                return;
            }

            if (frames.Count == 0)
            {
                continue;
            }

            if ((firstFlags & 0x04) != 0)
            {
                HandleCommand(stream, frames[0]);
                continue;
            }

            var payload = frames[^1];
            var json = Encoding.UTF8.GetString(payload);
            var reply = VLabelerProtocol.Handle(json, out _, out var request);

            // REP 回包：空分隔帧（MORE=1）+ 正文帧（MORE=0）。
            WriteFrame(stream, flags: 0x01, ReadOnlySpan<byte>.Empty);
            WriteFrame(stream, flags: 0x00, Encoding.UTF8.GetBytes(reply));
            stream.Flush();

            if (request is not null)
            {
                Dispatch(request);
            }
        }
    }

    private static byte[] BuildSignature()
    {
        var signature = new byte[10];
        signature[0] = 0xFF;
        signature[9] = 0x7F;
        return signature;
    }

    private static byte[] BuildGreetingRest()
    {
        var rest = new byte[54];
        rest[0] = 3; // ZMTP 3.1
        rest[1] = 1;
        Encoding.ASCII.GetBytes("NULL").CopyTo(rest, 2); // mechanism[20]
        rest[22] = 1; // as-server
        return rest;
    }

    private static byte[] BuildReady(string socketType)
    {
        var name = Encoding.ASCII.GetBytes("READY");
        var propertyName = Encoding.ASCII.GetBytes("Socket-Type");
        var value = Encoding.ASCII.GetBytes(socketType);

        var body = new byte[1 + name.Length + 1 + propertyName.Length + 4 + value.Length];
        var offset = 0;
        body[offset++] = (byte)name.Length;
        name.CopyTo(body, offset);
        offset += name.Length;
        body[offset++] = (byte)propertyName.Length;
        propertyName.CopyTo(body, offset);
        offset += propertyName.Length;
        BinaryPrimitives.WriteInt32BigEndian(body.AsSpan(offset), value.Length);
        offset += 4;
        value.CopyTo(body, offset);
        return body;
    }

    private static bool IsReady(byte[] body)
    {
        if (body.Length == 0)
        {
            return false;
        }

        var nameLength = body[0];
        return body.Length >= 1 + nameLength &&
               Encoding.ASCII.GetString(body, 1, nameLength) == "READY";
    }

    private static void HandleCommand(NetworkStream stream, byte[] body)
    {
        if (body.Length == 0)
        {
            return;
        }

        var nameLength = body[0];
        if (body.Length < 1 + nameLength)
        {
            return;
        }

        var name = Encoding.ASCII.GetString(body, 1, nameLength);
        if (name != "PING")
        {
            return;
        }

        // ZMTP 3.1 PING：命令名后跟 2 字节 TTL，再跟 context；回相同 context 的 PONG。
        var contextOffset = 1 + nameLength + 2;
        if (body.Length < contextOffset)
        {
            return;
        }

        var context = body.AsSpan(contextOffset).ToArray();
        var pongName = Encoding.ASCII.GetBytes("PONG");
        var pong = new byte[1 + pongName.Length + context.Length];
        pong[0] = (byte)pongName.Length;
        pongName.CopyTo(pong, 1);
        context.CopyTo(pong, 1 + pongName.Length);
        WriteFrame(stream, flags: 0x04, pong);
        stream.Flush();
    }

    private static bool TryReadMessage(NetworkStream stream, List<byte[]> frames, out byte firstFlags)
    {
        firstFlags = 0;
        var first = true;
        while (true)
        {
            if (!TryReadFrame(stream, out var flags, out var body))
            {
                return false;
            }

            if (first)
            {
                firstFlags = flags;
                first = false;
            }

            frames.Add(body);
            if ((flags & 0x01) == 0)
            {
                return true;
            }
        }
    }

    private static bool TryReadFrame(NetworkStream stream, out byte flags, out byte[] body)
    {
        flags = 0;
        body = [];

        var flagByte = stream.ReadByte();
        if (flagByte < 0)
        {
            return false;
        }

        flags = (byte)flagByte;
        long length;
        if ((flags & 0x02) != 0)
        {
            var lengthBytes = new byte[8];
            ReadExactly(stream, lengthBytes);
            length = BinaryPrimitives.ReadInt64BigEndian(lengthBytes);
        }
        else
        {
            var lengthByte = stream.ReadByte();
            if (lengthByte < 0)
            {
                return false;
            }

            length = (byte)lengthByte;
        }

        if (length < 0 || length > 16 * 1024 * 1024)
        {
            return false;
        }

        body = new byte[length];
        ReadExactly(stream, body);
        return true;
    }

    private static void WriteFrame(NetworkStream stream, byte flags, ReadOnlySpan<byte> body)
    {
        if (body.Length > 255)
        {
            stream.WriteByte((byte)(flags | 0x02));
            Span<byte> length = stackalloc byte[8];
            BinaryPrimitives.WriteInt64BigEndian(length, body.Length);
            stream.Write(length);
        }
        else
        {
            stream.WriteByte(flags);
            stream.WriteByte((byte)body.Length);
        }

        stream.Write(body);
    }

    private static void ReadExactly(Stream stream, Span<byte> buffer)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = stream.Read(buffer[offset..]);
            if (read <= 0)
            {
                throw new IOException("连接已关闭。");
            }

            offset += read;
        }
    }

    private void Dispatch(VLabelerOpenRequest request)
    {
        Action<VLabelerOpenRequest>? handler;
        lock (_gate)
        {
            handler = _handler;
            if (handler is null)
            {
                _pending = request;
                return;
            }
        }

        handler(request);
    }

    public void Dispose()
    {
        _running = false;
        foreach (var listener in _listeners)
        {
            listener.Stop();
        }

        _listeners.Clear();
        foreach (var thread in _threads)
        {
            thread.Join(TimeSpan.FromMilliseconds(300));
        }

        _threads.Clear();
    }
}
