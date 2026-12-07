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

    public bool TryAcquireInFlight(int maxInFlight)
    {
        while (true)
        {
            var current = Volatile.Read(ref _inFlight);
            if (current >= maxInFlight) return false;
            if (Interlocked.CompareExchange(ref _inFlight, current + 1, current) == current)
                return true;
        }
    }

    public void ReleaseInFlight()
    {
        while (true)
        {
            var current = Volatile.Read(ref _inFlight);
            if (current <= 0) return;
            if (Interlocked.CompareExchange(ref _inFlight, current - 1, current) == current)
                return;
        }
    }

    public bool SendTcpEcho(byte[] payload)
    {
        var ok = Send(new TcpEchoReq
        {
            SentTicks = Stopwatch.GetTimestamp(),
            Data = payload
        });

        if (ok)
            _metrics?.RecordSent(payload.Length);
        else
            _metrics?.RecordSendFailed();

        return ok;
    }

    public bool SendUdpEcho(byte[] payload)
    {
        var ok = Send(new UdpEchoReq
        {
            SentTicks = Stopwatch.GetTimestamp(),
            Data = payload
        });

        if (ok)
            _metrics?.RecordSent(payload.Length);
        else
            _metrics?.RecordSendFailed();

        return ok;
    }

    internal void OnEchoAck(long sentTicks, int payloadLength)
    {
        _metrics?.RecordReceived(sentTicks, payloadLength);
        ReleaseInFlight();
        _onAckCallback?.Invoke(this);
    }
}
