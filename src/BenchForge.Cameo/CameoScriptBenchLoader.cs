using BenchForge.Client;
using BenchForge.Contracts;
using BenchForge.Flight;
using BenchForge.Interfaces;
using BenchForge.Outcomes;
using BenchForge.Simulation;
using Cameo;
using Cameo.Runtime;
using Cameo.Runtime.Interop;
using Cameo.Runtime.Vm;
using UnitsNet;

namespace BenchForge.Cameo;

/// <summary>Execution safety options for loading <c>.cameo</c> bench and mock scripts via <see cref="CameoEngine.CreateHermetic"/>.</summary>
/// <param name="MaxSteps">Deterministic VM step budget per evaluation (default 500,000).</param>
/// <param name="TypeCheck">When true, runs Cameo's static type and ISO 80000 unit dimension checker before execution.</param>
/// <param name="FileName">Logical file name reported in Cameo diagnostics.</param>
public sealed record CameoScriptBenchOptions(
    long MaxSteps = 500_000,
    bool TypeCheck = true,
    string FileName = "bench.cameo");

/// <summary>
/// First-class host integrating the <c>Cameo-script</c> deterministic DSL (<see cref="CameoEngine.CreateHermetic"/> +
/// <c>Cameo.Units</c> / <c>SharpUnits</c>) into BenchForge. Allows authoring unit-safe default mocks, time-driven
/// physics callbacks, sealed fail-safe <see cref="InstrumentHardLimits"/>, and model bindings in concise <c>.cameo</c> scripts.
/// </summary>
public static class CameoScriptBenchLoader
{
    /// <summary>
    /// Built-in canonical <c>.cameo</c> default mock bench script authored with native physical unit literals
    /// (<c>28.0V</c>, <c>500mA</c>, <c>14.0Ohm</c>, <c>10.0MHz</c>, <c>1.0uF</c>, <c>50mOhm</c>, <c>30s</c>)
    /// covering all 16 aerospace EGSE instrument classes and fail-safe hard limits.
    /// </summary>
    public const string DefaultMocksCameoScript = """
// BenchForge canonical default mocks authored in Cameo 1.0 with native SharpUnits literals.
bench.name("benchforge-cameo-default-mocks")
bench.sim_clock("Manual", 100.0)

// Time-aware spacecraft EPS bus load model (Ohm's law + quiescent current)
fn eps_bus_load(v: SharpUnits.Quantity, t_s: number) -> SharpUnits.Quantity {
    let load_i = (v / 14.0Ohm).in_unit("A")
    if v.in_unit("V").value > 3.0 {
        return load_i + 250mA
    }
    return load_i
}

// First-order thermal chamber step model driven by BenchSession.AdvanceSimulationTime
fn tvac_step(setpoint_c: number, current_c: number, dt_s: number) -> number {
    let alpha = 1.0 - math.exp(-dt_s / 60.0)
    return current_c + (setpoint_c - current_c) * alpha
}

bench.mock_psu("psu", load_r = 14.0Ohm, default_i = 500mA, load_fn = eps_bus_load)
bench.hard_limit("psu", min_v = 0.0V, max_v = 32.0V, max_i = 5.0A, max_p = 150.0W, auto_safe = true, note = "Default Cameo PSU ceiling")

bench.mock_smu("smu", load_r = 10.0Ohm, default_i = 100mA)
bench.hard_limit("smu", min_v = 0.0V, max_v = 28.0V, max_i = 2.0A, max_p = 40.0W, auto_safe = true, note = "Default Cameo SMU ceiling")

bench.mock_dmm("dmm", v = 28.0V, r = 100.0Ohm)

bench.mock_thermal("thermal", init_t = units.point(25.0, "degC"), step_fn = tvac_step)
bench.hard_limit("thermal", min_t = units.point(-55.0, "degC"), max_t = units.point(125.0, "degC"), note = "Default Cameo TVAC envelope")

bench.mock_fgen("fgen")
bench.hard_limit("fgen", min_f = 1.0Hz, max_f = 25.0MHz, max_v = 10.0V, note = "Default Cameo FGEN ceiling")

bench.mock_scope("scope", dc_offset = 3.3V, ripple = 8.0mV)
bench.mock_switch("switch")

bench.mock_eload("eload", source_v = 28.0V)
bench.hard_limit("eload", max_i = 10.0A, min_r = 1.0Ohm, max_p = 250.0W, note = "Default Cameo ELoad ceiling")

bench.mock_rf_siggen("rf_siggen")
bench.hard_limit("rf_siggen", min_f = 100.0MHz, max_f = 6.0GHz, max_p = bench.dbm(10.0), note = "Default Cameo RF SigGen ceiling")

bench.mock_spec_an("spec_an")
bench.mock_rf_pwrmeter("rf_pwrmeter", power = bench.dbm(0.0))
bench.mock_counter("counter", freq = 10.0MHz)

bench.mock_lcr("lcr", cap = 1.0uF, esr = 50mOhm)
bench.hard_limit("lcr", min_f = 20.0Hz, max_f = 2.0MHz, note = "Default Cameo LCR frequency envelope")

bench.mock_vna("vna")
bench.hard_limit("vna", min_f = 100.0MHz, max_f = 8.5GHz, max_p = bench.dbm(0.0), note = "Default Cameo VNA ceiling")

bench.mock_daq("daq", channels = 8)
bench.mock_dio("dio")
bench.mock_interlock("interlock", timeout = 30s)
""";

    /// <summary>Evaluate a hermetic <c>.cameo</c> bench script and apply its mocks, model bindings, simulation clock, and sealed fail-safe limits onto <paramref name="builder"/>.</summary>
    /// <param name="builder">Target bench builder.</param>
    /// <param name="cameoSource">Cameo 1.0 source text using the <c>bench.*</c> host API and native <c>SharpUnits</c> literals.</param>
    /// <param name="options">Optional execution limits and type-checker settings.</param>
    /// <returns>Railroad result confirming successful script evaluation and registration.</returns>
    public static BenchResult ApplyScript(
        BenchBuilder builder,
        string cameoSource,
        CameoScriptBenchOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        if (string.IsNullOrWhiteSpace(cameoSource))
            return BenchResult.Fail(BenchError.Validation("BF-CAMEO-EMPTY", "Cameo script source must not be empty."));

        var opts = options ?? new CameoScriptBenchOptions();
        var engine = CameoEngine.CreateHermetic(maxSteps: Math.Max(1_000, opts.MaxSteps), typeCheck: opts.TypeCheck);
        var callbackHost = new CameoCallbackRuntime(engine);
        var host = new CameoBenchScriptHost(builder, engine.State, callbackHost);
        engine.Expose("bench", host);

        var run = engine.TryRunString(cameoSource, opts.FileName);
        if (host.FirstError is { } hostErr)
        {
            if (!callbackHost.HasLiveCallbacks) engine.Dispose();
            return BenchResult.Fail(hostErr);
        }

        switch (run.Value)
        {
            case RunCompleted:
                break;
            case RunExited re when re.Code == 0:
                break;
            case CompileFailed cf:
                engine.Dispose();
                return BenchResult.Fail(BenchError.Validation(
                    "BF-CAMEO-COMPILE",
                    "Cameo compile error: " + string.Join("; ", cf.Diagnostics.Select(d => d.ToString()))));
            case RuntimeFailed rf:
                engine.Dispose();
                return BenchResult.Fail(BenchError.Validation(
                    "BF-CAMEO-RUNTIME",
                    $"Cameo runtime error: {rf.Message}"));
            case RunAborted ra:
                engine.Dispose();
                return BenchResult.Fail(BenchError.Validation(
                    "BF-CAMEO-ABORT",
                    $"Cameo script aborted: {ra.Reason}"));
            case RunExited re:
                engine.Dispose();
                return BenchResult.Fail(BenchError.Validation(
                    "BF-CAMEO-EXIT",
                    $"Cameo script exited with code {re.Code}."));
        }

        if (!callbackHost.HasLiveCallbacks)
            engine.Dispose();

        return BenchResult.Ok();
    }

    /// <summary>Build a sealed <see cref="BenchSession"/> directly from a <c>.cameo</c> bench script.</summary>
    /// <param name="cameoSource">Cameo 1.0 script text.</param>
    /// <param name="defaultBenchName">Fallback bench name when the script does not call <c>bench.name(...)</c>.</param>
    /// <param name="options">Optional execution limits and type-checker settings.</param>
    /// <param name="clock">Optional <see cref="TimeProvider"/>.</param>
    /// <returns>Railroad outcome containing the sealed <see cref="BenchSession"/>.</returns>
    public static BenchResult<BenchSession> BuildBenchFromScript(
        string cameoSource,
        string defaultBenchName = "cameo-bench",
        CameoScriptBenchOptions? options = null,
        TimeProvider? clock = null)
    {
        if (string.IsNullOrWhiteSpace(cameoSource))
            return BenchResult<BenchSession>.Fail(BenchError.Validation("BF-CAMEO-EMPTY", "Cameo script source must not be empty."));

        // Pre-scan optional bench.name("...") so BenchSession carries the script-declared name.
        string resolvedName = ExtractBenchName(cameoSource) ?? defaultBenchName;
        var builder = Bench.Create(resolvedName, clock);
        var apply = ApplyScript(builder, cameoSource, options);
        if (apply.IsFailure)
            return BenchResult<BenchSession>.Fail(apply.Error);

        try
        {
            return BenchResult<BenchSession>.Ok(builder.Build());
        }
        catch (BenchOperationException ex)
        {
            return BenchResult<BenchSession>.Fail(ex.Error);
        }
    }

    /// <summary>Load and execute a <c>.cameo</c> file from disk to build a sealed <see cref="BenchSession"/>.</summary>
    /// <param name="path">Path to the <c>.cameo</c> script file.</param>
    /// <param name="options">Optional execution options.</param>
    /// <param name="clock">Optional <see cref="TimeProvider"/>.</param>
    /// <returns>Railroad outcome containing the sealed <see cref="BenchSession"/>.</returns>
    public static BenchResult<BenchSession> BuildBenchFromFile(
        string path,
        CameoScriptBenchOptions? options = null,
        TimeProvider? clock = null)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return BenchResult<BenchSession>.Fail(BenchError.Validation("BF-CAMEO-FILE", $"Cameo script file not found: '{path}'."));

        string src = File.ReadAllText(path);
        var opts = (options ?? new CameoScriptBenchOptions()) with { FileName = Path.GetFileName(path) };
        return BuildBenchFromScript(src, Path.GetFileNameWithoutExtension(path), opts, clock);
    }

    /// <summary>Build the canonical 16-class default mock bench directly from <see cref="DefaultMocksCameoScript"/>.</summary>
    /// <param name="benchName">Optional bench name override.</param>
    /// <param name="clock">Optional <see cref="TimeProvider"/>.</param>
    /// <returns>Railroad outcome containing the sealed <see cref="BenchSession"/>.</returns>
    public static BenchResult<BenchSession> BuildDefaultCameoBench(
        string? benchName = null,
        TimeProvider? clock = null)
    {
        string script = string.IsNullOrWhiteSpace(benchName)
            ? DefaultMocksCameoScript
            : DefaultMocksCameoScript.Replace("\"benchforge-cameo-default-mocks\"", $"\"{benchName.Replace("\"", "")}\"");
        return BuildBenchFromScript(script, benchName ?? "benchforge-cameo-default-mocks", new CameoScriptBenchOptions(FileName: "default_mocks.cameo"), clock);
    }

    private static string? ExtractBenchName(string source)
    {
        foreach (string rawLine in source.Split('\n'))
        {
            string line = rawLine.Trim();
            if (!line.StartsWith("bench.name(", StringComparison.Ordinal)) continue;
            int firstQuote = line.IndexOf('"');
            int secondQuote = firstQuote >= 0 ? line.IndexOf('"', firstQuote + 1) : -1;
            if (firstQuote >= 0 && secondQuote > firstQuote + 1)
                return line.Substring(firstQuote + 1, secondQuote - firstQuote - 1);
        }
        return null;
    }
}

/// <summary>Fluent <c>BenchBuilder</c> extensions for applying real <c>Cameo-script</c> (<c>.cameo</c>) mock and bench files.</summary>
public static class CameoScriptBenchBuilderExtensions
{
    /// <summary>Evaluate a <c>.cameo</c> script with native physical units and apply its mocks, models, clock, and hard limits onto this builder.</summary>
    /// <param name="builder">Target bench builder.</param>
    /// <param name="cameoSource">Cameo 1.0 script source.</param>
    /// <param name="options">Optional Cameo execution limits.</param>
    /// <returns>This builder for fluent chaining.</returns>
    /// <exception cref="BenchOperationException">Thrown if the script fails static checking, unit validation, or limit tightening.</exception>
    public static BenchBuilder UseCameoScript(
        this BenchBuilder builder,
        string cameoSource,
        CameoScriptBenchOptions? options = null)
    {
        var res = CameoScriptBenchLoader.ApplyScript(builder, cameoSource, options);
        if (res.IsFailure)
            throw new BenchOperationException(res.Error);
        return builder;
    }

    /// <summary>Load and apply a <c>.cameo</c> file from disk onto this builder.</summary>
    /// <param name="builder">Target bench builder.</param>
    /// <param name="path">Path to the <c>.cameo</c> file.</param>
    /// <param name="options">Optional Cameo execution limits.</param>
    /// <returns>This builder for fluent chaining.</returns>
    /// <exception cref="BenchOperationException">Thrown if the file is missing or script execution fails.</exception>
    public static BenchBuilder UseCameoScriptFile(
        this BenchBuilder builder,
        string path,
        CameoScriptBenchOptions? options = null)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            throw new BenchOperationException(BenchError.Validation("BF-CAMEO-FILE", $"Cameo script file not found: '{path}'."));

        var opts = (options ?? new CameoScriptBenchOptions()) with { FileName = Path.GetFileName(path) };
        return builder.UseCameoScript(File.ReadAllText(path), opts);
    }
}

internal sealed class CameoCallbackRuntime(CameoEngine engine)
{
    private readonly Lock _gate = new();
    public CameoEngine Engine { get; } = engine;
    public bool HasLiveCallbacks { get; private set; }

    public void MarkLiveCallback() => HasLiveCallbacks = true;

    public T Invoke<T>(Func<LuaState, T> action)
    {
        using (_gate.EnterScope())
        {
            return action(Engine.State);
        }
    }
}

internal sealed class CameoBenchScriptHost(BenchBuilder builder, LuaState state, CameoCallbackRuntime callbacks)
{
    public BenchError? FirstError { get; private set; }
    public string? DeclaredBenchName { get; private set; }

    [Expose("name")]
    public void Name(string benchName)
    {
        if (!string.IsNullOrWhiteSpace(benchName))
            DeclaredBenchName = benchName.Trim();
    }

    [Expose("dbm")]
    public Value Dbm(double dbmValue)
    {
        double watts = Math.Pow(10.0, (dbmValue - 30.0) / 10.0);
        return CameoUnitBridge.MakeQuantity(state, watts, "W");
    }

    [Expose("sim_clock")]
    public void SimClock(string mode = "Manual", double speed = 1.0)
    {
        if (FirstError is not null) return;
        try
        {
            var clock = new AdjustableSimulationClock(speed: speed);
            if (string.Equals(mode, "RealTime", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(mode, "Accelerated", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(mode, "Slowed", StringComparison.OrdinalIgnoreCase))
                clock.Start();
            else if (string.Equals(mode, "Paused", StringComparison.OrdinalIgnoreCase))
                clock.Pause();
            builder.WithSimulationClock(clock);
        }
        catch (Exception ex)
        {
            FirstError = BenchError.Validation("BF-CAMEO-TIME", $"Invalid bench.sim_clock: {ex.Message}");
        }
    }

    [Expose("hard_limit")]
    public void HardLimit(
        string role,
        Value max_v = default,
        Value min_v = default,
        Value max_i = default,
        Value min_i = default,
        Value max_p = default,
        Value min_f = default,
        Value max_f = default,
        Value min_t = default,
        Value max_t = default,
        Value min_r = default,
        Value max_r = default,
        bool require_compliance = true,
        bool auto_safe = false,
        string? note = null)
    {
        if (FirstError is not null) return;
        try
        {
            var limits = new InstrumentHardLimits(
                MaxVoltage: max_v.IsNil ? null : CameoUnitBridge.ToElectricPotential(state, max_v, "max_v"),
                MinVoltage: min_v.IsNil ? null : CameoUnitBridge.ToElectricPotential(state, min_v, "min_v"),
                MaxCurrent: max_i.IsNil ? null : CameoUnitBridge.ToElectricCurrent(state, max_i, "max_i"),
                MinCurrent: min_i.IsNil ? null : CameoUnitBridge.ToElectricCurrent(state, min_i, "min_i"),
                MaxPower: max_p.IsNil ? null : CameoUnitBridge.ToPower(state, max_p, "max_p"),
                MinFrequency: min_f.IsNil ? null : CameoUnitBridge.ToFrequency(state, min_f, "min_f"),
                MaxFrequency: max_f.IsNil ? null : CameoUnitBridge.ToFrequency(state, max_f, "max_f"),
                MinTemperature: min_t.IsNil ? null : CameoUnitBridge.ToTemperature(state, min_t, "min_t"),
                MaxTemperature: max_t.IsNil ? null : CameoUnitBridge.ToTemperature(state, max_t, "max_t"),
                MinResistance: min_r.IsNil ? null : CameoUnitBridge.ToElectricResistance(state, min_r, "min_r"),
                MaxResistance: max_r.IsNil ? null : CameoUnitBridge.ToElectricResistance(state, max_r, "max_r"),
                RequireComplianceBeforeOutputOn: require_compliance,
                AutoSafeOnViolation: auto_safe,
                PolicyNote: note);
            builder.WithHardLimits(role, limits);
        }
        catch (BenchOperationException ex)
        {
            FirstError = ex.Error;
        }
        catch (Exception ex)
        {
            FirstError = BenchError.Validation("BF-CAMEO-UNIT", $"bench.hard_limit('{role}'): {ex.Message}", role);
        }
    }

    [Expose("model")]
    public void Model(string role, string model_name, string endpoint = "mock")
    {
        if (FirstError is not null) return;
        var res = Bench.CreateModelInstrument(role, model_name, endpoint);
        if (res.IsFailure) { FirstError = res.Error; return; }
        builder.AddInstrument(res.Value);
    }

    [Expose("mock_psu")]
    public void MockPsu(string role, Value load_r = default, Value default_i = default, Value load_fn = default) =>
        AddScriptedSmu(role, load_r, default_i, load_fn);

    [Expose("mock_smu")]
    public void MockSmu(string role, Value load_r = default, Value default_i = default, Value load_fn = default) =>
        AddScriptedSmu(role, load_r, default_i, load_fn);

    [Expose("mock_dmm")]
    public void MockDmm(string role, Value v = default, Value r = default, Value measure_v_fn = default)
    {
        if (FirstError is not null) return;
        try
        {
            var nomV = v.IsNil ? ElectricPotential.FromVolts(0.0) : CameoUnitBridge.ToElectricPotential(state, v, "v");
            var nomR = r.IsNil ? ElectricResistance.FromOhms(100.0) : CameoUnitBridge.ToElectricResistance(state, r, "r");
            if (measure_v_fn.Kind == ValueKind.Function)
            {
                callbacks.MarkLiveCallback();
                builder.AddInstrument(new CameoScriptedDmm(role, nomV, nomR, callbacks, measure_v_fn));
            }
            else
            {
                builder.AddMockDmm(role, nomV, nomR);
            }
        }
        catch (Exception ex)
        {
            FirstError = BenchError.Validation("BF-CAMEO-UNIT", $"bench.mock_dmm('{role}'): {ex.Message}", role);
        }
    }

    [Expose("mock_thermal")]
    public void MockThermal(string role, Value init_t = default, Value step_fn = default)
    {
        if (FirstError is not null) return;
        try
        {
            var initial = init_t.IsNil ? Temperature.FromDegreesCelsius(25.0) : CameoUnitBridge.ToTemperature(state, init_t, "init_t");
            if (step_fn.Kind == ValueKind.Function)
            {
                callbacks.MarkLiveCallback();
                builder.AddInstrument(new CameoScriptedThermal(role, initial, callbacks, step_fn));
            }
            else
            {
                builder.AddMockThermal(role, initial);
            }
        }
        catch (Exception ex)
        {
            FirstError = BenchError.Validation("BF-CAMEO-UNIT", $"bench.mock_thermal('{role}'): {ex.Message}", role);
        }
    }

    [Expose("mock_fgen")]
    public void MockFgen(string role)
    {
        if (FirstError is not null) return;
        builder.AddMockFunctionGenerator(role);
    }

    [Expose("mock_scope")]
    public void MockScope(string role, Value dc_offset = default, Value ripple = default, int samples = 1024)
    {
        if (FirstError is not null) return;
        try
        {
            var offset = dc_offset.IsNil ? ElectricPotential.FromVolts(3.3) : CameoUnitBridge.ToElectricPotential(state, dc_offset, "dc_offset");
            var rip = ripple.IsNil ? ElectricPotential.FromMillivolts(8.0) : CameoUnitBridge.ToElectricPotential(state, ripple, "ripple");
            builder.AddMockOscilloscope(role, offset, rip, samples);
        }
        catch (Exception ex)
        {
            FirstError = BenchError.Validation("BF-CAMEO-UNIT", $"bench.mock_scope('{role}'): {ex.Message}", role);
        }
    }

    [Expose("mock_switch")]
    public void MockSwitch(string role)
    {
        if (FirstError is not null) return;
        builder.AddMockSwitchMatrix(role);
    }

    [Expose("mock_eload")]
    public void MockEload(string role, Value source_v = default)
    {
        if (FirstError is not null) return;
        try
        {
            var src = source_v.IsNil ? ElectricPotential.FromVolts(28.0) : CameoUnitBridge.ToElectricPotential(state, source_v, "source_v");
            builder.AddMockElectronicLoad(role, src);
        }
        catch (Exception ex)
        {
            FirstError = BenchError.Validation("BF-CAMEO-UNIT", $"bench.mock_eload('{role}'): {ex.Message}", role);
        }
    }

    [Expose("mock_rf_siggen")]
    public void MockRfSigGen(string role)
    {
        if (FirstError is not null) return;
        builder.AddMockRfSignalGenerator(role);
    }

    [Expose("mock_spec_an")]
    public void MockSpecAn(string role)
    {
        if (FirstError is not null) return;
        builder.AddMockSpectrumAnalyzer(role);
    }

    [Expose("mock_rf_pwrmeter")]
    public void MockRfPowerMeter(string role, Value power = default)
    {
        if (FirstError is not null) return;
        try
        {
            var p = power.IsNil ? Power.FromMilliwatts(1m) : CameoUnitBridge.ToPower(state, power, "power");
            builder.AddMockRfPowerMeter(role, p);
        }
        catch (Exception ex)
        {
            FirstError = BenchError.Validation("BF-CAMEO-UNIT", $"bench.mock_rf_pwrmeter('{role}'): {ex.Message}", role);
        }
    }

    [Expose("mock_counter")]
    public void MockCounter(string role, Value freq = default)
    {
        if (FirstError is not null) return;
        try
        {
            var f = freq.IsNil ? Frequency.FromMegahertz(10.0) : CameoUnitBridge.ToFrequency(state, freq, "freq");
            builder.AddMockFrequencyCounter(role, f);
        }
        catch (Exception ex)
        {
            FirstError = BenchError.Validation("BF-CAMEO-UNIT", $"bench.mock_counter('{role}'): {ex.Message}", role);
        }
    }

    [Expose("mock_lcr")]
    public void MockLcr(string role, Value cap = default, Value esr = default)
    {
        if (FirstError is not null) return;
        try
        {
            var c = cap.IsNil ? ElectricCapacitance.FromMicrofarads(1.0) : CameoUnitBridge.ToElectricCapacitance(state, cap, "cap");
            var r = esr.IsNil ? ElectricResistance.FromMilliohms(50.0) : CameoUnitBridge.ToElectricResistance(state, esr, "esr");
            builder.AddMockLcrMeter(role, c, r);
        }
        catch (Exception ex)
        {
            FirstError = BenchError.Validation("BF-CAMEO-UNIT", $"bench.mock_lcr('{role}'): {ex.Message}", role);
        }
    }

    [Expose("mock_vna")]
    public void MockVna(string role)
    {
        if (FirstError is not null) return;
        builder.AddMockVna(role);
    }

    [Expose("mock_daq")]
    public void MockDaq(string role, int channels = 8)
    {
        if (FirstError is not null) return;
        builder.AddMockDaq(role, channels);
    }

    [Expose("mock_dio")]
    public void MockDio(string role)
    {
        if (FirstError is not null) return;
        builder.AddMockDigitalIo(role);
    }

    [Expose("mock_interlock")]
    public void MockInterlock(string role, Value timeout = default)
    {
        if (FirstError is not null) return;
        try
        {
            TimeSpan? wd = timeout.IsNil ? null : CameoUnitBridge.ToDuration(state, timeout, "timeout");
            builder.AddMockSafetyInterlock(role, wd);
        }
        catch (Exception ex)
        {
            FirstError = BenchError.Validation("BF-CAMEO-UNIT", $"bench.mock_interlock('{role}'): {ex.Message}", role);
        }
    }

    private void AddScriptedSmu(string role, Value loadR, Value defaultI, Value loadFn)
    {
        if (FirstError is not null) return;
        try
        {
            var r = loadR.IsNil ? ElectricResistance.FromOhms(10.0) : CameoUnitBridge.ToElectricResistance(state, loadR, "load_r");
            var i = defaultI.IsNil ? ElectricCurrent.FromMilliamperes(100.0) : CameoUnitBridge.ToElectricCurrent(state, defaultI, "default_i");
            if (loadFn.Kind == ValueKind.Function)
            {
                callbacks.MarkLiveCallback();
                builder.AddInstrument(new CameoScriptedPowerSupply(role, r, i, callbacks, loadFn));
            }
            else
            {
                builder.AddMockSmu(role, r, i);
            }
        }
        catch (Exception ex)
        {
            FirstError = BenchError.Validation("BF-CAMEO-UNIT", $"bench.mock_psu('{role}'): {ex.Message}", role);
        }
    }
}

internal sealed class CameoScriptedPowerSupply(
    string role,
    ElectricResistance fallbackLoadR,
    ElectricCurrent defaultCurrentLimit,
    CameoCallbackRuntime runtime,
    Value loadFn) : IBenchSourceMeasureUnit, IBenchMockControl, ISimulationTimeAware
{
    private readonly Lock _gate = new();
    private double _setVoltageV;
    private double _currentLimitA = defaultCurrentLimit.Amperes;
    private bool _outputEnabled;
    private double _elapsedSeconds;
    private BenchError? _nextFault;

    public string Role { get; } = role;
    public InstrumentIdentity Identity { get; } = new("BenchForge-Cameo", "CameoScriptedPSU", $"CAMEO-{role}", "1.0");
    public InstrumentBackend Backend => InstrumentBackend.Simulated;
    public InstrumentCalibrationInfo? Calibration => null;

    public BenchInstrumentDescriptor Describe() => new(
        Role, "SMU", Identity, Backend,
        ["SetVoltage", "GetVoltage", "SetCurrentLimit", "GetCurrentLimit", "MeasureVoltage", "MeasureCurrent", "SetOutputEnabled", "IsComplianceTripped", "SafeState", "CameoScripted"]);

    public void OnSimulationTimeAdvanced(TimeSpan totalElapsed, TimeSpan delta)
    {
        using (_gate.EnterScope()) { _elapsedSeconds = totalElapsed.TotalSeconds; }
    }

    public void InjectNextFault(BenchError? fault) { using (_gate.EnterScope()) { _nextFault = fault; } }
    public void ClearFaults() { using (_gate.EnterScope()) { _nextFault = null; } }

    private BenchError? Consume() { var e = _nextFault; _nextFault = null; return e; }

    public Task<BenchResult> SetVoltageAsync(ElectricPotential voltage, int channel = 1, CancellationToken cancellationToken = default)
    {
        using (_gate.EnterScope())
        {
            if (Consume() is { } e) return Task.FromResult(BenchResult.Fail(e));
            _setVoltageV = voltage.Volts;
            return Task.FromResult(BenchResult.Ok());
        }
    }

    public Task<BenchResult<ElectricPotential>> GetVoltageAsync(int channel = 1, CancellationToken cancellationToken = default)
    {
        using (_gate.EnterScope())
        {
            if (Consume() is { } e) return Task.FromResult(BenchResult<ElectricPotential>.Fail(e));
            return Task.FromResult(BenchResult<ElectricPotential>.Ok(ElectricPotential.FromVolts(_setVoltageV)));
        }
    }

    public Task<BenchResult> SetCurrentLimitAsync(ElectricCurrent currentLimit, int channel = 1, CancellationToken cancellationToken = default)
    {
        using (_gate.EnterScope())
        {
            if (Consume() is { } e) return Task.FromResult(BenchResult.Fail(e));
            _currentLimitA = currentLimit.Amperes;
            return Task.FromResult(BenchResult.Ok());
        }
    }

    public Task<BenchResult<ElectricCurrent>> GetCurrentLimitAsync(int channel = 1, CancellationToken cancellationToken = default)
    {
        using (_gate.EnterScope())
        {
            if (Consume() is { } e) return Task.FromResult(BenchResult<ElectricCurrent>.Fail(e));
            return Task.FromResult(BenchResult<ElectricCurrent>.Ok(ElectricCurrent.FromAmperes(_currentLimitA)));
        }
    }

    public Task<BenchResult> SetOutputEnabledAsync(bool enabled, int channel = 1, CancellationToken cancellationToken = default)
    {
        using (_gate.EnterScope())
        {
            if (Consume() is { } e) return Task.FromResult(BenchResult.Fail(e));
            _outputEnabled = enabled;
            return Task.FromResult(BenchResult.Ok());
        }
    }

    public Task<BenchResult<bool>> GetOutputEnabledAsync(int channel = 1, CancellationToken cancellationToken = default)
    {
        using (_gate.EnterScope())
        {
            if (Consume() is { } e) return Task.FromResult(BenchResult<bool>.Fail(e));
            return Task.FromResult(BenchResult<bool>.Ok(_outputEnabled));
        }
    }

    public Task<BenchResult<ElectricPotential>> MeasureVoltageAsync(int channel = 1, CancellationToken cancellationToken = default)
    {
        var (_, vMeas, _) = EvaluateState();
        return Task.FromResult(BenchResult<ElectricPotential>.Ok(ElectricPotential.FromVolts(vMeas)));
    }

    public Task<BenchResult<ElectricCurrent>> MeasureCurrentAsync(int channel = 1, CancellationToken cancellationToken = default)
    {
        var (iMeas, _, _) = EvaluateState();
        return Task.FromResult(BenchResult<ElectricCurrent>.Ok(ElectricCurrent.FromAmperes(iMeas)));
    }

    public Task<BenchResult<bool>> IsComplianceTrippedAsync(int channel = 1, CancellationToken cancellationToken = default)
    {
        var (_, _, tripped) = EvaluateState();
        return Task.FromResult(BenchResult<bool>.Ok(tripped));
    }

    public Task<BenchResult> SafeStateAsync(CancellationToken cancellationToken = default)
    {
        using (_gate.EnterScope()) { _outputEnabled = false; _setVoltageV = 0.0; }
        return Task.FromResult(BenchResult.Ok());
    }

    private (double CurrentA, double VoltageV, bool ComplianceTripped) EvaluateState()
    {
        double setV, limA, tSec;
        bool on;
        using (_gate.EnterScope())
        {
            setV = _setVoltageV;
            limA = _currentLimitA;
            on = _outputEnabled;
            tSec = _elapsedSeconds;
        }
        if (!on) return (0.0, 0.0, false);

        double rawI = runtime.Invoke(s =>
        {
            Value vQty = CameoUnitBridge.MakeQuantity(s, setV, "V");
            Value[] res = s.Call(loadFn, [vQty, Value.FromFloat(tSec)]);
            if (res.Length == 0) return setV / Math.Max(1e-6, fallbackLoadR.Ohms);
            return CameoUnitBridge.ToElectricCurrent(s, res[0], "load_fn").Amperes;
        });

        rawI = Math.Max(0.0, rawI);
        if (rawI > limA)
        {
            double clampedV = rawI > 1e-9 ? setV * (limA / rawI) : 0.0;
            return (limA, clampedV, true);
        }
        return (rawI, setV, false);
    }
}

internal sealed class CameoScriptedDmm(
    string role,
    ElectricPotential nominalV,
    ElectricResistance nominalR,
    CameoCallbackRuntime runtime,
    Value measureVFn) : IBenchDigitalMultimeter, IBenchMockControl, ISimulationTimeAware
{
    private readonly Lock _gate = new();
    private double _elapsedSeconds;
    private BenchError? _nextFault;

    public string Role { get; } = role;
    public InstrumentIdentity Identity { get; } = new("BenchForge-Cameo", "CameoScriptedDMM", $"CAMEO-{role}", "1.0");
    public InstrumentBackend Backend => InstrumentBackend.Simulated;
    public InstrumentCalibrationInfo? Calibration => null;

    public BenchInstrumentDescriptor Describe() => new(
        Role, "DMM", Identity, Backend,
        ["MeasureDcVoltage", "MeasureDcCurrent", "MeasureResistance", "SafeState", "CameoScripted"]);

    public void OnSimulationTimeAdvanced(TimeSpan totalElapsed, TimeSpan delta)
    {
        using (_gate.EnterScope()) { _elapsedSeconds = totalElapsed.TotalSeconds; }
    }

    public void InjectNextFault(BenchError? fault) { using (_gate.EnterScope()) { _nextFault = fault; } }
    public void ClearFaults() { using (_gate.EnterScope()) { _nextFault = null; } }

    public Task<BenchResult<ElectricPotential>> MeasureDcVoltageAsync(CancellationToken cancellationToken = default)
    {
        double tSec;
        using (_gate.EnterScope())
        {
            if (_nextFault is { } e) { _nextFault = null; return Task.FromResult(BenchResult<ElectricPotential>.Fail(e)); }
            tSec = _elapsedSeconds;
        }
        var measured = runtime.Invoke(s =>
        {
            Value[] res = s.Call(measureVFn, [Value.FromFloat(tSec)]);
            return res.Length > 0 ? CameoUnitBridge.ToElectricPotential(s, res[0], "measure_v_fn") : nominalV;
        });
        return Task.FromResult(BenchResult<ElectricPotential>.Ok(measured));
    }

    public Task<BenchResult<ElectricCurrent>> MeasureDcCurrentAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(BenchResult<ElectricCurrent>.Ok(ElectricCurrent.Zero));

    public Task<BenchResult<ElectricResistance>> MeasureResistanceAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(BenchResult<ElectricResistance>.Ok(nominalR));

    public Task<BenchResult> SafeStateAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(BenchResult.Ok());
}

internal sealed class CameoScriptedThermal(
    string role,
    Temperature initialTemp,
    CameoCallbackRuntime runtime,
    Value stepFn) : IBenchThermalController, IBenchMockControl, ISimulationTimeAware
{
    private readonly Lock _gate = new();
    private double _setpointC = initialTemp.DegreesCelsius;
    private double _currentC = initialTemp.DegreesCelsius;
    private BenchError? _nextFault;

    public string Role { get; } = role;
    public InstrumentIdentity Identity { get; } = new("BenchForge-Cameo", "CameoScriptedThermal", $"CAMEO-{role}", "1.0");
    public InstrumentBackend Backend => InstrumentBackend.Simulated;
    public InstrumentCalibrationInfo? Calibration => null;

    public BenchInstrumentDescriptor Describe() => new(
        Role, "THERMAL", Identity, Backend,
        ["SetSetpoint", "MeasureTemperature", "SafeState", "CameoScripted"]);

    public void InjectNextFault(BenchError? fault) { using (_gate.EnterScope()) { _nextFault = fault; } }
    public void ClearFaults() { using (_gate.EnterScope()) { _nextFault = null; } }

    public void OnSimulationTimeAdvanced(TimeSpan totalElapsed, TimeSpan delta)
    {
        if (delta <= TimeSpan.Zero) return;
        double sp, cur;
        using (_gate.EnterScope()) { sp = _setpointC; cur = _currentC; }

        double nextC = runtime.Invoke(s =>
        {
            Value[] res = s.Call(stepFn, [Value.FromFloat(sp), Value.FromFloat(cur), Value.FromFloat(delta.TotalSeconds)]);
            if (res.Length == 0) return cur;
            return CameoUnitBridge.ToTemperature(s, res[0], "step_fn").DegreesCelsius;
        });

        using (_gate.EnterScope()) { _currentC = nextC; }
    }

    public Task<BenchResult> SetSetpointAsync(Temperature target, CancellationToken cancellationToken = default)
    {
        using (_gate.EnterScope())
        {
            if (_nextFault is { } e) { _nextFault = null; return Task.FromResult(BenchResult.Fail(e)); }
            _setpointC = target.DegreesCelsius;
            return Task.FromResult(BenchResult.Ok());
        }
    }

    public Task<BenchResult<Temperature>> MeasureTemperatureAsync(CancellationToken cancellationToken = default)
    {
        using (_gate.EnterScope())
        {
            if (_nextFault is { } e) { _nextFault = null; return Task.FromResult(BenchResult<Temperature>.Fail(e)); }
            return Task.FromResult(BenchResult<Temperature>.Ok(Temperature.FromDegreesCelsius(_currentC)));
        }
    }

    public Task<BenchResult> SafeStateAsync(CancellationToken cancellationToken = default)
    {
        using (_gate.EnterScope()) { _setpointC = 25.0; }
        return Task.FromResult(BenchResult.Ok());
    }
}
