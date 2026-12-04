using BenchmarkDotNet.Running;

namespace SP.Engine.Benchmarks.Micro;

public static class Program
{
    public static void Main(string[] args)
    {
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
    }
}
