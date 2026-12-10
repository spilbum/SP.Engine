using System.Net;
using System.Net.Sockets;
using SP.Engine.Client;
using SP.Engine.Runtime;
using SP.Engine.Runtime.Channel;
using SP.Engine.Runtime.Protocol;
using SP.Engine.Server;
using SP.Engine.Server.S2S;

namespace SP.Engine.Tests.Integration;

public static class TestProtocolId
{
    public const ushort TcpEchoReq = 6001;
    public const ushort TcpEchoAck = 6002;
    public const ushort UdpEchoReq = 6003;
    public const ushort UdpEchoAck = 6004;
}

[ProtocolData(TestProtocolId.TcpEchoReq)]
public partial class TestTcpEchoReq
{
    public long Seq;
    public byte[]? Data;
}

[ProtocolData(TestProtocolId.TcpEchoAck)]
public partial class TestTcpEchoAck
{
    public long Seq;
    public byte[]? Data;
}

[ProtocolData(TestProtocolId.UdpEchoReq, Channel = ChannelKind.Unreliable, Encrypt = Toggle.Off)]
public partial class TestUdpEchoReq
{
    public long Seq;
    public byte[]? Data;
}

[ProtocolData(TestProtocolId.UdpEchoAck, Channel = ChannelKind.Unreliable, Encrypt = Toggle.Off)]
public partial class TestUdpEchoAck
{
    public long Seq;
    public byte[]? Data;
}

public sealed class TestServerPeer(Session session) : PeerBase(PeerKind.User, session)
{
}

public sealed class TestServerEngine : EngineBase
{
    protected override PeerBase OnCreatePeer(Session session) => new TestServerPeer(session);

    protected override S2SPeerBase OnCreateS2SPeer(Session session, string category)
        => throw new NotSupportedException();
}

[ProtocolHandler(TestProtocolId.TcpEchoReq)]
public sealed class TestTcpEchoReqHandler : ProtocolHandlerBase<TestServerPeer, TestTcpEchoReq>
{
    protected override void ExecuteProtocol(TestServerPeer context, TestTcpEchoReq protocol)
    {
        context.Send(new TestTcpEchoAck { Seq = protocol.Seq, Data = protocol.Data });
    }
}

[ProtocolHandler(TestProtocolId.UdpEchoReq)]
public sealed class TestUdpEchoReqHandler : ProtocolHandlerBase<TestServerPeer, TestUdpEchoReq>
{
    protected override void ExecuteProtocol(TestServerPeer context, TestUdpEchoReq protocol)
    {
        context.Send(new TestUdpEchoAck { Seq = protocol.Seq, Data = protocol.Data });
    }
}

public sealed class TestClientPeer : NetPeerBase
{
    public readonly Queue<(long Seq, byte[]? Data)> TcpAcks = new();
    public readonly Queue<(long Seq, byte[]? Data)> UdpAcks = new();
    public int ErrorCount { get; private set; }

    public TestClientPeer()
    {
        Error += (_, _) => ErrorCount++;
    }
}

[ProtocolHandler(TestProtocolId.TcpEchoAck)]
public sealed class TestTcpEchoAckHandler : ProtocolHandlerBase<TestClientPeer, TestTcpEchoAck>
{
    protected override void ExecuteProtocol(TestClientPeer context, TestTcpEchoAck protocol)
    {
        context.TcpAcks.Enqueue((protocol.Seq, protocol.Data));
    }
}

[ProtocolHandler(TestProtocolId.UdpEchoAck)]
public sealed class TestUdpEchoAckHandler : ProtocolHandlerBase<TestClientPeer, TestUdpEchoAck>
{
    protected override void ExecuteProtocol(TestClientPeer context, TestUdpEchoAck protocol)
    {
        context.UdpAcks.Enqueue((protocol.Seq, protocol.Data));
    }
}

public static class TestHarness
{
    public static int GetFreeTcpPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    public static int GetFreeUdpPort()
    {
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }

    public static TestServerEngine StartServer(out int tcpPort, out int udpPort)
    {
        tcpPort = GetFreeTcpPort();
        udpPort = GetFreeUdpPort();

        var engine = EngineBuilder<TestServerEngine>.Create()
            .SetCategory("Test")
            .SetName("TestEngine")
            .Listen(tcpPort)
            .Listen(udpPort, mode: SocketMode.Udp)
            .AddAssembly(typeof(TestServerEngine).Assembly)
            .Build();

        if (!engine.Start())
            throw new InvalidOperationException("Failed to start TestServerEngine.");

        return engine;
    }

    public static TestClientPeer CreateClient(int port)
    {
        var client = NetPeerBuilder.Create()
            .WithAutoPing(true, 2)
            .AddAssembly(typeof(TestClientPeer).Assembly)
            .Build<TestClientPeer>();

        client.Connect("127.0.0.1", port);
        return client;
    }

    public static async Task WaitUntilAsync(Func<bool> condition, TestClientPeer[]? clientsToTick = null, int timeoutMs = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (clientsToTick != null)
            {
                foreach (var c in clientsToTick) c.Tick();
            }

            if (condition()) return;
            await Task.Delay(5);
        }

        throw new TimeoutException($"Condition not met within {timeoutMs}ms.");
    }
}
