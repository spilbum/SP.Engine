using System.Net.Sockets;
using Xunit;

namespace SP.Engine.Tests.Integration;

[CollectionDefinition("Integration", DisableParallelization = true)]
public sealed class IntegrationCollection { }

[Collection("Integration")]
[Trait("Category", "Integration")]
public sealed class EngineIntegrationTests
{
    [Fact]
    public async Task TcpAndUdpEcho_Roundtrip_Succeeds()
    {
        using var server = TestHarness.StartServer(out var tcpPort, out _);
        using var client = TestHarness.CreateClient(tcpPort);
        var clients = new[] { client };

        try
        {
            await TestHarness.WaitUntilAsync(() => client.IsConnected, clients);

            var tcpPayload = new byte[128];
            for (var i = 0; i < tcpPayload.Length; i++) tcpPayload[i] = (byte)i;
            Assert.True(client.Send(new TestTcpEchoReq { Seq = 1, Data = tcpPayload }));

            await TestHarness.WaitUntilAsync(() => client.TcpAcks.Count == 1, clients);
            var tcpAck = client.TcpAcks.Dequeue();
            Assert.Equal(1, tcpAck.Seq);
            Assert.Equal(tcpPayload, tcpAck.Data);

            // Wait for UDP handshake to complete, then send UDP echo
            var udpPayload = new byte[128];
            for (var i = 0; i < udpPayload.Length; i++) udpPayload[i] = (byte)(255 - i);
            Assert.True(client.Send(new TestUdpEchoReq { Seq = 2, Data = udpPayload }));

            await TestHarness.WaitUntilAsync(() => client.UdpAcks.Count == 1, clients);
            var udpAck = client.UdpAcks.Dequeue();
            Assert.Equal(2, udpAck.Seq);
            Assert.Equal(udpPayload, udpAck.Data);
            Assert.Equal(0, client.ErrorCount);
        }
        finally
        {
            client.Close();
            await TestHarness.WaitUntilAsync(() => server.SessionsSource.Length == 0, clients);
            server.Stop();
        }
    }

    [Fact]
    public async Task UdpLargePayload_Fragmentation_Roundtrip_Succeeds()
    {
        using var server = TestHarness.StartServer(out var tcpPort, out _);
        using var client = TestHarness.CreateClient(tcpPort);
        var clients = new[] { client };

        try
        {
            await TestHarness.WaitUntilAsync(() => client.IsConnected, clients);

            // Allow UDP handshake to finish (<= ~1s on loopback)
            await Task.Delay(100);
            for (var i = 0; i < 20; i++) { client.Tick(); await Task.Delay(10); }

            var largePayload = new byte[4096];
            for (var i = 0; i < largePayload.Length; i++) largePayload[i] = (byte)(i % 251);

            Assert.True(client.Send(new TestUdpEchoReq { Seq = 99, Data = largePayload }));

            await TestHarness.WaitUntilAsync(() => client.UdpAcks.Count == 1, clients);
            var ack = client.UdpAcks.Dequeue();
            Assert.Equal(99, ack.Seq);
            Assert.Equal(largePayload, ack.Data);
        }
        finally
        {
            client.Close();
            await TestHarness.WaitUntilAsync(() => server.SessionsSource.Length == 0, clients);
            server.Stop();
        }
    }

    [Fact]
    public async Task UnauthenticatedClient_Disconnect_CleansUpSession()
    {
        using var server = TestHarness.StartServer(out var tcpPort, out _);

        try
        {
            using (var rawClient = new TcpClient())
            {
                await rawClient.ConnectAsync("127.0.0.1", tcpPort);
                await TestHarness.WaitUntilAsync(() => server.SessionsSource.Length == 1);
            }

            // Raw socket closed without sending SessionAuthReq -> server must remove session
            await TestHarness.WaitUntilAsync(() => server.SessionsSource.Length == 0);
            Assert.Empty(server.SessionsSource);
        }
        finally
        {
            server.Stop();
        }
    }

    [Fact]
    public async Task SeamlessResumption_Reconnect_SucceedsWithoutError()
    {
        using var server = TestHarness.StartServer(out var tcpPort, out _);
        using var client = TestHarness.CreateClient(tcpPort);
        var clients = new[] { client };

        try
        {
            await TestHarness.WaitUntilAsync(() => client.IsConnected, clients);

            Assert.True(client.Send(new TestTcpEchoReq { Seq = 10, Data = new byte[] { 1, 2, 3 } }));
            await TestHarness.WaitUntilAsync(() => client.TcpAcks.Count == 1, clients);
            client.TcpAcks.Clear();

            // Force drop TCP connection and trigger Seamless Resumption
            client.Test_Reconnect();
            await TestHarness.WaitUntilAsync(() => !client.IsConnected, clients);
            await TestHarness.WaitUntilAsync(() => client.IsConnected, clients, timeoutMs: 10_000);

            Assert.True(client.Send(new TestTcpEchoReq { Seq = 20, Data = new byte[] { 4, 5, 6 } }));
            await TestHarness.WaitUntilAsync(() => client.TcpAcks.Count == 1, clients);

            var ack = client.TcpAcks.Dequeue();
            Assert.Equal(20, ack.Seq);
            Assert.Equal(new byte[] { 4, 5, 6 }, ack.Data);
            Assert.Equal(0, client.ErrorCount);
        }
        finally
        {
            client.Close();
            await TestHarness.WaitUntilAsync(() => server.SessionsSource.Length == 0, clients);
            server.Stop();
        }
    }

    [Fact]
    public async Task MultipleClients_ConnectEchoAndClose_ReleasesAllSessions()
    {
        const int clientCount = 20;
        using var server = TestHarness.StartServer(out var tcpPort, out _);
        var clients = Enumerable.Range(0, clientCount)
            .Select(_ => TestHarness.CreateClient(tcpPort))
            .ToArray();

        try
        {
            await TestHarness.WaitUntilAsync(() => clients.All(c => c.IsConnected), clients, timeoutMs: 10_000);

            foreach (var c in clients)
            {
                for (var s = 1; s <= 5; s++)
                {
                    Assert.True(c.Send(new TestTcpEchoReq { Seq = s, Data = new byte[] { (byte)s } }));
                }
            }

            await TestHarness.WaitUntilAsync(() => clients.All(c => c.TcpAcks.Count == 5), clients, timeoutMs: 10_000);
            Assert.All(clients, c => Assert.Equal(0, c.ErrorCount));
        }
        finally
        {
            foreach (var c in clients) c.Close();
            await TestHarness.WaitUntilAsync(() => server.SessionsSource.Length == 0, clients, timeoutMs: 10_000);
            foreach (var c in clients) c.Dispose();
            server.Stop();
        }
    }
}
