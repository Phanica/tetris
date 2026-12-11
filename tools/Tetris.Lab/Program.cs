using System.Diagnostics;
using Tetris.Core.Ai;
using Tetris.Core.Game;

namespace Tetris.Lab;

/// <summary>
/// Reproducible measurement tool used for the research report. It has no game
/// UI dependency and can also be used by reviewers to verify AI strength.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        var command = args.Length > 0 ? args[0].ToLowerInvariant() : "ai";
        try
        {
            return command switch
            {
                "ai" => RunAi(args),
                "bench" => RunBenchmark(args),
                "help" or "--help" or "-h" => PrintHelp(),
                _ => PrintUnknown(command),
            };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Lab failed safely: {ex.GetType().Name}: {ex.Message}");
            return 2;
        }
    }

    private static int RunAi(string[] args)
    {
        var games = ParseInt(args, 1, 20, 1, 1000);
        var maxPieces = ParseInt(args, 2, 500, 10, 100_000);
        var planner = new AiPlanner();
        var results = new List<GameResult>();
        var stopwatch = Stopwatch.StartNew();

        for (var gameIndex = 0; gameIndex < games; gameIndex++)
        {
            var seed = 10_000 + (gameIndex * 7919);
            var engine = new GameEngine(seed: seed);
            engine.StartNew();
            var pieces = 0;
            var failedActions = 0;

            while (pieces < maxPieces && engine.Snapshot().Status == GameStatus.Running)
            {
                var plan = planner.FindBestPlan(engine.Snapshot());
                if (plan is null)
                {
                    break;
                }

                foreach (var action in plan.Actions)
                {
                    if (!engine.Execute(action))
                    {
                        failedActions++;
                        break;
                    }
                }

                pieces++;
                if (failedActions > 0)
                {
                    break;
                }
            }

            var final = engine.Snapshot();
            results.Add(new GameResult(
                seed,
                pieces,
                final.Score,
                final.Lines,
                final.Level,
                final.Status,
                failedActions));
        }

        stopwatch.Stop();
        Console.WriteLine("seed\tpieces\tscore(hex)\tlines\tlevel\tstatus\tfailed");
        foreach (var result in results)
        {
            Console.WriteLine(
                $"{result.Seed}\t{result.Pieces}\t0x{result.Score:X8}\t{result.Lines}\t{result.Level}\t{result.Status}\t{result.FailedActions}");
        }

        var averageScore = results.Average(r => r.Score);
        var averageLines = results.Average(r => r.Lines);
        var totalPieces = results.Sum(r => r.Pieces);
        Console.WriteLine();
        Console.WriteLine($"games={games} maxPieces={maxPieces} avgScore={averageScore:F0} avgLines={averageLines:F1} " +
                          $"bestScore={results.Max(r => r.Score)} worstScore={results.Min(r => r.Score)} " +
                          $"topOuts={results.Count(r => r.Status == GameStatus.GameOver)}");
        Console.WriteLine($"elapsed={stopwatch.Elapsed.TotalSeconds:F2}s piecesPerSecond={totalPieces / Math.Max(0.001, stopwatch.Elapsed.TotalSeconds):F0}");
        return 0;
    }

    private static int RunBenchmark(string[] args)
    {
        var iterations = ParseInt(args, 1, 200, 10, 100_000);
        var engine = new GameEngine(seed: 20261211);
        engine.StartNew();
        var planner = new AiPlanner();

        // Build a non-trivial mid-game board.
        for (var i = 0; i < 15; i++)
        {
            var plan = planner.FindBestPlan(engine.Snapshot());
            if (plan is null)
            {
                break;
            }

            foreach (var action in plan.Actions)
            {
                if (!engine.Execute(action))
                {
                    break;
                }
            }
        }

        var state = engine.Snapshot();
        planner.FindBestPlan(state); // warm-up

        var samples = new List<double>(iterations);
        var total = Stopwatch.StartNew();
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < iterations; i++)
        {
            var one = Stopwatch.StartNew();
            var plan = planner.FindBestPlan(state);
            one.Stop();
            if (plan is null)
            {
                Console.Error.WriteLine("No plan could be produced for the benchmark state.");
                return 3;
            }

            samples.Add(one.Elapsed.TotalMilliseconds);
        }

        total.Stop();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
        samples.Sort();
        var mean = samples.Average();
        var p95 = samples[(int)Math.Floor(samples.Count * 0.95) - 1];
        var p99 = samples[(int)Math.Floor(samples.Count * 0.99) - 1];
        Console.WriteLine($"iterations={iterations} meanMs={mean:F3} p95Ms={p95:F3} p99Ms={p99:F3} " +
                          $"minMs={samples[0]:F3} maxMs={samples[^1]:F3} totalMs={total.Elapsed.TotalMilliseconds:F1} " +
                          $"allocatedPerPlanKB={allocated / (double)iterations / 1024:F2}");
        Console.WriteLine("A 60 Hz frame budget is 16.67 ms; the AI runs one plan per spawned piece.");
        return 0;
    }

    private static int PrintHelp()
    {
        Console.WriteLine("Tetris.Lab commands:");
        Console.WriteLine("  ai [games=20] [maxPieces=500]   Play headless games and print score/line statistics.");
        Console.WriteLine("  bench [iterations=200]          Measure one-piece AI planning latency and allocations.");
        return 0;
    }

    private static int PrintUnknown(string command)
    {
        Console.Error.WriteLine($"Unknown command '{command}'. Run with 'help'.");
        return 1;
    }

    private static int ParseInt(string[] args, int index, int fallback, int min, int max)
    {
        if (args.Length <= index)
        {
            return fallback;
        }

        return int.TryParse(args[index], out var parsed) ? Math.Clamp(parsed, min, max) : fallback;
    }

    private sealed record GameResult(
        int Seed,
        int Pieces,
        long Score,
        int Lines,
        int Level,
        GameStatus Status,
        int FailedActions);
}
