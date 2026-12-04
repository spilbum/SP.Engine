using Microsoft.Extensions.Logging;
using SP.Core.Logging;

namespace SP.Engine.Benchmarks.Load;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (!BenchOptions.TryParse(args, out var options, out var error))
        {
            if (string.IsNullOrEmpty(error)) 
                return 0;
            
            await Console.Error.WriteLineAsync($"Error: {error}");
            BenchOptions.PrintUsage();
            return 1;
        }

        LogManager.InitializeConsole(LogLevel.Warning, "EchoBench");

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        var runner = new LoadRunner(options);
        return await runner.RunAsync(cts.Token);
    }
}
