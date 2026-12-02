using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace BenchForge.InstrumentDefiner;

/// <summary>Structured review-gate audit result for a schema-v2 instrument definition.</summary>
/// <param name="Instrument">Manufacturer and model display string.</param>
/// <param name="Target">Requested review gate target (<c>sourceReviewed</c>, <c>manualReviewed</c>, or <c>hardwareValidated</c>).</param>
/// <param name="Ready">True when zero blockers were found (metadata readiness only; never implies physical hardware validation).</param>
/// <param name="Blockers">Sorted blocking metadata gaps preventing promotion to <paramref name="Target"/>.</param>
/// <param name="Warnings">Sorted non-blocking metadata quality warnings.</param>
/// <param name="CapabilityCount">Count of declared capabilities.</param>
/// <param name="OperationCount">Count of declared operations.</param>
/// <param name="ModeCount">Count of declared operating modes.</param>
public sealed record ReviewGateResult(
    string Instrument,
    string Target,
    bool Ready,
    IReadOnlyList<string> Blockers,
    IReadOnlyList<string> Warnings,
    int CapabilityCount,
    int OperationCount,
    int ModeCount);

/// <summary>
/// Compiled C# replacement for the former Python InstrumentDefiner scripts (<c>definer.py</c>,
/// <c>review_gate.py</c>, <c>normalize_descriptions.py</c>, <c>discover_catalog.py</c>, and <c>batch_extract.py</c>).
/// Performs deterministic metadata validation, review-gate auditing, catalog discovery, and description normalization
/// with zero Python dependencies.
/// </summary>
public static class InstrumentDefinerEngine
{
    private static readonly Regex PinnedShaRegex = new(@"^[0-9a-fA-F]{40}$", RegexOptions.Compiled);
    private static readonly Dictionary<string, int> ReviewLevels = new(StringComparer.Ordinal)
    {
        ["sourceReviewed"] = 1,
        ["manualReviewed"] = 2,
        ["hardwareValidated"] = 3
    };

    private static readonly HashSet<string> Placeholders = new(StringComparer.OrdinalIgnoreCase)
    {
        "", "unknown", "none", "tbd", "todo", "placeholder",
        "pin_upstream_commit", "pinned_sha", "verify-upstream-license"
    };

    /// <summary>Return true only for a non-empty, non-placeholder evidence string.</summary>
    /// <param name="value">Candidate JSON string value.</param>
    /// <returns>True when the string conveys concrete review evidence.</returns>
    public static bool IsSpecified(string? value) =>
        !string.IsNullOrWhiteSpace(value) && !Placeholders.Contains(value.Trim().Replace(' ', '_'));

    /// <summary>Validate structural fields of a schema-v2 instrument definition JSON object.</summary>
    /// <param name="definition">Root JSON object of the instrument definition.</param>
    /// <returns>List of structural validation errors (empty when structurally valid).</returns>
    public static IReadOnlyList<string> ValidateSchema(JsonObject definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var errors = new List<string>();
        foreach (string required in new[] { "identity", "provenance", "review", "capabilities", "operations", "modes" })
        {
            if (definition[required] is null)
                errors.Add($"Missing required top-level section '{required}'.");
        }
        if (definition["identity"] is JsonObject id)
        {
            if (string.IsNullOrWhiteSpace(id["manufacturer"]?.GetValue<string>()))
                errors.Add("identity.manufacturer is required.");
            if (string.IsNullOrWhiteSpace(id["model"]?.GetValue<string>()))
                errors.Add("identity.model is required.");
        }
        if (definition["capabilities"] is not null and not JsonArray)
            errors.Add("capabilities must be a JSON array.");
        if (definition["operations"] is not null and not JsonArray)
            errors.Add("operations must be a JSON array.");
        if (definition["modes"] is not null and not JsonArray)
            errors.Add("modes must be a JSON array.");
        return errors;
    }

    /// <summary>Audit a schema-v2 instrument definition against the requested metadata review gate.</summary>
    /// <param name="definition">Parsed instrument definition JSON object.</param>
    /// <param name="target">Target level (<c>sourceReviewed</c>, <c>manualReviewed</c>, or <c>hardwareValidated</c>).</param>
    /// <returns>Deterministic <see cref="ReviewGateResult"/> listing any blockers and warnings.</returns>
    public static ReviewGateResult AuditReviewGate(JsonObject definition, string target = "manualReviewed")
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (!ReviewLevels.TryGetValue(target, out int targetRank))
            throw new ArgumentException($"Unknown review target '{target}'.", nameof(target));

        var schemaErrors = ValidateSchema(definition);
        if (schemaErrors.Count > 0)
        {
            return new ReviewGateResult(
                Instrument: "unknown",
                Target: target,
                Ready: false,
                Blockers: schemaErrors.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                Warnings: Array.Empty<string>(),
                CapabilityCount: 0,
                OperationCount: 0,
                ModeCount: 0);
        }

        var identity = definition["identity"]!.AsObject();
        var provenance = definition["provenance"]!.AsObject();
        var review = definition["review"]!.AsObject();
        var caps = definition["capabilities"]!.AsArray();
        var ops = definition["operations"]!.AsArray();
        var modes = definition["modes"]!.AsArray();

        var blockers = new List<string>();
        var warnings = new List<string>();
        void Block(bool cond, string reason) { if (cond) blockers.Add(reason); }

        string? upstream = provenance["upstreamProject"]?.GetValue<string>();
        if (string.Equals(upstream, "manual", StringComparison.OrdinalIgnoreCase))
        {
            Block(!IsSpecified(provenance["manualReference"]?.GetValue<string>()), "Manual-entry definition requires manufacturer documentation");
        }
        else
        {
            Block(!IsSpecified(provenance["sourcePath"]?.GetValue<string>()), "Missing upstream source path");
            string rev = provenance["sourceRevision"]?.GetValue<string>() ?? "";
            Block(!PinnedShaRegex.IsMatch(rev), "Upstream source revision must be a full 40-character commit SHA");
        }

        string? license = provenance["license"]?.GetValue<string>();
        Block(!IsSpecified(license) || license!.Contains("verify", StringComparison.OrdinalIgnoreCase), "Upstream license review is missing");
        Block(!IsSpecified(review["reviewer"]?.GetValue<string>()), "Named reviewer required");
        Block(review["unresolved"] is JsonArray unres && unres.Count > 0, "Unresolved review items remain");

        string reviewStatus = review["status"]?.GetValue<string>() ?? "";
        string defStatus = definition["definitionStatus"]?.GetValue<string>() ?? "";
        Block(!ReviewLevels.TryGetValue(reviewStatus, out int revRank) || revRank < targetRank, $"Review status has not reached {target}");
        Block(!ReviewLevels.TryGetValue(defStatus, out int defRank) || defRank < targetRank, $"Definition status has not reached {target}");

        if (target is "manualReviewed" or "hardwareValidated")
        {
            Block(!IsSpecified(provenance["manualReference"]?.GetValue<string>()), "Manufacturer programming manual reference required");
            Block(!IsSpecified(review["manualEvidence"]?.GetValue<string>()), "Manual-review evidence reference required");
            Block(string.Equals(identity["protocol"]?.GetValue<string>(), "unknown", StringComparison.OrdinalIgnoreCase), "Transport protocol must be classified");

            foreach (var node in modes.OfType<JsonObject>())
            {
                string mid = node["id"]?.GetValue<string>() ?? "unnamed";
                Block(!IsSpecified(node["selectionCommand"]?.GetValue<string>()), $"Mode {mid}: selection command not reviewed");
            }

            foreach (var cap in caps.OfType<JsonObject>())
            {
                string name = cap["name"]?.GetValue<string>() ?? "unnamed";
                string cs = cap["reviewStatus"]?.GetValue<string>() ?? "";
                Block(cs is not ("manualReviewed" or "hardwareValidated"), $"Capability {name}: manual review not recorded");
                string access = cap["access"]?.GetValue<string>() ?? "";
                Block(access is "read" or "readwrite" && !IsSpecified(cap["query"]?.GetValue<string>()), $"Capability {name}: missing query command");
                Block(access is "write" or "readwrite" && !IsSpecified(cap["set"]?.GetValue<string>()), $"Capability {name}: missing set command");
                if (string.Equals(cap["kind"]?.GetValue<string>(), "measurement", StringComparison.OrdinalIgnoreCase))
                {
                    Block(string.IsNullOrWhiteSpace(cap["quantity"]?.GetValue<string>()) || string.IsNullOrWhiteSpace(cap["unit"]?.GetValue<string>()),
                        $"Measurement {name}: UnitsNet quantity/unit unresolved");
                }
            }

            foreach (var op in ops.OfType<JsonObject>())
            {
                string name = op["name"]?.GetValue<string>() ?? "unnamed";
                string os = op["reviewStatus"]?.GetValue<string>() ?? "";
                Block(os is not ("manualReviewed" or "hardwareValidated"), $"Method {name}: manual review not recorded");
                Block(string.Equals(op["semantics"]?.GetValue<string>(), "manualReviewRequired", StringComparison.OrdinalIgnoreCase), $"Method {name}: semantics unresolved");
            }
        }

        if (target == "hardwareValidated")
        {
            bool hwTested = review["hardwareTested"]?.GetValue<bool>() ?? false;
            Block(!hwTested, "Hardware-tested flag required");
            Block(!IsSpecified(review["hardwareEvidence"]?.GetValue<string>()), "Hardware-test evidence reference required");
            Block(!IsSpecified(review["testFixture"]?.GetValue<string>()), "Hardware fixture identification required");
        }

        foreach (var cap in caps.OfType<JsonObject>())
        {
            if (cap["mockDefault"] is null)
                warnings.Add($"Capability {cap["name"]?.GetValue<string>() ?? "unnamed"}: no default mock value");
        }
        if (modes.Count == 0)
            warnings.Add("No operating modes declared (verify single-mode instrument)");

        string instrumentName = $"{identity["manufacturer"]?.GetValue<string>()} {identity["model"]?.GetValue<string>()}".Trim();
        return new ReviewGateResult(
            Instrument: instrumentName,
            Target: target,
            Ready: blockers.Count == 0,
            Blockers: blockers.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            Warnings: warnings.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            CapabilityCount: caps.Count,
            OperationCount: ops.Count,
            ModeCount: modes.Count);
    }

    /// <summary>Normalize JSON formatting deterministically across all instrument definition files in a directory.</summary>
    /// <param name="directory">Directory containing instrument definition JSON files.</param>
    /// <param name="checkOnly">When true, reports non-normalized files without modifying disk.</param>
    /// <returns>Count of files scanned and list of files requiring normalization.</returns>
    public static (int Scanned, IReadOnlyList<string> Changed) NormalizeDirectory(string directory, bool checkOnly = true)
    {
        if (!Directory.Exists(directory))
            throw new DirectoryNotFoundException($"Definition directory not found: {directory}");

        var changed = new List<string>();
        var files = Directory.EnumerateFiles(directory, "*.json", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal).ToArray();
        var options = new JsonSerializerOptions { WriteIndented = true };

        foreach (string file in files)
        {
            string original = File.ReadAllText(file);
            var node = JsonNode.Parse(original);
            string normalized = (node?.ToJsonString(options) ?? "{}") + "\n";
            if (!string.Equals(original.Replace("\r\n", "\n"), normalized, StringComparison.Ordinal))
            {
                changed.Add(file);
                if (!checkOnly) File.WriteAllText(file, normalized);
            }
        }
        return (files.Length, changed);
    }

    /// <summary>Discover all instrument JSON profiles in a directory and return their sorted catalog summary entries.</summary>
    /// <param name="directory">Directory containing instrument definition JSON files.</param>
    /// <returns>Sorted list of discovered <c>(File, Manufacturer, Model)</c> tuples.</returns>
    public static IReadOnlyList<(string File, string Manufacturer, string Model)> DiscoverProfiles(string directory)
    {
        if (!Directory.Exists(directory))
            return Array.Empty<(string, string, string)>();

        var list = new List<(string, string, string)>();
        foreach (string file in Directory.EnumerateFiles(directory, "*.json", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
        {
            if (file.EndsWith(".schema.json", StringComparison.OrdinalIgnoreCase))
                continue;
            try
            {
                var doc = JsonNode.Parse(File.ReadAllText(file))?.AsObject();
                string mfr = doc?["manufacturer"]?.GetValue<string>()
                    ?? doc?["identity"]?["manufacturer"]?.GetValue<string>()
                    ?? "Unknown";
                string model = doc?["model"]?.GetValue<string>()
                    ?? doc?["identity"]?["model"]?.GetValue<string>()
                    ?? Path.GetFileNameWithoutExtension(file);
                list.Add((Path.GetFileName(file), mfr, model));
            }
            catch (JsonException)
            {
                // Skip non-instrument JSON fragments gracefully.
            }
        }
        return list;
    }
}
