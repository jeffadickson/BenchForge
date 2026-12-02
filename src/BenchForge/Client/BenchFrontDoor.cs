using System.Reflection;
using BenchForge.Async;
using BenchForge.Contracts;
using BenchForge.Flight;
using BenchForge.Interfaces;
using BenchForge.Outcomes;
using BenchForge.Transports;

namespace BenchForge.Client;

/// <summary>
/// Single streamlined C# front door for BenchForge lab automation and offline simulation.
/// Use <see cref="Create"/> to assemble real SCPI/TCP, IVI, remote, or simulated benches,
/// <see cref="DefaultMocks"/> for instant unit-safe default mocks, and <see cref="AvailableModels"/>
/// to discover all 81 built-in clean-room SCPI driver/mock models.
/// </summary>
public static class Bench
{
    private static readonly Lazy<IReadOnlyDictionary<string, ModelEntry>> Catalog = new(DiscoverGeneratedModels);

    private static readonly string[] AdapterPreference =
    [
        "AsBenchPowerSupply",
        "AsBenchDmm",
        "AsBenchThermalController",
        "AsBenchElectronicLoad",
        "AsBenchOscilloscope",
        "AsBenchFunctionGenerator",
        "AsBenchRfSignalGenerator",
        "AsBenchSpectrumAnalyzer",
        "AsBenchRfPowerMeter",
        "AsBenchFrequencyCounter",
        "AsBenchLcrMeter",
        "AsBenchInstrument"
    ];

    /// <summary>Begin building a configured physical, simulated, or hybrid <see cref="BenchSession"/>.</summary>
    /// <param name="benchName">Logical bench or lab rack name.</param>
    /// <param name="clock">Optional <see cref="TimeProvider"/> for timestamps and calibration checks.</param>
    /// <returns>Fluent <see cref="BenchBuilder"/>.</returns>
    public static BenchBuilder Create(string benchName, TimeProvider? clock = null) =>
        BenchSession.Create(benchName, clock);

    /// <summary>Create an instant ready-to-run bench populated with all canonical unit-safe default mocks.</summary>
    /// <param name="benchName">Logical bench name.</param>
    /// <param name="enableDigitalTwin">When true, couples PSU, Thermal, ELoad, DMM, and Scope onto a shared <see cref="DigitalTwinPlant"/>.</param>
    /// <param name="clock">Optional <see cref="TimeProvider"/>.</param>
    /// <returns>Railroad outcome containing the sealed <see cref="BenchSession"/>.</returns>
    public static BenchResult<BenchSession> DefaultMocks(
        string benchName = "default-lab-bench",
        bool enableDigitalTwin = true,
        TimeProvider? clock = null) =>
        CameoDefaultMocks.CreateDefaultBench(benchName, enableDigitalTwin, clock);

    /// <summary>Return the sorted list of all built-in generated SCPI instrument model names (for example, <c>KeysightN6705C</c>, <c>Keysight34461A</c>, <c>Keithley2450</c>).</summary>
    /// <returns>Alphabetically ordered list of supported model names.</returns>
    public static IReadOnlyList<string> AvailableModels() =>
        Catalog.Value.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToArray();

    /// <summary>Instantiate a canonical <see cref="IBenchInstrument"/> for any built-in SCPI <paramref name="modelName"/> backed by a generated mock or raw TCP SCPI transport.</summary>
    /// <param name="role">Logical bench role identifier (for example, <c>eps_psu</c>).</param>
    /// <param name="modelName">Built-in SCPI model name (for example, <c>KeysightN6705C</c>, <c>Keysight34461A</c>, <c>LakeShore336</c>).</param>
    /// <param name="endpoint">Target endpoint: <c>"mock"</c> for the model's generated SCPI mock, or <c>"tcp://host:port"</c> for a live SCPI-over-TCP instrument.</param>
    /// <param name="calibration">Optional calibration certificate metadata.</param>
    /// <returns>Railroad outcome containing the adapted <see cref="IBenchInstrument"/>.</returns>
    public static BenchResult<IBenchInstrument> CreateModelInstrument(
        string role,
        string modelName,
        string endpoint = "mock",
        InstrumentCalibrationInfo? calibration = null)
    {
        if (string.IsNullOrWhiteSpace(role))
            return BenchResult<IBenchInstrument>.Fail(BenchError.Validation("BF-MODEL-ROLE", "Instrument role must not be empty."));
        if (string.IsNullOrWhiteSpace(modelName))
            return BenchResult<IBenchInstrument>.Fail(BenchError.Validation("BF-MODEL-NAME", "Instrument model name must not be empty.", role));

        string normalized = NormalizeModelKey(modelName);
        if (!Catalog.Value.TryGetValue(normalized, out var entry))
        {
            return BenchResult<IBenchInstrument>.Fail(BenchError.Validation(
                "BF-MODEL-UNKNOWN",
                $"Unknown BenchForge SCPI model '{modelName}'. Call Bench.AvailableModels() to list all {Catalog.Value.Count} built-in models.",
                role));
        }

        string ep = string.IsNullOrWhiteSpace(endpoint) ? "mock" : endpoint.Trim();
        IAsyncScpiSession session;
        InstrumentBackend backend;
        if (string.Equals(ep, "mock", StringComparison.OrdinalIgnoreCase))
        {
            if (entry.MockType is null)
                return BenchResult<IBenchInstrument>.Fail(BenchError.Validation("BF-MODEL-NOMOCK", $"Model '{entry.CanonicalName}' does not have a generated SCPI mock.", role));
            session = (IAsyncScpiSession)Activator.CreateInstance(entry.MockType)!;
            backend = InstrumentBackend.Simulated;
        }
        else if (ep.StartsWith("tcp://", StringComparison.OrdinalIgnoreCase))
        {
            if (!Uri.TryCreate(ep, UriKind.Absolute, out var uri) || string.IsNullOrWhiteSpace(uri.Host) || uri.Port <= 0)
                return BenchResult<IBenchInstrument>.Fail(BenchError.Validation("BF-MODEL-URI", $"Invalid SCPI TCP endpoint '{ep}'. Expected 'tcp://<host>:<port>'.", role));
            try
            {
                session = ScpiTcpSession.Connect(new ScpiTcpOptions(uri.Host, uri.Port));
                backend = InstrumentBackend.Physical;
            }
            catch (Exception ex)
            {
                return BenchResult<IBenchInstrument>.Fail(new BenchError(
                    "BF-MODEL-CONNECT",
                    BenchErrorKind.TransportFault,
                    $"Failed to connect to {entry.CanonicalName} at '{ep}': {ex.Message}",
                    role));
            }
        }
        else
        {
            return BenchResult<IBenchInstrument>.Fail(BenchError.Validation(
                "BF-MODEL-ENDPOINT",
                $"Unsupported endpoint '{ep}'. Use 'mock' or 'tcp://<host>:<port>', or pass a custom IAsyncScpiSession overload.",
                role));
        }

        return WrapSessionWithModel(role, entry, session, backend, calibration);
    }

    /// <summary>Instantiate a canonical <see cref="IBenchInstrument"/> for any built-in SCPI <paramref name="modelName"/> over a caller-supplied <see cref="IAsyncScpiSession"/>.</summary>
    /// <param name="role">Logical bench role identifier.</param>
    /// <param name="modelName">Built-in SCPI model name (for example, <c>KeysightN6705C</c>).</param>
    /// <param name="session">Caller-owned async SCPI transport session (TCP, VISA, guarded, or mock).</param>
    /// <param name="backend">Explicit provenance (<see cref="InstrumentBackend.Physical"/> or <see cref="InstrumentBackend.Simulated"/>).</param>
    /// <param name="calibration">Optional calibration certificate metadata.</param>
    /// <returns>Railroad outcome containing the adapted <see cref="IBenchInstrument"/>.</returns>
    public static BenchResult<IBenchInstrument> CreateModelInstrument(
        string role,
        string modelName,
        IAsyncScpiSession session,
        InstrumentBackend backend = InstrumentBackend.Physical,
        InstrumentCalibrationInfo? calibration = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (string.IsNullOrWhiteSpace(role))
            return BenchResult<IBenchInstrument>.Fail(BenchError.Validation("BF-MODEL-ROLE", "Instrument role must not be empty."));
        if (string.IsNullOrWhiteSpace(modelName))
            return BenchResult<IBenchInstrument>.Fail(BenchError.Validation("BF-MODEL-NAME", "Instrument model name must not be empty.", role));

        string normalized = NormalizeModelKey(modelName);
        if (!Catalog.Value.TryGetValue(normalized, out var entry))
            return BenchResult<IBenchInstrument>.Fail(BenchError.Validation("BF-MODEL-UNKNOWN", $"Unknown BenchForge SCPI model '{modelName}'.", role));

        return WrapSessionWithModel(role, entry, session, backend, calibration);
    }

    private static BenchResult<IBenchInstrument> WrapSessionWithModel(
        string role,
        ModelEntry entry,
        IAsyncScpiSession session,
        InstrumentBackend backend,
        InstrumentCalibrationInfo? calibration)
    {
        try
        {
            object driver = Activator.CreateInstance(entry.DriverType, session)!;
            object? adapted = entry.AdapterMethod.Invoke(driver, [role, backend, calibration]);
            if (adapted is not IBenchInstrument instrument)
                return BenchResult<IBenchInstrument>.Fail(BenchError.Validation("BF-MODEL-ADAPT", $"Adapter for '{entry.CanonicalName}' did not produce an IBenchInstrument.", role));
            return BenchResult<IBenchInstrument>.Ok(instrument);
        }
        catch (Exception ex)
        {
            return BenchResult<IBenchInstrument>.Fail(BenchError.Validation("BF-MODEL-INIT", $"Failed to instantiate '{entry.CanonicalName}': {ex.InnerException?.Message ?? ex.Message}", role));
        }
    }

    private static string NormalizeModelKey(string name) =>
        name.Trim().Replace("-", "").Replace("_", "").Replace(" ", "");

    private static IReadOnlyDictionary<string, ModelEntry> DiscoverGeneratedModels()
    {
        var map = new Dictionary<string, ModelEntry>(StringComparer.OrdinalIgnoreCase);
        var assembly = typeof(Bench).Assembly;
        var types = assembly.GetTypes()
            .Where(t => t.IsClass && t.IsPublic && !t.IsAbstract && string.Equals(t.Namespace, "BenchForge.Generated", StringComparison.Ordinal))
            .ToArray();

        var mocksByName = types
            .Where(t => t.Name.EndsWith("Mock", StringComparison.Ordinal) && typeof(IAsyncScpiSession).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) is not null)
            .ToDictionary(t => t.Name, t => t, StringComparer.OrdinalIgnoreCase);

        foreach (var type in types)
        {
            if (type.Name.EndsWith("Mock", StringComparison.Ordinal)) continue;
            if (type.GetConstructor([typeof(IAsyncScpiSession)]) is null) continue;

            MethodInfo? adapter = null;
            foreach (string methodName in AdapterPreference)
            {
                var candidate = type.GetMethod(
                    methodName,
                    BindingFlags.Public | BindingFlags.Instance,
                    binder: null,
                    types: [typeof(string), typeof(InstrumentBackend), typeof(InstrumentCalibrationInfo)],
                    modifiers: null);
                if (candidate is not null)
                {
                    adapter = candidate;
                    break;
                }
            }

            if (adapter is null) continue;
            mocksByName.TryGetValue(type.Name + "Mock", out var mockType);
            map[NormalizeModelKey(type.Name)] = new ModelEntry(type.Name, type, mockType, adapter);
        }

        return map;
    }

    private sealed record ModelEntry(string CanonicalName, Type DriverType, Type? MockType, MethodInfo AdapterMethod);
}

/// <summary>Fluent model-lookup extensions on <see cref="BenchBuilder"/> unlocking all 81 built-in SCPI drivers and mocks in one line.</summary>
public static class BenchModelBuilderExtensions
{
    /// <summary>
    /// Register any of the 81 built-in clean-room SCPI instrument models by name (for example, <c>"KeysightN6705C"</c>,
    /// <c>"Keysight34461A"</c>, <c>"Keithley2450"</c>, <c>"LakeShore336"</c>) backed by either its generated SCPI mock
    /// (<c>"mock"</c>) or a live SCPI-over-TCP instrument (<c>"tcp://host:port"</c>).
    /// </summary>
    /// <param name="builder">Target bench builder.</param>
    /// <param name="role">Logical bench role identifier.</param>
    /// <param name="modelName">Built-in SCPI model name (hyphens/spaces ignored).</param>
    /// <param name="endpoint"><c>"mock"</c> for the generated SCPI mock, or <c>"tcp://host:port"</c> for hardware.</param>
    /// <param name="calibration">Optional calibration certificate metadata.</param>
    /// <returns>This builder for fluent chaining.</returns>
    /// <exception cref="BenchOperationException">Thrown when the model name is unknown or connection fails.</exception>
    public static BenchBuilder AddModel(
        this BenchBuilder builder,
        string role,
        string modelName,
        string endpoint = "mock",
        InstrumentCalibrationInfo? calibration = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var inst = Bench.CreateModelInstrument(role, modelName, endpoint, calibration).GetValueOrThrow();
        return builder.AddInstrument(inst);
    }

    /// <summary>Register any built-in clean-room SCPI model over a caller-supplied <see cref="IAsyncScpiSession"/> (VISA, guarded TCP, or custom mock).</summary>
    /// <param name="builder">Target bench builder.</param>
    /// <param name="role">Logical bench role identifier.</param>
    /// <param name="modelName">Built-in SCPI model name.</param>
    /// <param name="session">Caller-owned async SCPI transport session.</param>
    /// <param name="backend">Explicit instrument provenance.</param>
    /// <param name="calibration">Optional calibration certificate metadata.</param>
    /// <returns>This builder for fluent chaining.</returns>
    /// <exception cref="BenchOperationException">Thrown when the model name is unknown.</exception>
    public static BenchBuilder AddModel(
        this BenchBuilder builder,
        string role,
        string modelName,
        IAsyncScpiSession session,
        InstrumentBackend backend = InstrumentBackend.Physical,
        InstrumentCalibrationInfo? calibration = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var inst = Bench.CreateModelInstrument(role, modelName, session, backend, calibration).GetValueOrThrow();
        return builder.AddInstrument(inst);
    }
}
