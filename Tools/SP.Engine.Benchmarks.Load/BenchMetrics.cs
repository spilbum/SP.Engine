using System.Diagnostics;
using System.Text;
using System.Text.Json;
using HdrHistogram;

namespace SP.Engine.Benchmarks.Load;

public sealed class BenchMetrics
{
    private const long MaxTrackableMicroseconds = 60_000_000L; // 60s
    private const int SignificantDigits = 3;

    private readonly Recorder _recorder = new(
        1,
        MaxTrackableMicroseconds,
        SignificantDigits,
        static (id, min, max, digits) => new LongHistogram(id, min, max, digits));
    private readonly LongHistogram _intervalHistogram = new(1, MaxTrackableMicroseconds, SignificantDigits);
    private readonly LongHistogram _totalHistogram = new(1, MaxTrackableMicroseconds, SignificantDigits);

    private long _sentPackets;
    private long _receivedPackets;
    private long _sentBytes;
    private long _receivedBytes;
    private long _sendFailed;
    private long _errors;
    private volatile bool _recording;

    public void StartRecording()
    {
        Reset();
        _recording = true;
    }

    public void StopRecording() => _recording = false;

    public void Reset()
    {
        Interlocked.Exchange(ref _sentPackets, 0);
        Interlocked.Exchange(ref _receivedPackets, 0);
        Interlocked.Exchange(ref _sentBytes, 0);
        Interlocked.Exchange(ref _receivedBytes, 0);
        Interlocked.Exchange(ref _sendFailed, 0);
        Interlocked.Exchange(ref _errors, 0);
        _recorder.Reset();
        _totalHistogram.Reset();
    }

    public void RecordSent(int bytes)
    {
        if (!_recording) return;
        Interlocked.Increment(ref _sentPackets);
        Interlocked.Add(ref _sentBytes, bytes);
    }

    public void RecordReceived(long sentTicks, int bytes)
    {
        if (!_recording) return;
        Interlocked.Increment(ref _receivedPackets);
        Interlocked.Add(ref _receivedBytes, bytes);

        var elapsedTicks = Stopwatch.GetTimestamp() - sentTicks;
        if (elapsedTicks < 0) elapsedTicks = 0;

        var us = (long)(elapsedTicks * 1_000_000.0 / Stopwatch.Frequency);
        us = Math.Clamp(us, 1, MaxTrackableMicroseconds);
        _recorder.RecordValue(us);
    }

    public void RecordSendFailed()
    {
        if (!_recording) return;
        Interlocked.Increment(ref _sendFailed);
    }

    public void RecordError()
    {
        Interlocked.Increment(ref _errors);
    }

    public IntervalSnapshot ConsumeInterval(double elapsedSeconds)
    {
        _recorder.GetIntervalHistogramInto(_intervalHistogram);
        _totalHistogram.Add(_intervalHistogram);

        return new IntervalSnapshot(
            SentPackets: Interlocked.Read(ref _sentPackets),
            ReceivedPackets: Interlocked.Read(ref _receivedPackets),
            SendFailed: Interlocked.Read(ref _sendFailed),
            Errors: Interlocked.Read(ref _errors),
            IntervalCount: _intervalHistogram.TotalCount,
            IntervalP50Ms: _intervalHistogram.TotalCount > 0 ? _intervalHistogram.GetValueAtPercentile(50.0) / 1000.0 : 0,
            IntervalP99Ms: _intervalHistogram.TotalCount > 0 ? _intervalHistogram.GetValueAtPercentile(99.0) / 1000.0 : 0,
            ElapsedSeconds: elapsedSeconds);
    }

    public FinalReport BuildFinalReport(BenchOptions options, double actualDurationSeconds)
    {
        _recorder.GetIntervalHistogramInto(_intervalHistogram);
        _totalHistogram.Add(_intervalHistogram);

        var sent = Interlocked.Read(ref _sentPackets);
        var recv = Interlocked.Read(ref _receivedPackets);
        var sentBytes = Interlocked.Read(ref _sentBytes);
        var recvBytes = Interlocked.Read(ref _receivedBytes);
        var sendFailed = Interlocked.Read(ref _sendFailed);
        var errors = Interlocked.Read(ref _errors);
        var count = _totalHistogram.TotalCount;

        return new FinalReport
        {
            TimestampUtc = DateTime.UtcNow,
            Host = options.Host,
            Port = options.Port,
            Mode = options.Mode.ToString(),
            Connections = options.Connections,
            TargetPps = options.TargetPps,
            MaxInFlight = options.MaxInFlight,
            PayloadSize = options.PayloadSize,
            DurationSeconds = actualDurationSeconds,
            SentPackets = sent,
            ReceivedPackets = recv,
            SendFailed = sendFailed,
            SentPps = actualDurationSeconds > 0 ? sent / actualDurationSeconds : 0,
            ReceivedPps = actualDurationSeconds > 0 ? recv / actualDurationSeconds : 0,
            SentMbps = actualDurationSeconds > 0 ? (sentBytes * 8.0) / (actualDurationSeconds * 1_000_000.0) : 0,
            ReceivedMbps = actualDurationSeconds > 0 ? (recvBytes * 8.0) / (actualDurationSeconds * 1_000_000.0) : 0,
            LossPercent = sent > 0 ? Math.Max(0, (sent - recv) * 100.0 / sent) : 0,
            Errors = errors,
            RttMinMs = count > 0 ? _totalHistogram.GetValueAtPercentile(0.0) / 1000.0 : 0,
            RttP50Ms = count > 0 ? _totalHistogram.GetValueAtPercentile(50.0) / 1000.0 : 0,
            RttP95Ms = count > 0 ? _totalHistogram.GetValueAtPercentile(95.0) / 1000.0 : 0,
            RttP99Ms = count > 0 ? _totalHistogram.GetValueAtPercentile(99.0) / 1000.0 : 0,
            RttP999Ms = count > 0 ? _totalHistogram.GetValueAtPercentile(99.9) / 1000.0 : 0,
            RttMaxMs = count > 0 ? _totalHistogram.GetValueAtPercentile(100.0) / 1000.0 : 0,
            RttMeanMs = count > 0 ? _totalHistogram.GetMean() / 1000.0 : 0
        };
    }
}

public readonly record struct IntervalSnapshot(
    long SentPackets,
    long ReceivedPackets,
    long SendFailed,
    long Errors,
    long IntervalCount,
    double IntervalP50Ms,
    double IntervalP99Ms,
    double ElapsedSeconds);

public sealed class FinalReport
{
    public DateTime TimestampUtc { get; init; }
    public string Host { get; init; } = string.Empty;
    public int Port { get; init; }
    public string Mode { get; init; } = string.Empty;
    public int Connections { get; init; }
    public int TargetPps { get; init; }
    public int MaxInFlight { get; init; }
    public int PayloadSize { get; init; }
    public double DurationSeconds { get; init; }
    public long SentPackets { get; init; }
    public long ReceivedPackets { get; init; }
    public long SendFailed { get; init; }
    public double SentPps { get; init; }
    public double ReceivedPps { get; init; }
    public double SentMbps { get; init; }
    public double ReceivedMbps { get; init; }
    public double LossPercent { get; init; }
    public long Errors { get; init; }
    public double RttMinMs { get; init; }
    public double RttP50Ms { get; init; }
    public double RttP95Ms { get; init; }
    public double RttP99Ms { get; init; }
    public double RttP999Ms { get; init; }
    public double RttMaxMs { get; init; }
    public double RttMeanMs { get; init; }

    public string ToMarkdown()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# SP.Engine 1:1 Echo Benchmark Report ({TimestampUtc:yyyy-MM-dd HH:mm:ss} UTC)");
        sb.AppendLine();
        sb.AppendLine($"- **Target**: `{Host}:{Port}` | **Mode**: `{Mode}` | **Connections**: `{Connections}` | **Payload**: `{PayloadSize} B`");
        var inflightLabel = MaxInFlight > 0 ? $", MaxInFlight: {MaxInFlight}" : string.Empty;
        sb.AppendLine($"- **Pacing**: `{(TargetPps > 0 ? $"Open-loop {TargetPps:N0} PPS" : "Closed-loop Max")}{inflightLabel}` | **Duration**: `{DurationSeconds:F2}s`");
        sb.AppendLine();
        sb.AppendLine("| Metric | Value |");
        sb.AppendLine("| --- | --- |");
        sb.AppendLine($"| Sent Packets | {SentPackets:N0} ({SentPps:N1} PPS, {SentMbps:F2} Mbps) |");
        sb.AppendLine($"| Received Packets | {ReceivedPackets:N0} ({ReceivedPps:N1} PPS, {ReceivedMbps:F2} Mbps) |");
        sb.AppendLine($"| Send Failed (Backpressure) | {SendFailed:N0} |");
        sb.AppendLine($"| Packet Loss | {LossPercent:F3}% |");
        sb.AppendLine($"| Errors | {Errors:N0} |");
        sb.AppendLine($"| RTT Min / Mean | {RttMinMs:F3} ms / {RttMeanMs:F3} ms |");
        sb.AppendLine($"| RTT P50 / P95 | {RttP50Ms:F3} ms / {RttP95Ms:F3} ms |");
        sb.AppendLine($"| RTT P99 / P99.9 | {RttP99Ms:F3} ms / {RttP999Ms:F3} ms |");
        sb.AppendLine($"| RTT Max | {RttMaxMs:F3} ms |");
        return sb.ToString();
    }

    public void SaveTo(string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        var stamp = TimestampUtc.ToString("yyyyMMdd_HHmmss");
        var baseName = $"echo_{Mode.ToLowerInvariant()}_c{Connections}_s{PayloadSize}_{stamp}";

        var jsonPath = Path.Combine(outputDir, $"{baseName}.json");
        var mdPath = Path.Combine(outputDir, $"{baseName}.md");

        File.WriteAllText(jsonPath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.WriteAllText(mdPath, ToMarkdown());

        Console.WriteLine($"Reports saved:\n  - {jsonPath}\n  - {mdPath}");
    }
}
