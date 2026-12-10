using SP.Core.Buffers;
using SP.Engine.Runtime.Networking;
using Xunit;

namespace SP.Engine.Tests.Unit;

[Collection("SequentialBuffers")]
[Trait("Category", "Unit")]
public sealed class RingBufferTests
{
    [Fact]
    public void ByteRingBuffer_WrapAround_WriteAndRead_PreservesBytes()
    {
        var ring = new ByteRingBuffer(64);
        var chunk1 = new byte[48];
        var chunk2 = new byte[32];
        for (var i = 0; i < chunk1.Length; i++) chunk1[i] = (byte)(i + 1);
        for (var i = 0; i < chunk2.Length; i++) chunk2[i] = (byte)(100 + i);

        Assert.True(ring.TryWrite(chunk1));
        var seg1 = ring.GetReadableSegment();
        Assert.Equal(48, seg1.Count);
        ring.AdvanceRead(48);
        Assert.Equal(0, ring.Size);

        // Now head=48, tail=48 -> writing 32 bytes wraps around 64-byte boundary
        Assert.True(ring.TryWrite(chunk2));
        Assert.Equal(32, ring.Size);

        var collected = new List<byte>();
        while (ring.Size > 0)
        {
            var seg = ring.GetReadableSegment();
            collected.AddRange(seg.AsSpan().ToArray());
            ring.AdvanceRead(seg.Count);
        }

        Assert.Equal(chunk2, collected.ToArray());
    }

    [Fact]
    public void MessageReadBuffer_PartialAndFullPackets_HandlesNeedMoreData()
    {
        var readBuffer = new MessageReadBuffer(256);
        var payload = new byte[] { 10, 20, 30, 40, 50 };
        var frame = new byte[TcpHeader.ByteSize + payload.Length];

        var header = new TcpHeader(HeaderFlags.None, sequenceNumber: 7, protocolId: 1000, payloadLength: payload.Length);
        header.WriteTo(frame.AsSpan(0, TcpHeader.ByteSize));
        payload.CopyTo(frame.AsSpan(TcpHeader.ByteSize));

        // Write partial frame (first 8 bytes < TcpHeader.ByteSize)
        Assert.True(readBuffer.TryWrite(frame.AsSpan(0, 8)));
        Assert.Equal(MessageReadResult.NeedMoreData, readBuffer.TryRead(1024, out _, out _));

        // Write remaining bytes
        Assert.True(readBuffer.TryWrite(frame.AsSpan(8)));
        var result = readBuffer.TryRead(1024, out var parsedHeader, out var owner);

        Assert.Equal(MessageReadResult.Success, result);
        using (owner)
        {
            Assert.Equal((uint)7, parsedHeader.SequenceNumber);
            Assert.Equal((ushort)1000, parsedHeader.ProtocolId);
            Assert.Equal(payload.Length, parsedHeader.PayloadLength);
            Assert.Equal(payload, owner.Memory.Span.Slice(TcpHeader.ByteSize, payload.Length).ToArray());
        }
    }

    [Fact]
    public void MessageReadBuffer_CorruptedPayloadLength_ReturnsCorruptedPayload()
    {
        var readBuffer = new MessageReadBuffer(256);
        var frame = new byte[TcpHeader.ByteSize];
        var header = new TcpHeader(HeaderFlags.None, sequenceNumber: 1, protocolId: 1000, payloadLength: 999999);
        header.WriteTo(frame);

        Assert.True(readBuffer.TryWrite(frame));
        var result = readBuffer.TryRead(maxPayloadLength: 65536, out _, out _);

        Assert.Equal(MessageReadResult.CorruptedPayload, result);
    }
}
