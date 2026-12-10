using SP.Core.Fibers;
using Xunit;

namespace SP.Engine.Tests.Unit;

[Trait("Category", "Unit")]
public sealed class FiberTests
{
    [Fact]
    public async Task ThreadFiber_MultiProducerEnqueue_ExecutesAllJobs()
    {
        using var fiber = new ThreadFiber("TestThreadFiber", capacity: 8192, maxBatchSize: 128);
        const int producers = 4;
        const int perProducer = 500;
        const int total = producers * perProducer;

        var executed = 0;
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var tasks = Enumerable.Range(0, producers).Select(_ => Task.Run(() =>
        {
            for (var i = 0; i < perProducer; i++)
            {
                fiber.Enqueue(() =>
                {
                    if (Interlocked.Increment(ref executed) == total)
                        done.TrySetResult();
                });
            }
        })).ToArray();

        await Task.WhenAll(tasks);
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(total, Volatile.Read(ref executed));
    }

    [Fact]
    public async Task PoolFiber_MultiProducerEnqueue_ExecutesAllJobs()
    {
        using var fiber = new PoolFiber("TestPoolFiber", capacity: 8192, maxBatchSize: 128);
        const int producers = 4;
        const int perProducer = 500;
        const int total = producers * perProducer;

        var executed = 0;
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var tasks = Enumerable.Range(0, producers).Select(_ => Task.Run(() =>
        {
            for (var i = 0; i < perProducer; i++)
            {
                fiber.Enqueue(() =>
                {
                    if (Interlocked.Increment(ref executed) == total)
                        done.TrySetResult();
                });
            }
        })).ToArray();

        await Task.WhenAll(tasks);
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(total, Volatile.Read(ref executed));
    }
}
