using System.Diagnostics;
using Common.Protocol.EC2ES;
using SP.Engine.Client;

namespace SP.Engine.Benchmarks.Load;

public sealed class BenchPeer : NetPeerBase
{
    private BenchMetrics? _metrics;
    private Action<BenchPeer>? _onAckCallback;
    private int _inFlight;

    public void Configure(BenchMetrics metrics, Action<BenchPeer>? onAckCallback = null)
    {
        _metrics = metrics;
        _onAckCallback = onAckCallback;

        Error += (_, _) => _metrics?.RecordError();
    }

    public bool TryMarkInFlight()
        => Interlocked.CompareExchange(ref _inFlight, 1, 0) == 0;

    public void SendTcpEcho(byte[] payload)
    {
        Send(new TcpEchoReq
        {
            SentTicks = Stopwatch.GetTimestamp(),
            Data = payload
        });
        _metrics?.RecordSent(payload.Length);
    }

    public void SendUdpEcho(byte[] payload)
    {
        Send(new UdpEchoReq
        {
            SentTicks = Stopwatch.GetTimestamp(),
            Data = payload
        });
        _metrics?.RecordSent(payload.Length);
    }

    internal void OnEchoAck(long sentTicks, int payloadLength)
    {
        _metrics?.RecordReceived(sentTicks, payloadLength);
        Interlocked.Exchange(ref _inFlight, 0);
        _onAckCallback?.Invoke(this);
    }
}
