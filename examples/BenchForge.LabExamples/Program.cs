using BenchForge.LabExamples;

namespace BenchForge.LabExamples;

/// <summary>
/// Runnable CLI showcase executing all 10 BenchForge lab example tests (<c>BD-EX-001</c>..`BD-EX-010`)
/// against Cameo mocks (<c>--mode mock</c>), live SCPI-over-TCP wire transport (<c>--mode tcp</c>), or both (<c>--mode both</c>).
/// </summary>
public static class Program
{
    /// <summary>Execute the requested example mode and print a pass/fail summary table.</summary>
    /// <param name="args">Optional <c>--mode mock|tcp|both</c> flag.</param>
    /// <returns>Zero when all executed examples pass; one otherwise.</returns>
    public static async Task<int> Main(string[] args)
    {
        string modeArg = "both";
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], "--mode", StringComparison.OrdinalIgnoreCase))
                modeArg = args[i + 1].ToLowerInvariant();

        var modes = modeArg switch
        {
            "mock" => new[] { LabRunMode.CameoMock },
            "tcp" => new[] { LabRunMode.ScpiTcp },
            _ => new[] { LabRunMode.CameoMock, LabRunMode.ScpiTcp }
        };

        int failures = 0;
        foreach (var mode in modes)
        {
            Console.WriteLine($"=== BenchForge 10 Lab Examples ({mode}) ===");
            var results = await LabExampleSuite.RunAllAsync(mode).ConfigureAwait(false);
            foreach (var r in results)
            {
                Console.WriteLine($"[{(r.Passed ? "PASS" : "FAIL")}] {r.RequirementId} ({r.Mode}): {r.Title} — {r.Summary}");
                if (!r.Passed) failures++;
            }
        }
        return failures == 0 ? 0 : 1;
    }
}
