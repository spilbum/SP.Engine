using BenchmarkDotNet.Attributes;
using SP.Core.Buffers;
using SP.Engine.Runtime.Networking;
using SP.Engine.Runtime.Protocol;

namespace SP.Engine.Benchmarks.Micro.Benchmarks;

[MemoryDiagnoser]
[ThreadingDiagnoser]
public class BufferAndPoolBenchmarks
{
    [Params(128, 1024, 4096)]
    public int BufferSize { get; set; }

    private byte[] _payload = null!;
    private ByteRingBuffer _ringBuffer = null!;

    [GlobalSetup]
    public void Setup()
    {
        _payload = new byte[BufferSize];
        Random.Shared.NextBytes(_payload);
        _ringBuffer = new ByteRingBuffer(16384);

        // Warm up pools so steady-state pooled Rent/Return is measured
        using var warmBuffer = BufferOwnerPool.Rent(BufferSize);
        using var warmProto = ProtocolScope<SmallFixedPacket>.Rent();
        var warmMsg = MessagePool<TcpMessage>.Rent();
        MessagePool<TcpMessage>.Return(warmMsg);
    }

    [Benchmark(Description = "BufferOwnerPool Rent+Dispose")]
    public int BufferOwnerPool_RentDispose()
    {
        using var owner = BufferOwnerPool.Rent(BufferSize);
        return owner.Memory.Length;
    }

    [Benchmark(Baseline = true, Description = "new byte[] Allocation")]
    public int NewByteArray_Alloc()
    {
        var arr = new byte[BufferSize];
        return arr.Length;
    }

    [Benchmark(Description = "ProtocolScope<T> Rent+Dispose")]
    public int ProtocolScope_RentDispose()
    {
        using var scope = ProtocolScope<SmallFixedPacket>.Rent();
        scope.Protocol.EntityId = 1;
        return scope.Protocol.EntityId;
    }

    [Benchmark(Description = "MessagePool<TcpMessage> Rent+Return")]
    public void MessagePool_RentReturn()
    {
        var msg = MessagePool<TcpMessage>.Rent();
        MessagePool<TcpMessage>.Return(msg);
    }

    [Benchmark(Description = "ByteRingBuffer Write+Read+Advance")]
    public int ByteRingBuffer_WriteRead()
    {
        if (!_ringBuffer.TryWrite(_payload))
            return 0;

        var seg = _ringBuffer.GetReadableSegment();
        var count = seg.Count;
        _ringBuffer.AdvanceRead(count);
        return count;
    }

    [Benchmark(Description = "BufferOwnerPool MultiThread (4 Threads x 256)")]
    public void BufferOwnerPool_MultiThread_Contention()
    {
        Parallel.For(0, 4, _ =>
        {
            for (var i = 0; i < 256; i++)
            {
                using var owner = BufferOwnerPool.Rent(BufferSize);
            }
        });
    }
}
