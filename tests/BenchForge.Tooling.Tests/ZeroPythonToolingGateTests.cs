using System.Collections.Immutable;
using System.Diagnostics;
using System.Text.Json.Nodes;
using BenchForge.InstrumentDefiner;
using BenchForge.Outcomes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using RailwayForge;
using RailwayForge.Analyzers;
using Xunit;

namespace BenchForge.Tooling.Tests;

/// <summary>
/// Pure C# xUnit verification of BenchForge's zero-Python repository gates: StrictDoc requirements validation,
/// traceability parity, scoreboard generation, source neutrality, instrument catalog integrity, and
/// <see cref="InstrumentDefinerEngine"/> metadata review-gate enforcement.
/// </summary>
public sealed class ZeroPythonToolingGateTests
{
    private static string RepoRoot => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    /// <summary>Verify zero Python (*.py) files remain in BenchForge's own repository directories.</summary>
    [Fact]
    public void RepositoryContainsZeroPythonScripts()
    {
        foreach (string dir in new[] { "src", "scripts", "tools", "tests", "examples", "docs", "requirements" })
        {
            string full = Path.Combine(RepoRoot, dir);
            if (!Directory.Exists(full)) continue;
            var pyFiles = Directory.EnumerateFiles(full, "*.py", SearchOption.AllDirectories)
                .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal) &&
                            !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                .ToArray();
            Assert.Empty(pyFiles);
        }
    }

    /// <summary>Verify compiled BenchForge.Checks passes requirements, strictdoc (+ HTML export), catalog, and neutrality gates.</summary>
    [Fact]
    public void CompiledChecksPassRequirementsStrictDocCatalogAndNeutrality()
    {
        string checksDll = Path.Combine(RepoRoot, "tools", "BenchForge.Checks", "bin", "Release", "net11.0", "BenchForge.Checks.dll");
        if (!File.Exists(checksDll))
            checksDll = Path.Combine(RepoRoot, "tools", "BenchForge.Checks", "bin", "Debug", "net11.0", "BenchForge.Checks.dll");
        Assert.True(File.Exists(checksDll), $"Expected built BenchForge.Checks.dll at {checksDll}");

        var req = RunDotnet(checksDll, "requirements", "--root", RepoRoot);
        Assert.Equal(0, req.ExitCode);
        Assert.Contains("Traceability OK:", req.Stdout);

        string sdocHtml = Path.Combine(Path.GetTempPath(), $"bf-sdoc-{Guid.NewGuid():N}.html");
        try
        {
            var sdoc = RunDotnet(checksDll, "strictdoc", "--root", RepoRoot, "--output", sdocHtml);
            Assert.Equal(0, sdoc.ExitCode);
            Assert.Contains("StrictDoc OK:", sdoc.Stdout);
            Assert.True(File.Exists(sdocHtml));
            string html = File.ReadAllText(sdocHtml);
            Assert.Contains("BD-EX-001", html);
            Assert.Contains("BD-EX-010", html);
        }
        finally
        {
            if (File.Exists(sdocHtml)) File.Delete(sdocHtml);
        }

        var cat = RunDotnet(checksDll, "catalog", "--root", RepoRoot);
        Assert.Equal(0, cat.ExitCode);
        Assert.Contains("Catalog OK:", cat.Stdout);

        var neut = RunDotnet(checksDll, "neutrality", "--root", RepoRoot, "--strict");
        Assert.Equal(0, neut.ExitCode);
        Assert.Contains("0 violation", neut.Stdout);
    }

    /// <summary>Verify InstrumentDefinerEngine review gate rejects placeholders and accepts complete manual-reviewed metadata.</summary>
    [Fact]
    public void InstrumentDefinerReviewGateEnforcesMetadataQuality()
    {
        var incomplete = JsonNode.Parse("""
        {
          "definitionStatus": "draft",
          "identity": { "manufacturer": "Keysight", "model": "N6705C", "protocol": "unknown" },
          "provenance": { "upstreamProject": "manual", "manualReference": "TBD", "license": "verify-upstream-license" },
          "review": { "reviewer": "", "status": "draft", "unresolved": ["check OVP"] },
          "capabilities": [{ "name": "Voltage", "kind": "measurement", "access": "readwrite", "reviewStatus": "draft" }],
          "operations": [],
          "modes": []
        }
        """)!.AsObject();

        var blocked = InstrumentDefinerEngine.AuditReviewGate(incomplete, "manualReviewed");
        Assert.False(blocked.Ready);
        Assert.NotEmpty(blocked.Blockers);

        var validManual = JsonNode.Parse("""
        {
          "definitionStatus": "manualReviewed",
          "identity": { "manufacturer": "Keysight", "model": "N6705C", "protocol": "SCPI" },
          "provenance": { "upstreamProject": "manual", "manualReference": "Keysight N6705C Programmer Guide Ed.4", "license": "Clean-room BenchForge" },
          "review": { "reviewer": "Lead EGSE Engineer", "status": "manualReviewed", "manualEvidence": "Section 4.2 verified", "unresolved": [] },
          "capabilities": [{ "name": "Voltage", "kind": "measurement", "access": "readwrite", "query": "MEAS:VOLT?", "set": "VOLT", "quantity": "ElectricPotential", "unit": "Volt", "reviewStatus": "manualReviewed", "mockDefault": 0.0 }],
          "operations": [],
          "modes": [{ "id": "CV", "selectionCommand": "OUTP ON" }]
        }
        """)!.AsObject();

        var ready = InstrumentDefinerEngine.AuditReviewGate(validManual, "manualReviewed");
        Assert.True(ready.Ready, string.Join("; ", ready.Blockers));

        // Hardware validation gate still blocks until hardwareTested + fixture + evidence exist
        var hwBlocked = InstrumentDefinerEngine.AuditReviewGate(validManual, "hardwareValidated");
        Assert.False(hwBlocked.Ready);
        Assert.Contains(hwBlocked.Blockers, b => b.Contains("Hardware-tested", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Verify InstrumentDefinerEngine discovers all clean-room instrument JSON profiles in instrument-definitions/.</summary>
    [Fact]
    public void InstrumentDefinerDiscoversBuiltInInstrumentCatalogProfiles()
    {
        string dir = Path.Combine(RepoRoot, "instrument-definitions");
        var profiles = InstrumentDefinerEngine.DiscoverProfiles(dir);
        Assert.True(profiles.Count >= 80, $"Expected >= 80 instrument profiles, found {profiles.Count}.");
    }

    /// <summary>Verify RailwayForge.Analyzers flags discarded BenchResult (RF0001) and uninitialized default BenchResult/Result (RF0002).</summary>
    /// <returns>Async completion of Roslyn analyzer verification.</returns>
    [Fact]
    public async Task RailwayForgeAnalyzersEnforceRf0001AndRf0002OnBenchResult()
    {
        const string source = """
            using BenchForge.Outcomes;
            using RailwayForge;

            public static class Probe
            {
                public static BenchResult Actuate() => BenchResult.Ok();

                public static void BadDiscard()
                {
                    Actuate();
                }

                public static BenchResult BadDefaultBench() => default;
                public static Result<int, BenchError> BadDefaultRailway() => default;
            }
            """;

        var tree = CSharpSyntaxTree.ParseText(source);
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var refs = new List<MetadataReference>
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(BenchResult).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Result<,>).Assembly.Location)
        };
        foreach (string dll in new[] { "System.Runtime.dll", "netstandard.dll" })
        {
            string candidate = Path.Combine(runtimeDir, dll);
            if (File.Exists(candidate))
                refs.Add(MetadataReference.CreateFromFile(candidate));
        }

        var compilation = CSharpCompilation.Create(
            "BenchForgeAnalyzerProbe",
            [tree],
            refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var withAnalyzers = compilation.WithAnalyzers(
            ImmutableArray.Create<DiagnosticAnalyzer>(new ResultUsageAnalyzer()));

        var diags = await withAnalyzers.GetAnalyzerDiagnosticsAsync();
        Assert.Contains(diags, d => d.Id == ResultUsageAnalyzer.UnusedResultId && d.GetMessage().Contains("BenchResult", StringComparison.Ordinal));
        Assert.Equal(2, diags.Count(d => d.Id == ResultUsageAnalyzer.DefaultResultId));
    }

    private static (int ExitCode, string Stdout, string Stderr) RunDotnet(params string[] args)
    {
        var psi = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = RepoRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (string a in args) psi.ArgumentList.Add(a);
        using var proc = Process.Start(psi)!;
        string stdout = proc.StandardOutput.ReadToEnd();
        string stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit();
        return (proc.ExitCode, stdout, stderr);
    }
}
