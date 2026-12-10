using System.Diagnostics;
using System.Net.Sockets;
using Common.Protocol.EC2ES;
using SP.Engine.Client;

namespace SP.Engine.Benchmarks.Load;

public sealed class LoadRunner
{
    private readonly BenchOptions _options;
    private readonly BenchMetrics _metrics = new();
    private readonly byte[] _payload;

    public LoadRunner(BenchOptions options)
    {
        _options = options;
        _payload = new byte[options.PayloadSize];
        for (var i = 0; i < _payload.Length; i++)
        {
            _payload[i] = (byte)(i & 0xFF);
        }
    }

    public async Task<int> RunAsync(CancellationToken ct)
    {
        Console.WriteLine($"Waiting for {_options.Host}:{_options.Port}...");
        if (!await WaitForServerAsync(ct))
        {
            await Console.Error.WriteLineAsync($"Timed out waiting for {_options.Host}:{_options.Port}");
            return 1;
        }

        Console.WriteLine($"Connecting {_options.Connections} peers...");
        var peers = await ConnectPeersAsync(ct);
        if (peers.Count == 0)
        {
            await Console.Error.WriteLineAsync("No peers connected.");
            return 1;
        }

        Console.WriteLine($"Connected {peers.Count}/{_options.Connections} peers. Starting benchmark...");

        using var runCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var workers = StartWorkers(peers, runCts.Token);

        try
        {
            if (_options.WarmupSeconds > 0)
            {
                Console.WriteLine($"Warmup for {_options.WarmupSeconds}s...");
                await Task.Delay(TimeSpan.FromSeconds(_options.WarmupSeconds), ct);
            }

            Console.WriteLine($"Measuring for {_options.DurationSeconds}s...");
            _metrics.StartRecording();
            var measureStart = Stopwatch.GetTimestamp();

            var prevRecv = 0L;
            var prevSent = 0L;
            var prevFail = 0L;
            for (var sec = 1; sec <= _options.DurationSeconds; sec++)
            {
                await Task.Delay(1000, ct);
                var snap = _metrics.ConsumeInterval(sec);
                var deltaSent = snap.SentPackets - prevSent;
                var deltaRecv = snap.ReceivedPackets - prevRecv;
                var deltaFail = snap.SendFailed - prevFail;
                prevSent = snap.SentPackets;
                prevRecv = snap.ReceivedPackets;
                prevFail = snap.SendFailed;

                Console.WriteLine(
                    $"[{sec,3}s/{_options.DurationSeconds}s] Sent: {deltaSent,7:N0}/s | Recv: {deltaRecv,7:N0}/s | P50: {snap.IntervalP50Ms,6:F2}ms | P99: {snap.IntervalP99Ms,6:F2}ms | Fail: {deltaFail} | Err: {snap.Errors}");
            }

            _metrics.StopRecording();
            var actualSeconds = (Stopwatch.GetTimestamp() - measureStart) / (double)Stopwatch.Frequency;
            var report = _metrics.BuildFinalReport(_options, actualSeconds);

            Console.WriteLine();
            Console.WriteLine(report.ToMarkdown());
            report.SaveTo(_options.OutputDir);
            return 0;
        }
        finally
        {
            await runCts.CancelAsync();
            await Task.WhenAll(workers);
            foreach (var peer in peers)
            {
                peer.Close();
            }
        }
    }

    private async Task<bool> WaitForServerAsync(CancellationToken ct)
    {
        var deadline = DateTime.UtcNow.AddSeconds(_options.ConnectTimeoutSeconds);
        while (DateTime.UtcNow < deadline && !ct.IsCancellationRequested)
        {
            try
            {
                using var tcp = new TcpClient();
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeoutCts.CancelAfter(1000);
                await tcp.ConnectAsync(_options.Host, _options.Port, timeoutCts.Token);
                return true;
            }
            catch
            {
                await Task.Delay(500, ct);
            }
        }

        return false;
    }

    private async Task<List<BenchPeer>> ConnectPeersAsync(CancellationToken ct)
    {
        var peers = new List<BenchPeer>(_options.Connections);
        for (var i = 0; i < _options.Connections; i++)
        {
            var peer = NetPeerBuilder.Create()
                .WithAutoPing(true, 5)
                .AddAssembly(typeof(TcpEchoReq).Assembly)
                .WithEntryAssembly()
                .Build<BenchPeer>();

            peer.Configure(_metrics);
            peer.Connect(_options.Host, _options.Port);
            peers.Add(peer);

            if ((i + 1) % _options.ConnectBatchSize == 0 && _options.ConnectBatchDelayMs > 0)
            {
                await Task.Delay(_options.ConnectBatchDelayMs, ct);
            }
        }

        var deadline = DateTime.UtcNow.AddSeconds(_options.ConnectTimeoutSeconds);
        while (DateTime.UtcNow < deadline && !ct.IsCancellationRequested)
        {
            var connected = 0;
            foreach (var peer in peers)
            {
                peer.Tick();
                if (peer.IsConnected) connected++;
            }

            if (connected == peers.Count) break;
            await Task.Delay(10, ct);
        }

        var connectedPeers = new List<BenchPeer>(peers.Count);
        foreach (var peer in peers)
        {
            if (peer.IsConnected)
                connectedPeers.Add(peer);
            else
                peer.Close();
        }

        return connectedPeers;
    }

    private List<Task> StartWorkers(List<BenchPeer> peers, CancellationToken ct)
    {
        var workerCount = Math.Min(Environment.ProcessorCount, Math.Max(1, peers.Count));
        var workers = new List<Task>(workerCount);
        var baseRate = _options.TargetPps / workerCount;
        var remainderRate = _options.TargetPps % workerCount;

        for (var w = 0; w < workerCount; w++)
        {
            var slice = new List<BenchPeer>();
            for (var i = w; i < peers.Count; i += workerCount)
            {
                slice.Add(peers[i]);
            }

            var workerRate = _options.TargetPps > 0
                ? baseRate + (w < remainderRate ? 1 : 0)
                : 0;

            workers.Add(Task.Factory.StartNew(
                () => WorkerLoop(slice, workerRate, ct),
                ct,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default));
        }

        return workers;
    }

    private void WorkerLoop(List<BenchPeer> peers, int workerTargetPps, CancellationToken ct)
    {
        var peerIdx = 0;
        var isOpenLoop = _options.TargetPps > 0;
        var ticksPerPacket = isOpenLoop && workerTargetPps > 0
            ? (double)Stopwatch.Frequency / workerTargetPps
            : 0;
        var nextSendTick = (double)Stopwatch.GetTimestamp();
        var closedMaxInFlight = _options.MaxInFlight > 0 ? _options.MaxInFlight : 1;
        var closedBurstPerTick = Math.Min(closedMaxInFlight, 8);

        while (!ct.IsCancellationRequested)
        {
            for (var i = 0; i < peers.Count; i++)
            {
                peers[i].Tick();
            }

            if (isOpenLoop)
            {
                if (workerTargetPps > 0)
                {
                    var now = Stopwatch.GetTimestamp();
                    var burstCap = 64;
                    while (now >= nextSendTick && burstCap-- > 0)
                    {
                        var peer = peers[peerIdx];
                        peerIdx = (peerIdx + 1) % peers.Count;
                        if (peer.IsConnected)
                        {
                            if (_options.MaxInFlight > 0)
                            {
                                if (peer.TryAcquireInFlight(_options.MaxInFlight))
                                {
                                    if (!SendEcho(peer))
                                        peer.ReleaseInFlight();
                                }
                                else
                                {
                                    _metrics.RecordSendFailed();
                                }
                            }
                            else
                            {
                                SendEcho(peer);
                            }
                        }
                        nextSendTick += ticksPerPacket;
                    }
                }
            }
            else
            {
                // Pipelined closed-loop: keep up to closedMaxInFlight packets per peer
                for (var i = 0; i < peers.Count; i++)
                {
                    var peer = peers[i];
                    if (!peer.IsConnected) continue;

                    for (var b = 0; b < closedBurstPerTick; b++)
                    {
                        if (!peer.TryAcquireInFlight(closedMaxInFlight)) break;
                        if (!SendEcho(peer))
                        {
                            peer.ReleaseInFlight();
                            break;
                        }
                    }
                }
            }

            Thread.Yield();
        }
    }

    private bool SendEcho(BenchPeer peer)
    {
        return _options.Mode switch
        {
            TrafficMode.Tcp => peer.SendTcpEcho(_payload),
            TrafficMode.Udp => peer.SendUdpEcho(_payload),
            TrafficMode.Both => peer.SendTcpEcho(_payload) & peer.SendUdpEcho(_payload),
            _ => false
        };
    }
}
