namespace SP.Engine.Benchmarks.Load;

public enum TrafficMode
{
    Tcp,
    Udp,
    Both
}

public sealed record BenchOptions
{
    public string Host { get; init; } = "127.0.0.1";
    public int Port { get; init; } = 10000;
    public TrafficMode Mode { get; init; } = TrafficMode.Tcp;
    public int Connections { get; init; } = 100;
    public int TargetPps { get; init; } = 10000;
    public int MaxInFlight { get; init; } = 0;
    public int PayloadSize { get; init; } = 128;
    public int WarmupSeconds { get; init; } = 5;
    public int DurationSeconds { get; init; } = 30;
    public int ConnectTimeoutSeconds { get; init; } = 30;
    public int ConnectBatchSize { get; init; } = 50;
    public int ConnectBatchDelayMs { get; init; } = 20;
    public string OutputDir { get; init; } = "./benchmarks";

    public static bool TryParse(string[] args, out BenchOptions options, out string? error)
    {
        options = new BenchOptions();
        error = null;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg is "-h" or "--help")
            {
                PrintUsage();
                return false;
            }

            if (!arg.StartsWith('-'))
            {
                error = $"Unexpected argument: {arg}";
                return false;
            }

            if (i + 1 >= args.Length)
            {
                error = $"Missing value for {arg}";
                return false;
            }

            var val = args[++i];
            switch (arg)
            {
                case "--host":
                    options = options with { Host = val };
                    break;
                case "--port" or "-p":
                    if (!int.TryParse(val, out var port) || port <= 0) { error = $"Invalid port: {val}"; return false; }
                    options = options with { Port = port };
                    break;
                case "--mode" or "-m":
                    if (!Enum.TryParse<TrafficMode>(val, ignoreCase: true, out var mode)) { error = $"Invalid mode: {val} (tcp|udp|both)"; return false; }
                    options = options with { Mode = mode };
                    break;
                case "--connections" or "-c":
                    if (!int.TryParse(val, out var conn) || conn <= 0) { error = $"Invalid connections: {val}"; return false; }
                    options = options with { Connections = conn };
                    break;
                case "--rate" or "-r":
                    if (!int.TryParse(val, out var rate) || rate < 0) { error = $"Invalid rate: {val}"; return false; }
                    options = options with { TargetPps = rate };
                    break;
                case "--inflight" or "-i":
                    if (!int.TryParse(val, out var inflight) || inflight < 0) { error = $"Invalid inflight: {val}"; return false; }
                    options = options with { MaxInFlight = inflight };
                    break;
                case "--size" or "-s":
                    if (!int.TryParse(val, out var size) || size < 0) { error = $"Invalid size: {val}"; return false; }
                    options = options with { PayloadSize = size };
                    break;
                case "--warmup" or "-w":
                    if (!int.TryParse(val, out var warmup) || warmup < 0) { error = $"Invalid warmup: {val}"; return false; }
                    options = options with { WarmupSeconds = warmup };
                    break;
                case "--duration" or "-d":
                    if (!int.TryParse(val, out var duration) || duration <= 0) { error = $"Invalid duration: {val}"; return false; }
                    options = options with { DurationSeconds = duration };
                    break;
                case "--connect-timeout":
                    if (!int.TryParse(val, out var ct) || ct <= 0) { error = $"Invalid connect-timeout: {val}"; return false; }
                    options = options with { ConnectTimeoutSeconds = ct };
                    break;
                case "--output" or "-o":
                    options = options with { OutputDir = val };
                    break;
                default:
                    error = $"Unknown option: {arg}";
                    return false;
            }
        }

        return true;
    }

    public static void PrintUsage()
    {
        Console.WriteLine("""
            SP.Engine 1:1 Echo Load Benchmark Tool
            Usage: SP.Engine.Benchmarks.Load [options]
              --host <host>              Target EchoServer host (default: 127.0.0.1)
              --port, -p <port>          Target EchoServer TCP port (default: 10000)
              --mode, -m <tcp|udp|both>  Traffic mode (default: tcp)
              --connections, -c <n>      Concurrent client sessions (default: 100)
              --rate, -r <pps>           Target total PPS in open-loop; 0 = closed-loop max (default: 10000)
              --inflight, -i <n>         Max in-flight packets per peer (0 = auto: 1 in closed-loop, uncapped in open-loop)
              --size, -s <bytes>         Echo payload byte size (default: 128)
              --warmup, -w <sec>         Warmup duration in seconds (default: 5)
              --duration, -d <sec>       Measurement duration in seconds (default: 30)
              --connect-timeout <sec>    Max wait for server & handshake (default: 30)
              --output, -o <dir>         Directory for JSON/Markdown reports (default: ./benchmarks)
            """);
    }
}
