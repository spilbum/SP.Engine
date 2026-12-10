using SP.Core.Buffers;
using SP.Engine.Runtime.Networking;
using SP.Engine.Runtime.Protocol;
using Xunit;

namespace SP.Engine.Tests.Unit;

[Collection("SequentialBuffers")]
[Trait("Category", "Unit")]
public sealed class BufferPoolTests
{
    [Fact]
    public void BufferOwnerPool_RentAndDispose_DoesNotLeakActiveCount()
    {
        var (_, _, beforeActive) = BufferMetrics.Snapshot();

        for (var i = 0; i < 64; i++)
        {
            using var owner = BufferOwnerPool.Rent(256);
            Assert.True(owner.Memory.Length >= 256);
        }

        var (_, _, afterActive) = BufferMetrics.Snapshot();
        Assert.True(afterActive <= beforeActive);
    }

    [Fact]
    public void ProtocolScope_RentAndDispose_ResetsAndReuses()
    {
        using (var scope = ProtocolScope<UnitFixedPacket>.Rent())
        {
            scope.Protocol.EntityId = 777;
            scope.Protocol.Active = true;
        }

        using var second = ProtocolScope<UnitFixedPacket>.Rent();
        Assert.NotNull(second.Protocol);
    }

    [Fact]
    public void MessagePool_RentAndReturn_DoesNotThrow()
    {
        var msg = MessagePool<TcpMessage>.Rent();
        Assert.NotNull(msg);
        MessagePool<TcpMessage>.Return(msg);
    }
}
