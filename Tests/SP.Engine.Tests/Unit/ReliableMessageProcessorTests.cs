using SP.Core.Buffers;
using SP.Engine.Runtime.Networking;
using Xunit;

namespace SP.Engine.Tests.Unit;

[Collection("SequentialBuffers")]
[Trait("Category", "Unit")]
public sealed class ReliableMessageProcessorTests
{
    private static TcpMessage CreateTcpMessage(uint seq, int payloadSize = 32)
    {
        var buf = BufferOwnerPool.Rent(TcpHeader.ByteSize + payloadSize);
        var header = new TcpHeader(HeaderFlags.None, seq, protocolId: 1000, payloadLength: payloadSize);
        header.WriteTo(buf.Memory.Span[..TcpHeader.ByteSize]);

        var msg = MessagePool<TcpMessage>.Rent();
        msg.Initialize(header, buf);
        return msg;
    }

    [Fact]
    public void RegisterInFlight_RespectsInFlightLimit_AndReleasesOnAcknowledge()
    {
        using var processor = ReliableMessageProcessor.CreateBuilder()
            .SetInFlightLimit(4)
            .Build();

        // InFlightLimit=4 allows seq 1..4 (seq - unaSeq < 4 where unaSeq=1)
        for (var i = 0; i < 4; i++)
        {
            using var msg = CreateTcpMessage(0);
            Assert.True(processor.RegisterInFlight(msg, out _));
        }

        using (var overflowMsg = CreateTcpMessage(0))
        {
            Assert.False(processor.RegisterInFlight(overflowMsg, out _));
        }

        // Ack seq 1..4 -> nextExpectedSeq = 5
        processor.AcknowledgeInFlight(5);

        using var afterAckMsg = CreateTcpMessage(0);
        Assert.True(processor.RegisterInFlight(afterAckMsg, out var newInFlight));
        Assert.Equal((uint)5, newInFlight.SequenceNumber);
    }

    [Fact]
    public void ReceiveIngestMessage_OutOfOrderAndDuplicate_ReordersCorrectly()
    {
        using var processor = ReliableMessageProcessor.CreateBuilder()
            .SetMaxOutOfOrderCount(16)
            .Build();

        var delivered = new List<TcpMessage>();

        // Seq 3 arrives early -> Buffered
        Assert.Equal(ReceiveIngestResult.Buffered, processor.ReceiveIngestMessage(CreateTcpMessage(3), delivered));
        Assert.Empty(delivered);

        // Seq 2 arrives early -> Buffered
        Assert.Equal(ReceiveIngestResult.Buffered, processor.ReceiveIngestMessage(CreateTcpMessage(2), delivered));
        Assert.Empty(delivered);

        // Duplicate Seq 2 -> Duplicate
        var dup = CreateTcpMessage(2);
        Assert.Equal(ReceiveIngestResult.Duplicate, processor.ReceiveIngestMessage(dup, delivered));
        dup.Dispose();

        // Seq 1 arrives -> delivers 1, 2, 3 in order
        Assert.Equal(ReceiveIngestResult.Success, processor.ReceiveIngestMessage(CreateTcpMessage(1), delivered));
        Assert.Equal(3, delivered.Count);
        Assert.Equal((uint)1, delivered[0].SequenceNumber);
        Assert.Equal((uint)2, delivered[1].SequenceNumber);
        Assert.Equal((uint)3, delivered[2].SequenceNumber);
        Assert.Equal((uint)4, processor.NextExpectedSeq);

        foreach (var m in delivered) m.Dispose();
    }

    [Fact]
    public async Task PrepareRetransmissions_ExhaustsAfterMaxAttempts()
    {
        using var processor = ReliableMessageProcessor.CreateBuilder()
            .SetInFlightLimit(16)
            .SetRetransmitPolicy(maxCount: 1, timeoutMs: 20)
            .SetRtoConfig(maxRetransmitPerTick: 4)
            .Build();

        using (var msg = CreateTcpMessage(0))
        {
            Assert.True(processor.RegisterInFlight(msg, out _));
        }

        var retries = new List<TcpMessage>();

        await Task.Delay(35);
        var exhausted1 = processor.PrepareRetransmissions(retries);
        Assert.Null(exhausted1);
        Assert.Single(retries);
        foreach (var m in retries) m.Dispose();
        retries.Clear();

        // RtoEstimator minimum RTO is 200ms -> wait for second timeout to hit maxCount=1 exhaustion
        await Task.Delay(230);
        var exhausted2 = processor.PrepareRetransmissions(retries);
        Assert.NotNull(exhausted2);
        Assert.Equal((uint)1, exhausted2!.SequenceNumber);
    }
}
