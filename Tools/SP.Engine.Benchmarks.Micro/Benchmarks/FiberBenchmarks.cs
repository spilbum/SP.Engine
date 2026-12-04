using BenchmarkDotNet.Attributes;
using SP.Core.Fibers;

namespace SP.Engine.Benchmarks.Micro.Benchmarks;

[MemoryDiagnoser]
[ThreadingDiagnoser]
public class FiberBenchmarks
{
    [Params(100, 1000)]
    public int JobCount { get; set; }

    private ThreadFiber _threadFiber = null!;
    private PoolFiber _poolFiber = null!;
    private BatchQueue<IWorkJob> _batchQueue = null!;
    private IWorkJob[] _dequeueBuffer = null!;
    private ManualResetEventSlim _doneEvent = null!;
    private CounterBox _counter = null!;

    [GlobalSetup]
    public void Setup()
    {
        _threadFiber = new ThreadFiber("BenchThreadFiber", capacity: 8192, maxBatchSize: 256);
        _poolFiber = new PoolFiber("BenchPoolFiber", capacity: 8192, maxBatchSize: 256);
        _batchQueue = new BatchQueue<IWorkJob>(8192);
        _dequeueBuffer = new IWorkJob[256];
        _doneEvent = new ManualResetEventSlim(false);
        _counter = new CounterBox();
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _threadFiber.Dispose();
        _poolFiber.Dispose();
        _batchQueue.Dispose();
        _doneEvent.Dispose();
    }

    [Benchmark(Description = "BatchQueue Enqueue+DequeueBatch")]
    public int BatchQueue_EnqueueDequeueBatch()
    {
        var completed = 0;
        for (var i = 0; i < JobCount; i++)
        {
            var job = WorkJob.From(static (int _) => { }, i);
            _batchQueue.TryEnqueue(job);
        }

        while (completed < JobCount)
        {
            var count = _batchQueue.DequeueBatch(_dequeueBuffer);
            for (var i = 0; i < count; i++)
            {
                _dequeueBuffer[i].Execute();
                _dequeueBuffer[i].Dispose();
                completed++;
            }
        }

        return completed;
    }

    [Benchmark(Description = "ThreadFiber Enqueue+Drain")]
    public int ThreadFiber_EnqueueAndDrain()
    {
        _doneEvent.Reset();
        Volatile.Write(ref _counter.Remaining, JobCount);

        for (var i = 0; i < JobCount; i++)
        {
            _threadFiber.Enqueue(static (evt, counter) =>
            {
                if (Interlocked.Decrement(ref counter.Remaining) == 0)
                    evt.Set();
            }, _doneEvent, _counter);
        }

        _doneEvent.Wait();
        return JobCount;
    }

    [Benchmark(Description = "PoolFiber Enqueue+Drain")]
    public int PoolFiber_EnqueueAndDrain()
    {
        _doneEvent.Reset();
        Volatile.Write(ref _counter.Remaining, JobCount);

        for (var i = 0; i < JobCount; i++)
        {
            _poolFiber.Enqueue(static (evt, counter) =>
            {
                if (Interlocked.Decrement(ref counter.Remaining) == 0)
                    evt.Set();
            }, _doneEvent, _counter);
        }

        _doneEvent.Wait();
        return JobCount;
    }

    private sealed class CounterBox
    {
        public int Remaining;
    }
}
