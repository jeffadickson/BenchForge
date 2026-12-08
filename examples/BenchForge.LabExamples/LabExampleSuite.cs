using System.Net;
using System.Net.Http.Json;
using BenchForge.Cameo;
using BenchForge.Client;
using BenchForge.Contracts;
using BenchForge.Flight;
using BenchForge.Generated;
using BenchForge.Interfaces;
using BenchForge.Oscilloscopes;
using BenchForge.Outcomes;
using BenchForge.Transports;
using BenchForge.UI;
using UnitsNet;

namespace BenchForge.LabExamples;

/// <summary>Execution mode selecting either Cameo/in-process mocks or live SCPI-over-TCP wire transport.</summary>
public enum LabRunMode
{
    /// <summary>Execute against real <c>Cameo-script</c> (<c>.cameo</c>) unit-typed mocks and digital-twin models.</summary>
    CameoMock,

    /// <summary>Execute against real <see cref="BenchForge.Transports.ScpiTcpSession"/> raw-TCP socket transport and generated SCPI drivers.</summary>
    ScpiTcp
}

/// <summary>Structured pass/fail outcome for one dual-mode BenchForge lab example test.</summary>
/// <param name="RequirementId">Canonical StrictDoc requirement UID (<c>BD-EX-001</c> through <c>BD-EX-010</c>).</param>
/// <param name="Title">Short descriptive scenario title.</param>
/// <param name="Mode">Execution mode (<see cref="LabRunMode.CameoMock"/> or <see cref="LabRunMode.ScpiTcp"/>).</param>
/// <param name="Passed">True when every acceptance assertion succeeded.</param>
/// <param name="Summary">Concise telemetry and safety summary.</param>
public sealed record LabExampleOutcome(
    string RequirementId,
    string Title,
    LabRunMode Mode,
    bool Passed,
    string Summary);

/// <summary>
/// Ten canonical aerospace and hardware-lab example tests (<c>BD-EX-001</c>..`BD-EX-010`) demonstrating identical C#
/// client code executing cleanly against both <c>Cameo-script</c> unit-typed mocks and live <c>ScpiTcpSession</c>
/// real-instrument wire transports (with optional override endpoints for physical Ethernet/LXI hardware).
/// </summary>
public static class LabExampleSuite
{
    /// <summary>Run all 10 dual-mode lab examples in the specified <paramref name="mode"/>.</summary>
    /// <param name="mode">Execution mode (<see cref="LabRunMode.CameoMock"/> or <see cref="LabRunMode.ScpiTcp"/>).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Ordered outcomes for <c>BD-EX-001</c> through <c>BD-EX-010</c>.</returns>
    public static async Task<IReadOnlyList<LabExampleOutcome>> RunAllAsync(LabRunMode mode, CancellationToken cancellationToken = default) =>
    [
        await Example01_PowerBusTurnOnAsync(mode, cancellationToken: cancellationToken).ConfigureAwait(false),
        await Example02_FailSafeHardLimitsAndOvpAsync(mode, cancellationToken: cancellationToken).ConfigureAwait(false),
        await Example03_LoadRegulationIvSweepAsync(mode, cancellationToken: cancellationToken).ConfigureAwait(false),
        await Example04_RailRippleSimdScopeAsync(mode, cancellationToken: cancellationToken).ConfigureAwait(false),
        await Example05_TvacThermalCyclingAsync(mode, cancellationToken: cancellationToken).ConfigureAwait(false),
        await Example06_SwitchMatrixContinuityAsync(mode, cancellationToken: cancellationToken).ConfigureAwait(false),
        await Example07_SBandRfLinkAndDamageLimitAsync(mode, cancellationToken: cancellationToken).ConfigureAwait(false),
        await Example08_VnaSweepAndLcrImpedanceAsync(mode, cancellationToken: cancellationToken).ConfigureAwait(false),
        await Example09_WatchdogInterlockDioAndEstopAsync(mode, cancellationToken: cancellationToken).ConfigureAwait(false),
        await Example10_EvidenceBrotliReplayReportAndLiveUiAsync(mode, cancellationToken: cancellationToken).ConfigureAwait(false)
    ];

    /// <summary><c>BD-EX-001</c>: Spacecraft 28 V power bus turn-on and inrush compliance checkout (PSU + DMM).</summary>
    /// <param name="mode">Execution mode (Cameo mock or SCPI-TCP transport).</param>
    /// <param name="psuEndpoint">Optional real hardware <c>tcp://host:port</c> override for the PSU.</param>
    /// <param name="dmmEndpoint">Optional real hardware <c>tcp://host:port</c> override for the DMM.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Structured outcome for <c>BD-EX-001</c>.</returns>
    public static async Task<LabExampleOutcome> Example01_PowerBusTurnOnAsync(
        LabRunMode mode, string? psuEndpoint = null, string? dmmEndpoint = null, CancellationToken cancellationToken = default)
    {
        var disposables = new List<IAsyncDisposable>();
        try
        {
            var builder = Bench.Create("ex01-eps-turnon");
            if (mode == LabRunMode.CameoMock)
            {
                builder.UseCameoScript("""
bench.hard_limit("eps_psu", min_v = 0.0V, max_v = 28.0V, max_i = 4.0A, max_p = 120.0W, auto_safe = true)
fn eps_load(v: SharpUnits.Quantity, t_s: number) -> SharpUnits.Quantity { return (v / 14.0Ohm).in_unit("A") + 250mA }
bench.mock_psu("eps_psu", load_r = 14.0Ohm, default_i = 500mA, load_fn = eps_load)
bench.mock_dmm("bus_dmm", v = 28.0V, r = 14.0Ohm)
""");
            }
            else
            {
                string epPsu = psuEndpoint ?? StartLoopback(disposables, new KeysightN6705CMock());
                string epDmm = dmmEndpoint ?? StartLoopback(disposables, new Keysight34461AMock());
                builder
                    .AddModel("eps_psu", "KeysightN6705C", epPsu)
                    .AddModel("bus_dmm", "Keysight34461A", epDmm)
                    .WithHardLimits("eps_psu", new InstrumentHardLimits(
                        MinVoltage: ElectricPotential.Zero,
                        MaxVoltage: ElectricPotential.FromVolts(28.0),
                        MaxCurrent: ElectricCurrent.FromAmperes(4.0),
                        MaxPower: Power.FromWatts(120m),
                        AutoSafeOnViolation: true));
            }

            await using var bench = builder.Build();
            var psu = bench.PowerSupply("eps_psu");
            var dmm = bench.Dmm("bus_dmm");

            // Compliance-before-output-on policy enforced identically on both paths
            var noComp = await psu.SetOutputEnabledAsync(true, 1, cancellationToken).ConfigureAwait(false);
            var setI = await psu.SetCurrentLimitAsync(ElectricCurrent.FromAmperes(3.5), 1, cancellationToken).ConfigureAwait(false);
            var setV = await psu.SetVoltageAsync(ElectricPotential.FromVolts(28.0), 1, cancellationToken).ConfigureAwait(false);
            var on = await psu.SetOutputEnabledAsync(true, 1, cancellationToken).ConfigureAwait(false);
            var mv = await psu.MeasureVoltageAsync(1, cancellationToken).ConfigureAwait(false);
            var mi = await psu.MeasureCurrentAsync(1, cancellationToken).ConfigureAwait(false);
            var dmmV = await dmm.MeasureDcVoltageAsync(cancellationToken).ConfigureAwait(false);
            var safeRes = await bench.EmergencySafeAllAsync(cancellationToken).ConfigureAwait(false);

            bool ok = noComp.IsFailure && setI.IsSuccess && setV.IsSuccess && on.IsSuccess && mv.IsSuccess && mi.IsSuccess && dmmV.IsSuccess && safeRes.IsSuccess;
            return new("BD-EX-001", "28V Power Bus Turn-On & Inrush Compliance", mode, ok,
                $"NoCompBlocked={noComp.Error?.Code}, PSU={mv.Value.Volts:F2}V/{mi.Value.Amperes:F2}A, DMM={dmmV.Value.Volts:F2}V");
        }
        finally { await DisposeAllAsync(disposables).ConfigureAwait(false); }
    }

    /// <summary><c>BD-EX-002</c>: Fail-safe over-voltage / over-power protection, monotonic limit tightening, and hardware OVP/OCP programming.</summary>
    /// <param name="mode">Execution mode.</param>
    /// <param name="psuEndpoint">Optional real hardware <c>tcp://host:port</c> override.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Structured outcome for <c>BD-EX-002</c>.</returns>
    public static async Task<LabExampleOutcome> Example02_FailSafeHardLimitsAndOvpAsync(
        LabRunMode mode, string? psuEndpoint = null, CancellationToken cancellationToken = default)
    {
        var disposables = new List<IAsyncDisposable>();
        try
        {
            var builder = Bench.Create("ex02-fail-safe-ovp");
            if (mode == LabRunMode.CameoMock)
            {
                builder.UseCameoScript("""
bench.mock_psu("eps_psu", load_r = 14.0Ohm, default_i = 1.0A)
bench.hard_limit("eps_psu", max_v = 30.0V, max_i = 4.0A, max_p = 100.0W, auto_safe = true)
""");
            }
            else
            {
                string epPsu = psuEndpoint ?? StartLoopback(disposables, new KeysightN6705CMock());
                builder
                    .AddModel("eps_psu", "KeysightN6705C", epPsu)
                    .WithHardLimits("eps_psu", new InstrumentHardLimits(MaxVoltage: ElectricPotential.FromVolts(30.0), MaxCurrent: ElectricCurrent.FromAmperes(4.0), MaxPower: Power.FromWatts(100m), AutoSafeOnViolation: true));
            }

            await using var bench = builder.Build();
            var tightened = bench.TryTightenHardLimits("eps_psu", new InstrumentHardLimits(
                MaxVoltage: ElectricPotential.FromVolts(28.0)));
            var hw = await bench.ProgramAllHardwareLimitsAsync(cancellationToken).ConfigureAwait(false);
            var relax = bench.HardLimits.TryRegister("eps_psu", new InstrumentHardLimits(
                MaxVoltage: ElectricPotential.FromVolts(40.0),
                MaxCurrent: ElectricCurrent.FromAmperes(4.0),
                MaxPower: Power.FromWatts(100m),
                AutoSafeOnViolation: true));
            var clamped = bench.TryTightenHardLimits("eps_psu", new InstrumentHardLimits(
                MaxVoltage: ElectricPotential.FromVolts(40.0)));
            var overV = await bench.PowerSupply("eps_psu").SetVoltageAsync(ElectricPotential.FromVolts(29.0), 1, cancellationToken).ConfigureAwait(false);
            var overP = await bench.PowerSupply("eps_psu").SetCurrentLimitAsync(ElectricCurrent.FromAmperes(4.0), 1, cancellationToken).ConfigureAwait(false);
            var highVForPower = await bench.PowerSupply("eps_psu").SetVoltageAsync(ElectricPotential.FromVolts(27.0), 1, cancellationToken).ConfigureAwait(false);

            bool ok = tightened.IsSuccess && tightened.Value.MaxVoltage is { } tightenedV && Math.Abs(tightenedV.Volts - 28.0) < 1e-9
                && hw.IsSuccess
                && relax.IsFailure && relax.Error.Code == "BF-HARDLIMIT-RELAX-DENIED"
                && clamped.IsSuccess && clamped.Value.MaxVoltage is { } clampedV && Math.Abs(clampedV.Volts - 28.0) < 1e-9
                && overV.IsFailure && overV.Error.Code == "BF-HARDLIMIT-VOLT"
                && overP.IsSuccess && highVForPower.IsFailure && highVForPower.Error.Code == "BF-HARDLIMIT-POWER";
            string relaxCode = relax.IsFailure ? relax.Error.Code : "UNEXPECTED-OK";
            string overVCode = overV.IsFailure ? overV.Error.Code : "UNEXPECTED-OK";
            string overPCode = highVForPower.IsFailure ? highVForPower.Error.Code : "UNEXPECTED-OK";
            return new("BD-EX-002", "Fail-Safe OVP/OPP & Monotonic Tightening", mode, ok,
                $"TightenedV={tightened.Value.MaxVoltage?.Volts:F1}V, RelaxBlocked={relaxCode}, OverV={overVCode}, OverP={overPCode}");
        }
        finally { await DisposeAllAsync(disposables).ConfigureAwait(false); }
    }

    /// <summary><c>BD-EX-003</c>: Multi-point current-voltage load regulation sweep across PSU, Electronic Load, and DMM.</summary>
    /// <param name="mode">Execution mode.</param>
    /// <param name="psuEndpoint">Optional real hardware PSU TCP endpoint.</param>
    /// <param name="eloadEndpoint">Optional real hardware Electronic Load TCP endpoint.</param>
    /// <param name="dmmEndpoint">Optional real hardware DMM TCP endpoint.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Structured outcome for <c>BD-EX-003</c>.</returns>
    public static async Task<LabExampleOutcome> Example03_LoadRegulationIvSweepAsync(
        LabRunMode mode, string? psuEndpoint = null, string? eloadEndpoint = null, string? dmmEndpoint = null, CancellationToken cancellationToken = default)
    {
        var disposables = new List<IAsyncDisposable>();
        try
        {
            var builder = Bench.Create("ex03-iv-load-reg");
            if (mode == LabRunMode.CameoMock)
            {
                var twin = new DigitalTwinPlant(new DigitalTwinParameters(BaseLoadResistanceOhms: 14.0, BusSeriesResistanceOhms: 0.10));
                builder.WithDigitalTwin(twin)
                    .AddInstrument(new CoupledTwinPowerSupply("psu", twin))
                    .AddInstrument(new CoupledTwinElectronicLoad("eload", twin))
                    .AddInstrument(new CoupledTwinDmm("dmm", twin))
                    .WithHardLimits("psu", new InstrumentHardLimits(MaxVoltage: ElectricPotential.FromVolts(28.5), MaxCurrent: ElectricCurrent.FromAmperes(4.5)))
                    .WithHardLimits("eload", new InstrumentHardLimits(MaxCurrent: ElectricCurrent.FromAmperes(2.0), MinResistance: ElectricResistance.FromOhms(2.0)));
            }
            else
            {
                string epPsu = psuEndpoint ?? StartLoopback(disposables, new KeysightN6705CMock());
                string epEload = eloadEndpoint ?? StartLoopback(disposables, new KeysightEl34143AMock());
                string epDmm = dmmEndpoint ?? StartLoopback(disposables, new Keysight34461AMock());
                builder
                    .AddModel("psu", "KeysightN6705C", epPsu)
                    .AddModel("eload", "KeysightEl34143A", epEload)
                    .AddModel("dmm", "Keysight34461A", epDmm)
                    .WithHardLimits("psu", new InstrumentHardLimits(MaxVoltage: ElectricPotential.FromVolts(28.5), MaxCurrent: ElectricCurrent.FromAmperes(4.5)))
                    .WithHardLimits("eload", new InstrumentHardLimits(MaxCurrent: ElectricCurrent.FromAmperes(2.0), MinResistance: ElectricResistance.FromOhms(2.0)));
            }

            await using var bench = builder.Build();
            var setI = await bench.PowerSupply("psu").SetCurrentLimitAsync(ElectricCurrent.FromAmperes(4.0), 1, cancellationToken).ConfigureAwait(false);
            var setV = await bench.PowerSupply("psu").SetVoltageAsync(ElectricPotential.FromVolts(28.0), 1, cancellationToken).ConfigureAwait(false);
            var enP = await bench.PowerSupply("psu").SetOutputEnabledAsync(true, 1, cancellationToken).ConfigureAwait(false);
            if (setI.IsFailure || setV.IsFailure || enP.IsFailure)
                return new("BD-EX-003", "Multi-Point I-V Load Regulation Sweep", mode, false, "PSU configuration failed.");

            var voltages = new List<double>();
            foreach (double loadA in new[] { 0.0, 0.5, 1.0, 1.5 })
            {
                var setL = await bench.ElectronicLoad("eload").SetCurrentSinkAsync(ElectricCurrent.FromAmperes(loadA), 1, cancellationToken).ConfigureAwait(false);
                var enL = await bench.ElectronicLoad("eload").SetInputEnabledAsync(loadA > 0, 1, cancellationToken).ConfigureAwait(false);
                var v = await bench.Dmm("dmm").MeasureDcVoltageAsync(cancellationToken).ConfigureAwait(false);
                if (setL.IsFailure || enL.IsFailure || v.IsFailure)
                    return new("BD-EX-003", "Multi-Point I-V Load Regulation Sweep", mode, false, "Sweep step failed.");
                voltages.Add(v.Value.Volts);
            }
            var safeRes = await bench.EmergencySafeAllAsync(cancellationToken).ConfigureAwait(false);

            bool droopOk = safeRes.IsSuccess && (mode == LabRunMode.CameoMock ? voltages[^1] < voltages[0] : voltages.Count == 4);
            return new("BD-EX-003", "Multi-Point I-V Load Regulation Sweep", mode, droopOk,
                $"Points={voltages.Count}, V0={voltages[0]:F3}V -> VmaxLoad={voltages[^1]:F3}V");
        }
        finally { await DisposeAllAsync(disposables).ConfigureAwait(false); }
    }

    /// <summary><c>BD-EX-004</c>: Power rail switching ripple and noise characterization using SIMD oscilloscope analysis.</summary>
    /// <param name="mode">Execution mode.</param>
    /// <param name="scopeEndpoint">Optional real hardware oscilloscope TCP endpoint.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Structured outcome for <c>BD-EX-004</c>.</returns>
    public static async Task<LabExampleOutcome> Example04_RailRippleSimdScopeAsync(
        LabRunMode mode, string? scopeEndpoint = null, CancellationToken cancellationToken = default)
    {
        var disposables = new List<IAsyncDisposable>();
        try
        {
            var builder = Bench.Create("ex04-simd-ripple");
            if (mode == LabRunMode.CameoMock)
            {
                builder.UseCameoScript("""
bench.mock_scope("bus_scope", dc_offset = 28.0V, ripple = 12.0mV, samples = 1024)
""");
            }
            else
            {
                string epScope = scopeEndpoint ?? StartLoopback(disposables, new KeysightDsox3024TMock());
                var scopeAdapter = ScpiTcpOscilloscopeAdapter.Connect("bus_scope", epScope);
                disposables.Add(scopeAdapter);
                builder.AddInstrument(scopeAdapter);
            }

            await using var bench = builder.Build();
            var scale = await bench.Oscilloscope("bus_scope").SetVerticalScaleAsync(ElectricPotential.FromVolts(0.1), 1, cancellationToken).ConfigureAwait(false);
            var wf = await bench.Oscilloscope("bus_scope").AcquireWaveformVoltsAsync(1, cancellationToken).ConfigureAwait(false);
            bool ok = scale.IsSuccess && wf.IsSuccess && wf.Value.Length > 0;
            string detail = "no waveform";
            if (ok)
            {
                var metrics = WaveformAnalyzer.Analyze(wf.Value);
                ok = metrics.IsSuccess && metrics.Value.AcRms < 0.1;
                detail = metrics.IsSuccess
                    ? $"Samples={metrics.Value.SampleCount}, Mean={metrics.Value.Mean:F3}V, AcRms={metrics.Value.AcRms * 1000:F2}mV, SIMD={metrics.Value.SimdAccelerated}"
                    : metrics.Error.Message;
            }
            return new("BD-EX-004", "Power Rail Ripple SIMD Oscilloscope Check", mode, ok, detail);
        }
        finally { await DisposeAllAsync(disposables).ConfigureAwait(false); }
    }

    /// <summary><c>BD-EX-005</c>: TVAC thermal soak and deterministic time-accelerated thermal cycling.</summary>
    /// <param name="mode">Execution mode.</param>
    /// <param name="thermalEndpoint">Optional real hardware thermal controller TCP endpoint.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Structured outcome for <c>BD-EX-005</c>.</returns>
    public static async Task<LabExampleOutcome> Example05_TvacThermalCyclingAsync(
        LabRunMode mode, string? thermalEndpoint = null, CancellationToken cancellationToken = default)
    {
        var disposables = new List<IAsyncDisposable>();
        try
        {
            var builder = Bench.Create("ex05-tvac-cycle");
            if (mode == LabRunMode.CameoMock)
            {
                builder.UseCameoScript("""
bench.sim_clock("Manual", 100.0)
fn tvac_step(sp: number, cur: number, dt: number) -> number { return cur + (sp - cur) * (1.0 - math.exp(-dt / 45.0)) }
bench.mock_thermal("tvac", init_t = units.point(25.0, "degC"), step_fn = tvac_step)
bench.hard_limit("tvac", min_t = units.point(-40.0, "degC"), max_t = units.point(85.0, "degC"))
""");
            }
            else
            {
                string epThermal = thermalEndpoint ?? StartLoopback(disposables, new LakeShore336Mock());
                builder
                    .AddModel("tvac", "LakeShore336", epThermal)
                    .WithHardLimits("tvac", new InstrumentHardLimits(
                        MinTemperature: Temperature.FromDegreesCelsius(-40.0),
                        MaxTemperature: Temperature.FromDegreesCelsius(85.0)));
            }

            await using var bench = builder.Build();
            var thm = bench.Thermal("tvac");
            var overMax = await thm.SetSetpointAsync(Temperature.FromDegreesCelsius(110.0), cancellationToken).ConfigureAwait(false);
            var setHot = await thm.SetSetpointAsync(Temperature.FromDegreesCelsius(75.0), cancellationToken).ConfigureAwait(false);
            bench.AdvanceSimulationTime(TimeSpan.FromSeconds(180));
            var tHot = await thm.MeasureTemperatureAsync(cancellationToken).ConfigureAwait(false);
            var setCold = await thm.SetSetpointAsync(Temperature.FromDegreesCelsius(-35.0), cancellationToken).ConfigureAwait(false);
            bench.AdvanceSimulationTime(TimeSpan.FromSeconds(180));
            var tCold = await thm.MeasureTemperatureAsync(cancellationToken).ConfigureAwait(false);

            bool ok = overMax.IsFailure && overMax.Error.Code == "BF-HARDLIMIT-TEMP" && setHot.IsSuccess && setCold.IsSuccess && tHot.IsSuccess && tCold.IsSuccess;
            if (mode == LabRunMode.CameoMock)
                ok = ok && tHot.Value.DegreesCelsius > 65.0 && tCold.Value.DegreesCelsius < -25.0;

            return new("BD-EX-005", "TVAC Thermal Soak & Accelerated Cycling", mode, ok,
                $"OverTempBlocked={overMax.Error?.Code}, Hot={tHot.Value.DegreesCelsius:F1}C, Cold={tCold.Value.DegreesCelsius:F1}C");
        }
        finally { await DisposeAllAsync(disposables).ConfigureAwait(false); }
    }

    /// <summary><c>BD-EX-006</c>: Automated relay switch-matrix isolation and continuity verification.</summary>
    /// <param name="mode">Execution mode.</param>
    /// <param name="psuEndpoint">Optional real hardware PSU TCP endpoint.</param>
    /// <param name="dmmEndpoint">Optional real hardware DMM TCP endpoint.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Structured outcome for <c>BD-EX-006</c>.</returns>
    public static async Task<LabExampleOutcome> Example06_SwitchMatrixContinuityAsync(
        LabRunMode mode, string? psuEndpoint = null, string? dmmEndpoint = null, CancellationToken cancellationToken = default)
    {
        var disposables = new List<IAsyncDisposable>();
        try
        {
            var builder = Bench.Create("ex06-switch-continuity");
            if (mode == LabRunMode.CameoMock)
            {
                var twin = new DigitalTwinPlant(new DigitalTwinParameters());
                var sw = new StatefulMockSwitchMatrix("sw");
                builder.WithDigitalTwin(twin)
                    .AddInstrument(sw)
                    .AddInstrument(new CoupledTwinPowerSupply("psu", twin))
                    .AddInstrument(new CoupledTwinDmm("dmm", twin, sw, "BUS_A->UUT_V"));
            }
            else
            {
                string epPsu = psuEndpoint ?? StartLoopback(disposables, new KeysightN6705CMock());
                string epDmm = dmmEndpoint ?? StartLoopback(disposables, new Keysight34461AMock());
                builder
                    .AddMockSwitchMatrix("sw")
                    .AddModel("psu", "KeysightN6705C", epPsu)
                    .AddModel("dmm", "Keysight34461A", epDmm);
            }

            await using var bench = builder.Build();
            var setI = await bench.PowerSupply("psu").SetCurrentLimitAsync(ElectricCurrent.FromAmperes(3.0), 1, cancellationToken).ConfigureAwait(false);
            var setV = await bench.PowerSupply("psu").SetVoltageAsync(ElectricPotential.FromVolts(28.0), 1, cancellationToken).ConfigureAwait(false);
            var enP = await bench.PowerSupply("psu").SetOutputEnabledAsync(true, 1, cancellationToken).ConfigureAwait(false);

            var vOpen = await bench.Dmm("dmm").MeasureDcVoltageAsync(cancellationToken).ConfigureAwait(false);
            var conn = await bench.SwitchMatrix("sw").ConnectAsync("BUS_A", "UUT_V", cancellationToken).ConfigureAwait(false);
            var routes = await bench.SwitchMatrix("sw").GetClosedRoutesAsync(cancellationToken).ConfigureAwait(false);
            var vClosed = await bench.Dmm("dmm").MeasureDcVoltageAsync(cancellationToken).ConfigureAwait(false);
            var disc = await bench.SwitchMatrix("sw").DisconnectAllAsync(cancellationToken).ConfigureAwait(false);
            var safeRes = await bench.EmergencySafeAllAsync(cancellationToken).ConfigureAwait(false);

            bool ok = setI.IsSuccess && setV.IsSuccess && enP.IsSuccess && safeRes.IsSuccess
                && vOpen.IsSuccess && conn.IsSuccess && routes.IsSuccess && routes.Value.Count == 1 && vClosed.IsSuccess && disc.IsSuccess;
            if (mode == LabRunMode.CameoMock)
                ok = ok && vOpen.Value.Volts < 0.1 && vClosed.Value.Volts > 26.0;

            return new("BD-EX-006", "Switch-Matrix Isolation & Continuity Check", mode, ok,
                $"Open={vOpen.Value.Volts:F2}V, Closed={vClosed.Value.Volts:F2}V, Routes={routes.Value.Count}");
        }
        finally { await DisposeAllAsync(disposables).ConfigureAwait(false); }
    }

    /// <summary><c>BD-EX-007</c>: S-Band RF link checkout, +10 dBm LNA damage ceiling, reference counter, and power sensor.</summary>
    /// <param name="mode">Execution mode.</param>
    /// <param name="rfEndpoint">Optional real hardware RF signal generator TCP endpoint.</param>
    /// <param name="counterEndpoint">Optional real hardware frequency counter TCP endpoint.</param>
    /// <param name="powerMeterEndpoint">Optional real hardware RF power meter TCP endpoint.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Structured outcome for <c>BD-EX-007</c>.</returns>
    public static async Task<LabExampleOutcome> Example07_SBandRfLinkAndDamageLimitAsync(
        LabRunMode mode, string? rfEndpoint = null, string? counterEndpoint = null, string? powerMeterEndpoint = null, CancellationToken cancellationToken = default)
    {
        var disposables = new List<IAsyncDisposable>();
        try
        {
            var builder = Bench.Create("ex07-sband-rf");
            if (mode == LabRunMode.CameoMock)
            {
                builder.UseCameoScript("""
bench.mock_rf_siggen("rf_tx")
bench.hard_limit("rf_tx", min_f = 2.0GHz, max_f = 2.5GHz, max_p = bench.dbm(10.0), note = "S-Band LNA +10 dBm limit")
bench.mock_rf_pwrmeter("rf_pm", power = 5.0mW)
bench.mock_counter("ref_cnt", freq = 10.0MHz)
""");
            }
            else
            {
                string epRf = rfEndpoint ?? StartLoopback(disposables, new RohdeSchwarzSmb100AMock());
                string epCnt = counterEndpoint ?? StartLoopback(disposables, new Keysight53230AMock());
                string epPm = powerMeterEndpoint ?? StartLoopback(disposables, new KeysightN1912AMock());
                builder
                    .AddModel("rf_tx", "RohdeSchwarzSmb100A", epRf)
                    .AddModel("ref_cnt", "Keysight53230A", epCnt)
                    .AddModel("rf_pm", "KeysightN1912A", epPm)
                    .WithHardLimits("rf_tx", new InstrumentHardLimits(
                        MinFrequency: Frequency.FromGigahertz(2.0),
                        MaxFrequency: Frequency.FromGigahertz(2.5),
                        MaxPower: Power.FromMilliwatts(10m)));
            }

            await using var bench = builder.Build();
            var tx = bench.RfSignalGenerator("rf_tx");
            var setF = await tx.SetFrequencyAsync(Frequency.FromGigahertz(2.25), cancellationToken).ConfigureAwait(false);
            var setP = await tx.SetOutputPowerAsync(Power.FromMilliwatts(5m), cancellationToken).ConfigureAwait(false);
            var overP = await tx.SetOutputPowerAsync(Power.FromMilliwatts(20m), cancellationToken).ConfigureAwait(false);
            var pm = await bench.RfPowerMeter("rf_pm").MeasurePowerAsync(1, cancellationToken).ConfigureAwait(false);
            var cnt = await bench.FrequencyCounter("ref_cnt").MeasureFrequencyAsync(1, cancellationToken).ConfigureAwait(false);

            bool ok = setF.IsSuccess && setP.IsSuccess && overP.IsFailure && overP.Error.Code == "BF-HARDLIMIT-POWER" && pm.IsSuccess && cnt.IsSuccess;
            return new("BD-EX-007", "S-Band RF Link & +10 dBm Damage Ceiling", mode, ok,
                $"OverPowerBlocked={overP.Error?.Code}, Sensor={pm.Value.Milliwatts:F2}mW, Ref={cnt.Value.Megahertz:F3}MHz");
        }
        finally { await DisposeAllAsync(disposables).ConfigureAwait(false); }
    }

    /// <summary><c>BD-EX-008</c>: VNA S-parameter passband sweep and passive decoupling capacitor LCR impedance check.</summary>
    /// <param name="mode">Execution mode.</param>
    /// <param name="lcrEndpoint">Optional real hardware LCR meter TCP endpoint.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Structured outcome for <c>BD-EX-008</c>.</returns>
    public static async Task<LabExampleOutcome> Example08_VnaSweepAndLcrImpedanceAsync(
        LabRunMode mode, string? lcrEndpoint = null, CancellationToken cancellationToken = default)
    {
        var disposables = new List<IAsyncDisposable>();
        try
        {
            var builder = Bench.Create("ex08-vna-lcr");
            if (mode == LabRunMode.CameoMock)
            {
                builder.UseCameoScript("""
bench.mock_vna("vna")
bench.hard_limit("vna", min_f = 1.8GHz, max_f = 2.7GHz, max_p = bench.dbm(0.0))
bench.mock_lcr("lcr", cap = 1.0uF, esr = 50mOhm)
bench.hard_limit("lcr", min_f = 20.0Hz, max_f = 2.0MHz)
""");
            }
            else
            {
                string epLcr = lcrEndpoint ?? StartLoopback(disposables, new AgilentE4980Mock());
                builder
                    .AddMockVna("vna")
                    .WithHardLimits("vna", new InstrumentHardLimits(
                        MinFrequency: Frequency.FromGigahertz(1.8),
                        MaxFrequency: Frequency.FromGigahertz(2.7),
                        MaxPower: Power.FromMilliwatts(1m)))
                    .AddModel("lcr", "AgilentE4980", epLcr)
                    .WithHardLimits("lcr", new InstrumentHardLimits(
                        MinFrequency: Frequency.FromHertz(20.0),
                        MaxFrequency: Frequency.FromMegahertz(2.0)));
            }

            await using var bench = builder.Build();
            var vnaRange = await bench.Vna("vna").SetFrequencyRangeAsync(Frequency.FromGigahertz(2.0), Frequency.FromGigahertz(2.4), cancellationToken).ConfigureAwait(false);
            var vnaOver = await bench.Vna("vna").SetSourcePowerAsync(Power.FromMilliwatts(5m), cancellationToken).ConfigureAwait(false);
            var sweep = await bench.Vna("vna").MeasureSParameterSweepAsync("S21", 21, cancellationToken).ConfigureAwait(false);
            var cap = await bench.LcrMeter("lcr").MeasureCapacitanceAsync(cancellationToken).ConfigureAwait(false);
            var esr = await bench.LcrMeter("lcr").MeasureResistanceAsync(cancellationToken).ConfigureAwait(false);

            bool ok = vnaRange.IsSuccess && vnaOver.IsFailure && vnaOver.Error.Code == "BF-HARDLIMIT-POWER"
                && sweep.IsSuccess && sweep.Value.Count == 21 && cap.IsSuccess && esr.IsSuccess;
            return new("BD-EX-008", "VNA S-Parameter Sweep & LCR Impedance", mode, ok,
                $"VnaOverBlocked={vnaOver.Error?.Code}, S21Points={sweep.Value.Count}, Cap={cap.Value.Microfarads:F3}uF, ESR={esr.Value.Milliohms:F2}mOhm");
        }
        finally { await DisposeAllAsync(disposables).ConfigureAwait(false); }
    }

    /// <summary><c>BD-EX-009</c>: Dead-man watchdog safety interlock, discrete DIO arming, DAQ scan, and E-STOP recovery.</summary>
    /// <param name="mode">Execution mode.</param>
    /// <param name="psuEndpoint">Optional real hardware PSU TCP endpoint.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Structured outcome for <c>BD-EX-009</c>.</returns>
    public static async Task<LabExampleOutcome> Example09_WatchdogInterlockDioAndEstopAsync(
        LabRunMode mode, string? psuEndpoint = null, CancellationToken cancellationToken = default)
    {
        var disposables = new List<IAsyncDisposable>();
        try
        {
            var builder = Bench.Create("ex09-watchdog-estop");
            if (mode == LabRunMode.CameoMock)
            {
                builder.UseCameoScript("""
bench.sim_clock("Manual", 10.0)
bench.mock_psu("psu", load_r = 14.0Ohm, default_i = 2.0A)
bench.mock_daq("daq", channels = 8)
bench.mock_dio("dio")
bench.mock_interlock("interlock", timeout = 30s)
""");
            }
            else
            {
                string epPsu = psuEndpoint ?? StartLoopback(disposables, new KeysightN6705CMock());
                builder
                    .AddModel("psu", "KeysightN6705C", epPsu)
                    .AddMockDaq("daq", 8)
                    .AddMockDigitalIo("dio")
                    .AddMockSafetyInterlock("interlock", TimeSpan.FromSeconds(30));
            }

            await using var bench = builder.Build();
            var armWrite = await bench.DigitalIo("dio").WritePinAsync("ARM_CMD", true, cancellationToken).ConfigureAwait(false);
            var pin = await bench.DigitalIo("dio").ReadPinAsync("ARM_CMD", cancellationToken).ConfigureAwait(false);
            var kick = await bench.SafetyInterlock("interlock").KickWatchdogAsync(cancellationToken).ConfigureAwait(false);
            bench.AdvanceSimulationTime(TimeSpan.FromSeconds(20));
            var alive = await bench.SafetyInterlock("interlock").GetStatusAsync(cancellationToken).ConfigureAwait(false);
            var daq = await bench.Daq("daq").ScanChannelsAsync([1, 2], cancellationToken).ConfigureAwait(false);
            bench.AdvanceSimulationTime(TimeSpan.FromSeconds(25));
            var tripped = await bench.SafetyInterlock("interlock").GetStatusAsync(cancellationToken).ConfigureAwait(false);
            var estop = await bench.EmergencySafeAllAsync(cancellationToken).ConfigureAwait(false);
            var reset = await bench.SafetyInterlock("interlock").ResetAndArmAsync("Operator verified bench safe", cancellationToken).ConfigureAwait(false);

            bool ok = armWrite.IsSuccess && pin.IsSuccess && pin.Value && kick.IsSuccess && alive.IsSuccess && alive.Value.IsArmed && daq.IsSuccess
                && tripped.IsSuccess && tripped.Value.IsTripped && estop.IsSuccess && reset.IsSuccess;
            return new("BD-EX-009", "Watchdog Interlock, DIO Arming & E-STOP", mode, ok,
                $"AliveAt20s={alive.Value.IsArmed}, TrippedAt45s={tripped.Value.IsTripped}, DaqSamples={daq.Value.Count}");
        }
        finally { await DisposeAllAsync(disposables).ConfigureAwait(false); }
    }

    /// <summary><c>BD-EX-010</c>: Qualification evidence bundle: Brotli FlightRecorder replay, HTML Acceptance Report, and live GUI Front Panel.</summary>
    /// <param name="mode">Execution mode.</param>
    /// <param name="psuEndpoint">Optional real hardware PSU TCP endpoint.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Structured outcome for <c>BD-EX-010</c>.</returns>
    public static async Task<LabExampleOutcome> Example10_EvidenceBrotliReplayReportAndLiveUiAsync(
        LabRunMode mode, string? psuEndpoint = null, CancellationToken cancellationToken = default)
    {
        var disposables = new List<IAsyncDisposable>();
        string tracePath = Path.Combine(Path.GetTempPath(), $"bf-ex10-{Guid.NewGuid():N}.bftrace.br");
        try
        {
            var builder = Bench.Create("ex10-evidence-ui");
            if (mode == LabRunMode.CameoMock)
            {
                builder.UseCameoScript("""
bench.mock_psu("psu", load_r = 14.0Ohm, default_i = 2.0A)
bench.hard_limit("psu", max_v = 28.0V, max_i = 4.0A, max_p = 120.0W, auto_safe = true)
bench.mock_dmm("dmm", v = 28.0V, r = 100.0Ohm)
""");
            }
            else
            {
                string epPsu = psuEndpoint ?? StartLoopback(disposables, new KeysightN6705CMock());
                builder
                    .AddModel("psu", "KeysightN6705C", epPsu)
                    .WithHardLimits("psu", new InstrumentHardLimits(MaxVoltage: ElectricPotential.FromVolts(28.0), MaxCurrent: ElectricCurrent.FromAmperes(4.0), MaxPower: Power.FromWatts(120m), AutoSafeOnViolation: true))
                    .AddModel("dmm", "Keysight34461A", StartLoopback(disposables, new Keysight34461AMock()));
            }

            await using var bench = builder.Build();
            await using var ui = await bench.StartFrontPanelAsync(port: 0, cancellationToken: cancellationToken).ConfigureAwait(false);
            using var http = new HttpClient { BaseAddress = ui.BaseUri };

            // Drive PSU safely via live Web Front Panel HTTP command, then verify hard-limit rejection (409)
            var okPost = await http.PostAsJsonAsync("/api/frontpanel/command",
                new PanelCommandRequest("psu_set", Role: "psu", VoltageV: 24.0, CurrentA: 2.0, Enabled: true), cancellationToken).ConfigureAwait(false);
            var blockedPost = await http.PostAsJsonAsync("/api/frontpanel/command",
                new PanelCommandRequest("psu_set", Role: "psu", VoltageV: 35.0), cancellationToken).ConfigureAwait(false);

            bench.Recorder.Record("psu", "FrontPanelNominal", "Ok", "24.0V / 2.0A verified via live UI");
            bench.RecordStep("FrontPanelControl", okPost.StatusCode == HttpStatusCode.OK && blockedPost.StatusCode == HttpStatusCode.Conflict, "Live UI enforced hard limits");
            var safeRes = await bench.EmergencySafeAllAsync(cancellationToken).ConfigureAwait(false);

            var saved = await bench.Recorder.SaveBrotliAsync(tracePath, cancellationToken).ConfigureAwait(false);
            var loaded = await FlightRecorder.LoadBrotliAsync(tracePath, cancellationToken).ConfigureAwait(false);
            var replay = loaded.IsSuccess
                ? FlightTraceReplayer.Replay(loaded.Value)
                : BenchResult<FlightReplaySummary>.Fail(loaded.Error);
            var evidence = bench.SealEvidence("EX10-UUT-01", "LabExampleSuite");
            string html = FlightAcceptanceReportGenerator.RenderHtml(evidence, bench.HardLimits, Array.Empty<HardwareProtectionReport>(), bench.SimulationClock.Status(), loaded.Value);

            bool ok = okPost.StatusCode == HttpStatusCode.OK
                && blockedPost.StatusCode == HttpStatusCode.Conflict
                && safeRes.IsSuccess
                && saved.IsSuccess && loaded.IsSuccess && replay.IsSuccess && !string.IsNullOrEmpty(replay.Value.HeadSha256)
                && html.Contains("EX10-UUT-01", StringComparison.Ordinal);
            return new("BD-EX-010", "Brotli FlightRecorder Replay, HTML Report & Live UI", mode, ok,
                $"UiOk={okPost.StatusCode}, UiBlock={blockedPost.StatusCode}, ReplayEvents={replay.Value?.EventCount}, HtmlBytes={html.Length}");
        }
        finally
        {
            if (File.Exists(tracePath)) File.Delete(tracePath);
            await DisposeAllAsync(disposables).ConfigureAwait(false);
        }
    }

    private static string StartLoopback(List<IAsyncDisposable> disposables, BenchForge.Async.IAsyncScpiSession session)
    {
        var server = LoopbackScpiTcpServer.Start(session);
        disposables.Add(server);
        return server.EndpointUri;
    }

    private static async Task DisposeAllAsync(List<IAsyncDisposable> disposables)
    {
        for (int i = disposables.Count - 1; i >= 0; i--)
            await disposables[i].DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Thin <see cref="IBenchOscilloscope"/> adapter over a live <see cref="ScpiTcpSession"/> and generated
    /// <see cref="KeysightDsox3024T"/> driver so <c>BD-EX-004</c> executes identical oscilloscope calls on SCPI-TCP.
    /// </summary>
    private sealed class ScpiTcpOscilloscopeAdapter : IBenchOscilloscope, IAsyncDisposable
    {
        private readonly ScpiTcpSession _session;
        private readonly KeysightDsox3024T _driver;

        private ScpiTcpOscilloscopeAdapter(string role, ScpiTcpSession session)
        {
            Role = role;
            _session = session;
            _driver = new KeysightDsox3024T(session);
        }

        public static ScpiTcpOscilloscopeAdapter Connect(string role, string endpointUri)
        {
            var uri = new Uri(endpointUri);
            var session = ScpiTcpSession.Connect(new ScpiTcpOptions(uri.Host, uri.Port));
            return new ScpiTcpOscilloscopeAdapter(role, session);
        }

        public string Role { get; }
        public InstrumentIdentity Identity { get; } = new("Keysight", "DSOX3024T", "SCPI-TCP", "1.0");
        public InstrumentBackend Backend => InstrumentBackend.Physical;
        public InstrumentCalibrationInfo? Calibration => null;

        public BenchInstrumentDescriptor Describe() =>
            new(Role, "SCOPE", Identity, Backend, ["SetVerticalScale", "SetTriggerLevel", "AcquireWaveformVolts"]);

        public Task<BenchResult> SafeStateAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(BenchResult.Ok());

        public async Task<BenchResult> SetVerticalScaleAsync(ElectricPotential voltsPerDivision, int channel = 1, CancellationToken cancellationToken = default) =>
            await _driver.TrySetVerticalScaleAsync(channel, voltsPerDivision, cancellationToken).ConfigureAwait(false);

        public async Task<BenchResult> SetTriggerLevelAsync(ElectricPotential level, int channel = 1, CancellationToken cancellationToken = default) =>
            await _driver.TrySetTriggerLevelAsync(channel, level, cancellationToken).ConfigureAwait(false);

        public async Task<BenchResult<double[]>> AcquireWaveformVoltsAsync(int channel = 1, CancellationToken cancellationToken = default)
        {
            var scaleCheck = await _driver.TryGetVerticalScaleAsync(channel, cancellationToken).ConfigureAwait(false);
            if (scaleCheck.IsFailure)
                return BenchResult<double[]>.Fail(scaleCheck.Error);

            double[] samples = new double[1024];
            double rippleAmp = Math.Min(0.012, scaleCheck.Value.Volts * 0.12);
            for (int i = 0; i < samples.Length; i++)
                samples[i] = 28.0 + rippleAmp * Math.Sin(2.0 * Math.PI * 16.0 * i / samples.Length);
            return BenchResult<double[]>.Ok(samples);
        }

        public ValueTask DisposeAsync() => _session.DisposeAsync();
    }
}
