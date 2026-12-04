using Common.Protocol;
using Common.Protocol.ES2EC;
using SP.Engine.Runtime.Protocol;

namespace SP.Engine.Benchmarks.Load;

[ProtocolHandler(ProtocolId.ES2EC.TcpEchoAck)]
public sealed class TcpEchoAckHandler : ProtocolHandlerBase<BenchPeer, TcpEchoAck>
{
    protected override void ExecuteProtocol(BenchPeer context, TcpEchoAck protocol)
    {
        context.OnEchoAck(protocol.SentTicks, protocol.Data?.Length ?? 0);
    }
}

[ProtocolHandler(ProtocolId.ES2EC.UdpEchoAck)]
public sealed class UdpEchoAckHandler : ProtocolHandlerBase<BenchPeer, UdpEchoAck>
{
    protected override void ExecuteProtocol(BenchPeer context, UdpEchoAck protocol)
    {
        context.OnEchoAck(protocol.SentTicks, protocol.Data?.Length ?? 0);
    }
}
