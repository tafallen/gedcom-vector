using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Filters;
using BenchmarkDotNet.Running;

namespace Gedcom.Vector.Benchmarks;

public static class Program
{
    public static void Main(string[] args)
    {
        var config = ManualConfig.Create(DefaultConfig.Instance)
            .WithOptions(ConfigOptions.DisableOptimizationsValidator)
            // The private-file benchmarks exist only when the corpus variable is set, so a run of everything is clean without it.
            .AddFilter(new SimpleFilter(b => b.Descriptor.Type != typeof(PrivateFileBenchmarks) || PrivateFileBenchmarks.IsConfigured));

        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
    }
}
