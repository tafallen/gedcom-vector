using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Filters;
using BenchmarkDotNet.Running;

namespace Gedcom.Vector.Benchmarks;

public static class Program
{
    public static int Main(string[] args)
    {
        // The GC report is a mode of its own, not a BenchmarkDotNet run (2.1 Plan 1).
        if (args.Length > 0 && args[0] == "--gc-report")
        {
            return GcReport.Run(args);
        }

        if (args.Length > 0 && args[0] == "--alloc-report")
        {
            return AllocReport.Run(args);
        }

        var config = ManualConfig.Create(DefaultConfig.Instance)
            .WithOptions(ConfigOptions.DisableOptimizationsValidator)
            // The private-file benchmarks exist only when the corpus variable is set, so a run of everything is clean without it.
            .AddFilter(new SimpleFilter(b => b.Descriptor.Type != typeof(PrivateFileBenchmarks) || PrivateFileBenchmarks.IsConfigured));

        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
        return 0;
    }
}
