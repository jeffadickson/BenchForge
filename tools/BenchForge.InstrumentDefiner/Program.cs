using System.Text.Json;
using System.Text.Json.Nodes;

namespace BenchForge.InstrumentDefiner;

/// <summary>
/// Command-line entry point for <c>BenchForge.InstrumentDefiner</c> (pure .NET 11 C# replacement for legacy Python scripts).
/// Supports <c>validate</c>, <c>review-gate</c>, <c>normalize</c>, and <c>discover</c>.
/// </summary>
public static class Program
{
    /// <summary>Execute an InstrumentDefiner metadata command.</summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>Zero on pass; non-zero on validation error or usage error.</returns>
    public static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Usage: BenchForge.InstrumentDefiner <validate|review-gate|normalize|discover> <path> [--target manualReviewed] [--write]");
            return 2;
        }

        string cmd = args[0].ToLowerInvariant();
        string targetPath = args[1];

        try
        {
            switch (cmd)
            {
                case "validate":
                {
                    var obj = JsonNode.Parse(File.ReadAllText(targetPath))?.AsObject()
                        ?? throw new InvalidDataException("Definition must be a JSON object.");
                    var errors = InstrumentDefinerEngine.ValidateSchema(obj);
                    if (errors.Count == 0) { Console.WriteLine($"OK: {targetPath}"); return 0; }
                    foreach (var e in errors) Console.Error.WriteLine("ERROR: " + e);
                    return 1;
                }
                case "review-gate":
                {
                    string level = GetOption(args, "--target") ?? "manualReviewed";
                    var obj = JsonNode.Parse(File.ReadAllText(targetPath))?.AsObject()
                        ?? throw new InvalidDataException("Definition must be a JSON object.");
                    var result = InstrumentDefinerEngine.AuditReviewGate(obj, level);
                    Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
                    return result.Ready ? 0 : 1;
                }
                case "normalize":
                {
                    bool write = args.Any(a => string.Equals(a, "--write", StringComparison.OrdinalIgnoreCase));
                    var (scanned, changed) = InstrumentDefinerEngine.NormalizeDirectory(targetPath, checkOnly: !write);
                    Console.WriteLine($"Normalized check: {scanned} file(s) scanned, {changed.Count} {(write ? "updated" : "need formatting")}.");
                    return (!write && changed.Count > 0) ? 1 : 0;
                }
                case "discover":
                {
                    var profiles = InstrumentDefinerEngine.DiscoverProfiles(targetPath);
                    Console.WriteLine($"Discovered {profiles.Count} instrument profile(s) in {targetPath}.");
                    return 0;
                }
                default:
                    Console.Error.WriteLine($"Unknown command '{args[0]}'.");
                    return 2;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("ERROR: " + ex.Message);
            return 2;
        }
    }

    private static string? GetOption(string[] args, string flag)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        return null;
    }
}
