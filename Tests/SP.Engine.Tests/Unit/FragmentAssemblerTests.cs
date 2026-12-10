using SP.Core.Buffers;
using SP.Engine.Runtime.Networking;
using Xunit;

namespace SP.Engine.Tests.Unit;

[Collection("SequentialBuffers")]
[Trait("Category", "Unit")]
public sealed class FragmentAssemblerTests
{
    [Fact]
    public void TryProcessFragment_ReverseOrder4Fragments_ReassemblesFullPayload()
    {
        using var assembler = new FragmentAssembler(cleanupTimeoutSec: 5, pendingMessageThreshold: 64, maxPayloadLength: 8192);

        var fullPayload = new byte[400];
        for (var i = 0; i < fullPayload.Length; i++) fullPayload[i] = (byte)(i & 0xFF);

        const byte totalFragments = 4;
        const int chunkSize = 100;
        const uint fragId = 42;

        UdpMessage? assembled = null;
        for (int idx = totalFragments - 1; idx >= 0; idx--)
        {
            var totalFragPayload = FragmentHeader.ByteSize + chunkSize;
            var buf = BufferOwnerPool.Rent(UdpHeader.ByteSize + totalFragPayload);
            var span = buf.Memory.Span;

            var udpHeader = new UdpHeader(HeaderFlags.None, sessionId: 99, protocolId: 2001, fragmented: 1, payloadLength: totalFragPayload);
            udpHeader.WriteTo(span[..UdpHeader.ByteSize]);

            var fragHeader = new FragmentHeader(fragId, (byte)idx, totalFragments);
            fragHeader.WriteTo(span.Slice(UdpHeader.ByteSize, FragmentHeader.ByteSize));

            fullPayload.AsSpan(idx * chunkSize, chunkSize).CopyTo(span.Slice(UdpHeader.ByteSize + FragmentHeader.ByteSize, chunkSize));

            var done = assembler.TryProcessFragment(udpHeader, buf, out var msg);
            if (idx > 0)
            {
                Assert.False(done);
                Assert.Null(msg);
            }
            else
            {
                Assert.True(done);
                assembled = msg;
            }
        }

        Assert.NotNull(assembled);
        using (assembled)
        {
            Assert.Equal((ushort)2001, assembled!.Id);
            Assert.Equal(fullPayload.Length, assembled.PayloadLength);
            Assert.True(assembled.TryGetBuffer(out var mem));
            Assert.Equal(fullPayload, mem.Span.Slice(UdpHeader.ByteSize, fullPayload.Length).ToArray());
        }
    }

    [Fact]
    public void Cleanup_ExpiredIncompleteFragment_ReleasesBuffers()
    {
        using var assembler = new FragmentAssembler(cleanupTimeoutSec: 0, pendingMessageThreshold: 64, maxPayloadLength: 4096);

        var totalFragPayload = FragmentHeader.ByteSize + 64;
        var buf = BufferOwnerPool.Rent(UdpHeader.ByteSize + totalFragPayload);
        var span = buf.Memory.Span;

        var udpHeader = new UdpHeader(HeaderFlags.None, sessionId: 1, protocolId: 2001, fragmented: 1, payloadLength: totalFragPayload);
        udpHeader.WriteTo(span[..UdpHeader.ByteSize]);
        new FragmentHeader(fragId: 777, index: 0, totalCount: 3).WriteTo(span.Slice(UdpHeader.ByteSize, FragmentHeader.ByteSize));

        Assert.False(assembler.TryProcessFragment(udpHeader, buf, out _));

        // cleanupTimeoutSec=0 -> immediate cleanup
        assembler.Cleanup();
    }
}
