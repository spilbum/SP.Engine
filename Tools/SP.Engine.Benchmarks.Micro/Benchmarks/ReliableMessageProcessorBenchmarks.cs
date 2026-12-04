using BenchmarkDotNet.Attributes;
using SP.Core.Buffers;
using SP.Engine.Runtime.Networking;

namespace SP.Engine.Benchmarks.Micro.Benchmarks;

[MemoryDiagnoser]
public class ReliableMessageProcessorBenchmarks
{
    [Params(256, 1024, 2048)]
    public int InFlightLimit { get; set; }

    private ReliableMessageProcessor _sendProcessor = null!;
    private ReliableMessageProcessor _inOrderRecvProcessor = null!;
    private ReliableMessageProcessor _outOfOrderRecvProcessor = null!;
    private ReliableMessageProcessor _retransmitProcessor = null!;

    private List<TcpMessage> _reusableList = null!;
    private uint _inOrderSeq;
    private uint _outOfOrderBaseSeq;

    [GlobalSetup]
    public void Setup()
    {
        _reusableList = new List<TcpMessage>(64);

        _sendProcessor = ReliableMessageProcessor.CreateBuilder()
            .SetInFlightLimit(InFlightLimit)
            .SetRetransmitPolicy(maxCount: 3, timeoutMs: 500)
            .Build();

        _inOrderRecvProcessor = ReliableMessageProcessor.CreateBuilder()
            .SetInFlightLimit(InFlightLimit)
            .SetMaxOutOfOrderCount(128)
            .Build();

        _outOfOrderRecvProcessor = ReliableMessageProcessor.CreateBuilder()
            .SetInFlightLimit(InFlightLimit)
            .SetMaxOutOfOrderCount(128)
            .Build();

        _retransmitProcessor = ReliableMessageProcessor.CreateBuilder()
            .SetInFlightLimit(InFlightLimit)
            .SetRetransmitPolicy(maxCount: 1000, timeoutMs: 60_000)
            .SetRtoConfig(maxRetransmitPerTick: 4)
            .Build();

        // Fill half of the retransmit window to measure PrepareRetransmissions scan cost
        var fillCount = InFlightLimit / 2;
        for (var i = 0; i < fillCount; i++)
        {
            var msg = CreateDummyTcpMessage(sequenceNumber: 0, payloadSize: 64);
            if (_retransmitProcessor.RegisterInFlight(msg, out var inFlight))
            {
                inFlight.Dispose();
            }
            msg.Dispose();
        }

        _inOrderSeq = 1;
        _outOfOrderBaseSeq = 1;
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _sendProcessor.Dispose();
        _inOrderRecvProcessor.Dispose();
        _outOfOrderRecvProcessor.Dispose();
        _retransmitProcessor.Dispose();
    }

    private static TcpMessage CreateDummyTcpMessage(uint sequenceNumber, int payloadSize)
    {
        var totalSize = TcpHeader.ByteSize + payloadSize;
        var buffer = BufferOwnerPool.Rent(totalSize);
        var header = new TcpHeader(HeaderFlags.None, sequenceNumber, protocolId: 1001, payloadLength: payloadSize);
        header.WriteTo(buffer.Memory.Span[..TcpHeader.ByteSize]);

        var msg = MessagePool<TcpMessage>.Rent();
        msg.Initialize(header, buffer);
        return msg;
    }

    [Benchmark(Description = "RegisterInFlight + AcknowledgeInFlight")]
    public void SendWindow_RegisterAndAcknowledge()
    {
        var msg = CreateDummyTcpMessage(sequenceNumber: 0, payloadSize: 64);
        if (_sendProcessor.RegisterInFlight(msg, out var inFlight))
        {
            var seq = inFlight.SequenceNumber;
            inFlight.Dispose();
            _sendProcessor.AcknowledgeInFlight(seq + 1);
        }
        msg.Dispose();
    }

    [Benchmark(Description = "ReceiveIngestMessage (In-Order Fast Path)")]
    public int Receive_InOrder_FastPath()
    {
        _reusableList.Clear();
        var msg = CreateDummyTcpMessage(_inOrderSeq++, payloadSize: 64);
        _inOrderRecvProcessor.ReceiveIngestMessage(msg, _reusableList);

        var count = _reusableList.Count;
        for (var i = 0; i < count; i++)
        {
            _reusableList[i].Dispose();
        }
        return count;
    }

    [Benchmark(Description = "ReceiveIngestMessage (4-Packet Out-of-Order Burst)")]
    public int Receive_OutOfOrder_Burst4()
    {
        var baseSeq = _outOfOrderBaseSeq;
        _outOfOrderBaseSeq += 4;

        var totalDelivered = 0;

        // Arrive in reverse order: base+3, base+2, base+1, then base
        for (var offset = 3; offset >= 0; offset--)
        {
            _reusableList.Clear();
            var msg = CreateDummyTcpMessage(baseSeq + (uint)offset, payloadSize: 64);
            _outOfOrderRecvProcessor.ReceiveIngestMessage(msg, _reusableList);

            for (var i = 0; i < _reusableList.Count; i++)
            {
                _reusableList[i].Dispose();
                totalDelivered++;
            }
        }

        return totalDelivered;
    }

    [Benchmark(Description = "PrepareRetransmissions (Half-Full Window Scan)")]
    public int PrepareRetransmissions_HalfFullScan()
    {
        _reusableList.Clear();
        var exhausted = _retransmitProcessor.PrepareRetransmissions(_reusableList);
        exhausted?.Dispose();

        var count = _reusableList.Count;
        for (var i = 0; i < count; i++)
        {
            _reusableList[i].Dispose();
        }
        return count;
    }
}
