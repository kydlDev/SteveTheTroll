using System.Linq;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Environments;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Exporters.Csv;
using BenchmarkDotNet.Exporters.Json;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;

namespace SteveTheTroll.Benchmarks;

/// <summary>
///     Entry point. Quick run: `dotnet run -c Release -- --filter "*Name*"` (args go to BenchmarkDotNet). Advanced run:
///     `dotnet run -c Release -- --advanced --filter "*"` (several jobs, more diagnosers, more columns and exporters,
///     see <see cref="AdvancedConfig" />).
/// </summary>
internal static class Program
{
    private static void Main(string[] args)
    {
        var runner = BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly);
        if (args.Contains("--advanced"))
        {
            runner.Run(args.Where(a => a != "--advanced").ToArray(), new AdvancedConfig());
            return;
        }

        runner.Run(args);
    }
}

/// <summary>
///     The thorough run (user, 2026-11-27). Jobs: (1) net48 x64 RyuJIT, 3 separate process launches with 20 measured
///     iterations each (variance across processes, the baseline job); (2) net48 x86 legacy JIT, one launch (how
///     sensitive the rule is to the JIT). Diagnosers: memory (allocations, GC counts), exceptions (ThreadingDiagnoser
///     is .NET Core only: rejected on net48), disassembly (JIT output, depth 2). Hardware counters need an elevated
///     shell (ETW): not enabled. Mono (the game's runtime) is not installed on the PC, so net48 stays the closest
///     stand-in.
/// </summary>
internal sealed class AdvancedConfig : ManualConfig
{
    public AdvancedConfig()
    {
        Add(DefaultConfig.Instance); // loggers, validators, analysers, default columns / exporters
        AddJob(Job.Default.WithPlatform(Platform.X64).WithJit(Jit.RyuJit).WithLaunchCount(3).WithWarmupCount(10)
            .WithIterationCount(20).WithId("x64-ryujit-3launches"));
        AddJob(Job.Default.WithPlatform(Platform.X86).WithJit(Jit.LegacyJit).WithLaunchCount(1)
            .WithId("x86-legacyjit"));

        AddDiagnoser(MemoryDiagnoser.Default);
        AddDiagnoser(ExceptionDiagnoser.Default);
        AddDiagnoser(new DisassemblyDiagnoser(new DisassemblyDiagnoserConfig(2, printSource: false,
            printInstructionAddresses: false, exportGithubMarkdown: true, exportHtml: false,
            exportCombinedDisassemblyReport: false, exportDiff: false)));

        AddColumn(StatisticColumn.Median, StatisticColumn.Min, StatisticColumn.Max, StatisticColumn.P95,
            RankColumn.Arabic);

        AddExporter(MarkdownExporter.GitHub, HtmlExporter.Default, CsvExporter.Default, JsonExporter.Full);
    }
}
