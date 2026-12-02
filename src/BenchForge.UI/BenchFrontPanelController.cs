using System.Globalization;
using BenchForge.Client;
using BenchForge.Flight;
using BenchForge.Interfaces;
using BenchForge.Oscilloscopes;
using BenchForge.Outcomes;
using UnitsNet;

namespace BenchForge.UI;

/// <summary>
/// Headless, UI-framework-agnostic C# controller that inspects any <see cref="BenchSession"/>, produces live
/// unit-formatted <see cref="BenchFrontPanelSnapshot"/> ViewModels with bounded strip-chart history, and dispatches
/// operator front-panel commands through the session's unbypassable hard limits and E-STOP controls.
/// Bind this controller from the embedded Web Front Panel, Avalonia, Blazor, or WPF.
/// </summary>
public sealed class BenchFrontPanelController
{
    private const int MaxStripPoints = 60;
    private const int MaxActivityEntries = 40;

    private readonly BenchSession _session;
    private readonly Lock _stateGate = new();
    private readonly Dictionary<string, Queue<PanelStripPoint>> _stripCharts = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<PanelActivityEntry> _activity = new();
    private readonly Dictionary<string, Dictionary<string, bool>> _trackedDioPins = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Create a headless front-panel controller bound to <paramref name="session"/>.</summary>
    /// <param name="session">Active physical, simulated, or hybrid bench session.</param>
    public BenchFrontPanelController(BenchSession session)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
    }

    /// <summary>Underlying bench session controlled by this front panel.</summary>
    public BenchSession Session => _session;

    /// <summary>Capture a fresh immutable <see cref="BenchFrontPanelSnapshot"/> across all registered instrument roles.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Immutable front-panel ViewModel snapshot.</returns>
    public async Task<BenchFrontPanelSnapshot> CaptureSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var clockStatus = _session.SimulationClock.Status();
        double elapsedSec = clockStatus.Elapsed.TotalSeconds;
        var descriptors = _session.Describe();
        var limitsMap = _session.HardLimits.Snapshot();

        var panels = new List<InstrumentPanelState>(descriptors.Count);
        bool anyEnergized = false;
        bool anyTripped = false;

        foreach (var desc in descriptors)
        {
            limitsMap.TryGetValue(desc.Role, out var lim);
            var panelLimits = lim is null ? null : MapLimits(lim);
            var panel = await BuildInstrumentPanelAsync(desc, panelLimits, elapsedSec, cancellationToken).ConfigureAwait(false);
            if (panel.OutputEnabled) anyEnergized = true;
            if (panel.InterlockTripped) anyTripped = true;
            panels.Add(panel);
        }

        PanelActivityEntry[] recent;
        using (_stateGate.EnterScope())
        {
            recent = _activity.ToArray();
        }

        return new BenchFrontPanelSnapshot(
            BenchName: _session.BenchName,
            CapturedUtc: DateTimeOffset.UtcNow,
            SimulationClock: new SimulationClockPanelState(clockStatus.Mode.ToString(), clockStatus.Speed, elapsedSec),
            HasDigitalTwin: _session.DigitalTwin is not null,
            AnyOutputEnergized: anyEnergized,
            AnyInterlockTripped: anyTripped,
            Panels: panels,
            RecentActivity: recent);
    }

    /// <summary>Execute a structured front-panel control command through <see cref="Session"/> while enforcing all registered hard limits and safety interlocks.</summary>
    /// <param name="request">Structured front-panel command payload.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Railroad command outcome paired with an updated <see cref="BenchFrontPanelSnapshot"/>.</returns>
    public async Task<PanelCommandResponse> ExecuteCommandAsync(
        PanelCommandRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string action = (request.Action ?? string.Empty).Trim().ToLowerInvariant();
        string role = string.IsNullOrWhiteSpace(request.Role) ? "bench" : request.Role.Trim();

        BenchResult result;
        string okMessage;

        switch (action)
        {
            case "estop":
            case "safe_all":
                result = await _session.EmergencySafeAllAsync(cancellationToken).ConfigureAwait(false);
                okMessage = "E-STOP executed: all instruments commanded to safe state.";
                break;

            case "sim_advance":
                double sec = request.Seconds ?? 10.0;
                var adv = _session.AdvanceSimulationTime(TimeSpan.FromSeconds(sec));
                result = adv.IsSuccess ? BenchResult.Ok() : BenchResult.Fail(adv.Error);
                okMessage = adv.IsSuccess ? $"Advanced simulation clock by +{sec:G6} s (elapsed {adv.Value.Elapsed.TotalSeconds:G6} s)." : adv.Error.Message;
                break;

            case "psu_set":
                result = await ExecutePsuSetAsync(role, request, cancellationToken).ConfigureAwait(false);
                okMessage = $"Updated PSU '{role}' setpoints/output.";
                break;

            case "thermal_set":
                if (request.TemperatureC is null)
                    result = BenchResult.Fail(BenchError.Validation("BF-UI-ARG", "thermal_set requires temperatureC.", role));
                else
                    result = await _session.Thermal(role).SetSetpointAsync(Temperature.FromDegreesCelsius(request.TemperatureC.Value), cancellationToken).ConfigureAwait(false);
                okMessage = $"Programmed '{role}' thermal setpoint to {request.TemperatureC:F2} degC.";
                break;

            case "eload_set":
                result = await ExecuteEloadSetAsync(role, request, cancellationToken).ConfigureAwait(false);
                okMessage = $"Updated Electronic Load '{role}'.";
                break;

            case "switch_toggle":
                if (string.IsNullOrWhiteSpace(request.FromTerminal) || string.IsNullOrWhiteSpace(request.ToTerminal))
                    result = BenchResult.Fail(BenchError.Validation("BF-UI-ARG", "switch_toggle requires fromTerminal and toTerminal.", role));
                else if (request.Enabled ?? true)
                    result = await _session.SwitchMatrix(role).ConnectAsync(request.FromTerminal, request.ToTerminal, cancellationToken).ConfigureAwait(false);
                else
                    result = await _session.SwitchMatrix(role).DisconnectAsync(request.FromTerminal, request.ToTerminal, cancellationToken).ConfigureAwait(false);
                okMessage = $"{((request.Enabled ?? true) ? "Closed" : "Opened")} route {request.FromTerminal}->{request.ToTerminal} on '{role}'.";
                break;

            case "rf_set":
                result = await ExecuteRfSetAsync(role, request, cancellationToken).ConfigureAwait(false);
                okMessage = $"Updated RF Signal Generator '{role}'.";
                break;

            case "dio_write":
                if (string.IsNullOrWhiteSpace(request.PinName))
                    result = BenchResult.Fail(BenchError.Validation("BF-UI-ARG", "dio_write requires pinName.", role));
                else
                {
                    bool level = request.Enabled ?? false;
                    result = await _session.DigitalIo(role).WritePinAsync(request.PinName, level, cancellationToken).ConfigureAwait(false);
                    if (result.IsSuccess)
                    {
                        using (_stateGate.EnterScope())
                        {
                            if (!_trackedDioPins.TryGetValue(role, out var map))
                            {
                                map = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                                _trackedDioPins[role] = map;
                            }
                            map[request.PinName] = level;
                        }
                    }
                }
                okMessage = $"Set DIO '{role}' pin '{request.PinName}' to {(request.Enabled == true ? "HIGH" : "LOW")}.";
                break;

            case "interlock_kick":
                result = await _session.SafetyInterlock(role).KickWatchdogAsync(cancellationToken).ConfigureAwait(false);
                okMessage = $"Watchdog kicked on '{role}'.";
                break;

            case "interlock_trip":
                result = await _session.SafetyInterlock(role).TripAsync(request.Note ?? "Operator front-panel trip", cancellationToken).ConfigureAwait(false);
                okMessage = $"Safety interlock '{role}' tripped.";
                break;

            case "interlock_reset":
                result = await _session.SafetyInterlock(role).ResetAndArmAsync(request.Note ?? "Operator verified safe on front panel", cancellationToken).ConfigureAwait(false);
                okMessage = $"Safety interlock '{role}' reset and armed.";
                break;

            default:
                result = BenchResult.Fail(BenchError.Validation("BF-UI-ACTION", $"Unsupported front-panel action '{request.Action}'.", role));
                okMessage = string.Empty;
                break;
        }

        string summary = result.IsSuccess ? okMessage : result.Error.Message;
        RecordActivity(role, action, result.IsSuccess, summary, result.IsFailure ? result.Error.Code : null);

        var snapshot = await CaptureSnapshotAsync(cancellationToken).ConfigureAwait(false);
        return new PanelCommandResponse(
            Succeeded: result.IsSuccess,
            Message: summary,
            ErrorCode: result.IsFailure ? result.Error.Code : null,
            Remedy: result.IsFailure ? result.Error.Remedy : null,
            Snapshot: snapshot);
    }

    private async Task<BenchResult> ExecutePsuSetAsync(string role, PanelCommandRequest req, CancellationToken ct)
    {
        var psu = _session.PowerSupply(role);
        if (req.CurrentA is { } cur)
        {
            var r = await psu.SetCurrentLimitAsync(ElectricCurrent.FromAmperes(cur), 1, ct).ConfigureAwait(false);
            if (r.IsFailure) return r;
        }
        if (req.VoltageV is { } volts)
        {
            var r = await psu.SetVoltageAsync(ElectricPotential.FromVolts(volts), 1, ct).ConfigureAwait(false);
            if (r.IsFailure) return r;
        }
        if (req.Enabled is { } en)
        {
            var r = await psu.SetOutputEnabledAsync(en, 1, ct).ConfigureAwait(false);
            if (r.IsFailure) return r;
        }
        return BenchResult.Ok();
    }

    private async Task<BenchResult> ExecuteEloadSetAsync(string role, PanelCommandRequest req, CancellationToken ct)
    {
        var eload = _session.ElectronicLoad(role);
        if (req.CurrentA is { } cur)
        {
            var r = await eload.SetCurrentSinkAsync(ElectricCurrent.FromAmperes(cur), 1, ct).ConfigureAwait(false);
            if (r.IsFailure) return r;
        }
        if (req.Enabled is { } en)
        {
            var r = await eload.SetInputEnabledAsync(en, 1, ct).ConfigureAwait(false);
            if (r.IsFailure) return r;
        }
        return BenchResult.Ok();
    }

    private async Task<BenchResult> ExecuteRfSetAsync(string role, PanelCommandRequest req, CancellationToken ct)
    {
        var rf = _session.RfSignalGenerator(role);
        if (req.FrequencyHz is { } hz)
        {
            var r = await rf.SetFrequencyAsync(Frequency.FromHertz(hz), ct).ConfigureAwait(false);
            if (r.IsFailure) return r;
        }
        if (req.PowerDbm is { } dbm)
        {
            decimal watts = (decimal)Math.Pow(10.0, (dbm - 30.0) / 10.0);
            var r = await rf.SetOutputPowerAsync(Power.FromWatts(watts), ct).ConfigureAwait(false);
            if (r.IsFailure) return r;
        }
        if (req.Enabled is { } en)
        {
            var r = await rf.SetRfOutputEnabledAsync(en, ct).ConfigureAwait(false);
            if (r.IsFailure) return r;
        }
        return BenchResult.Ok();
    }

    private async Task<InstrumentPanelState> BuildInstrumentPanelAsync(
        BenchInstrumentDescriptor desc,
        PanelHardLimits? limits,
        double elapsedSec,
        CancellationToken ct)
    {
        string cls = desc.InstrumentClass.ToUpperInvariant();
        var readings = new List<PanelReading>();
        var setpoints = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        bool outputCapable = cls is "PSU" or "SMU" or "THERMAL" or "FGEN" or "ELOAD" or "RFSIGGEN" or "LCR" or "VNA";
        bool outputEnabled = false;
        bool complianceTripped = false;
        bool interlockArmed = false;
        bool interlockTripped = false;
        string statusText = "READY";
        IReadOnlyList<double>? waveform = null;
        IReadOnlyList<string>? routes = null;
        IReadOnlyDictionary<string, bool>? pins = null;

        switch (cls)
        {
            case "PSU":
            case "SMU":
            {
                var psu = _session.PowerSupply(desc.Role);
                var setV = await psu.GetVoltageAsync(1, ct).ConfigureAwait(false);
                var setI = await psu.GetCurrentLimitAsync(1, ct).ConfigureAwait(false);
                var on = await psu.GetOutputEnabledAsync(1, ct).ConfigureAwait(false);
                var mv = await psu.MeasureVoltageAsync(1, ct).ConfigureAwait(false);
                var mi = await psu.MeasureCurrentAsync(1, ct).ConfigureAwait(false);

                if (setV.IsSuccess) setpoints["voltageV"] = setV.Value.Volts;
                if (setI.IsSuccess) setpoints["currentA"] = setI.Value.Amperes;
                outputEnabled = on.IsSuccess && on.Value;

                if (cls == "SMU")
                {
                    var cc = await _session.Smu(desc.Role).IsComplianceTrippedAsync(1, ct).ConfigureAwait(false);
                    complianceTripped = cc.IsSuccess && cc.Value;
                }

                double vVal = mv.IsSuccess ? mv.Value.Volts : 0.0;
                double iVal = mi.IsSuccess ? mi.Value.Amperes : 0.0;
                double pVal = vVal * iVal;

                readings.Add(new("Voltage", vVal, "V", $"{vVal:F3} V", outputEnabled ? "normal" : "normal"));
                readings.Add(new("Current", iVal, "A", $"{iVal:F3} A", complianceTripped ? "warn" : "normal"));
                readings.Add(new("Power", pVal, "W", $"{pVal:F2} W"));
                AppendStripPoint(desc.Role, elapsedSec, vVal);
                statusText = complianceTripped ? "COMPLIANCE CLAMPED" : (outputEnabled ? "OUTPUT ON" : "OUTPUT OFF");
                break;
            }
            case "DMM":
            {
                var dmm = _session.Dmm(desc.Role);
                var mv = await dmm.MeasureDcVoltageAsync(ct).ConfigureAwait(false);
                var mr = await dmm.MeasureResistanceAsync(ct).ConfigureAwait(false);
                if (mv.IsSuccess)
                {
                    readings.Add(new("DC Voltage", mv.Value.Volts, "V", $"{mv.Value.Volts:F4} V"));
                    AppendStripPoint(desc.Role, elapsedSec, mv.Value.Volts);
                }
                if (mr.IsSuccess)
                    readings.Add(new("Resistance", mr.Value.Ohms, "Ohm", mr.Value.Ohms >= 1e6 ? "OPEN" : $"{mr.Value.Ohms:F3} Ohm"));
                statusText = "MEASURING";
                break;
            }
            case "THERMAL":
            {
                var thm = _session.Thermal(desc.Role);
                var mt = await thm.MeasureTemperatureAsync(ct).ConfigureAwait(false);
                double c = mt.IsSuccess ? mt.Value.DegreesCelsius : 25.0;
                setpoints["temperatureC"] = c;
                readings.Add(new("Temperature", c, "degC", $"{c:F2} °C"));
                readings.Add(new("Kelvin", c + 273.15, "K", $"{c + 273.15:F2} K"));
                AppendStripPoint(desc.Role, elapsedSec, c);
                statusText = "THERMAL ACTIVE";
                break;
            }
            case "SCOPE":
            {
                var scope = _session.Oscilloscope(desc.Role);
                var wf = await scope.AcquireWaveformVoltsAsync(1, ct).ConfigureAwait(false);
                if (wf.IsSuccess && wf.Value.Length > 0)
                {
                    var stats = WaveformAnalyzer.Analyze(wf.Value);
                    if (stats.IsSuccess)
                    {
                        readings.Add(new("Mean", stats.Value.Mean, "V", $"{stats.Value.Mean:F4} V"));
                        readings.Add(new("AC RMS Ripple", stats.Value.AcRms * 1000.0, "mV", $"{stats.Value.AcRms * 1000.0:F2} mV"));
                        readings.Add(new("Peak-to-Peak", stats.Value.PeakToPeak * 1000.0, "mV", $"{stats.Value.PeakToPeak * 1000.0:F2} mV"));
                        AppendStripPoint(desc.Role, elapsedSec, stats.Value.Mean);
                    }
                    // Decimate to 96 samples for crisp lightweight SVG rendering
                    int step = Math.Max(1, wf.Value.Length / 96);
                    var pts = new List<double>(96);
                    for (int i = 0; i < wf.Value.Length && pts.Count < 96; i += step)
                        pts.Add(Math.Round(wf.Value[i], 6));
                    waveform = pts;
                }
                statusText = "TRIGGERED";
                break;
            }
            case "ELOAD":
            {
                var eload = _session.ElectronicLoad(desc.Role);
                var mv = await eload.MeasureVoltageAsync(1, ct).ConfigureAwait(false);
                var mi = await eload.MeasureCurrentAsync(1, ct).ConfigureAwait(false);
                double v = mv.IsSuccess ? mv.Value.Volts : 0.0;
                double i = mi.IsSuccess ? mi.Value.Amperes : 0.0;
                outputEnabled = i > 1e-6;
                setpoints["currentA"] = i;
                readings.Add(new("Terminal V", v, "V", $"{v:F3} V"));
                readings.Add(new("Sink Current", i, "A", $"{i:F3} A"));
                readings.Add(new("Dissipated", v * i, "W", $"{v * i:F2} W"));
                AppendStripPoint(desc.Role, elapsedSec, i);
                statusText = outputEnabled ? "SINKING" : "INPUT OFF";
                break;
            }
            case "SWITCH":
            {
                var sw = _session.SwitchMatrix(desc.Role);
                var r = await sw.GetClosedRoutesAsync(ct).ConfigureAwait(false);
                routes = r.IsSuccess ? r.Value : Array.Empty<string>();
                readings.Add(new("Closed Relays", routes.Count, "routes", $"{routes.Count} closed"));
                statusText = routes.Count > 0 ? $"{routes.Count} ROUTE(S) CLOSED" : "ALL OPEN";
                break;
            }
            case "RFSIGGEN":
            {
                readings.Add(new("RF Band", 2.4, "GHz", "Ready (Hard-Limited)"));
                setpoints["frequencyHz"] = 2_400_000_000.0;
                setpoints["powerDbm"] = 0.0;
                statusText = "RF STANDBY";
                break;
            }
            case "PWRMETER":
            {
                var pm = _session.RfPowerMeter(desc.Role);
                var mp = await pm.MeasurePowerAsync(1, ct).ConfigureAwait(false);
                if (mp.IsSuccess)
                {
                    double mw = (double)mp.Value.Milliwatts;
                    double dbm = mw > 1e-12 ? 10.0 * Math.Log10(mw) : -120.0;
                    readings.Add(new("RF Power", mw, "mW", $"{mw:F3} mW"));
                    readings.Add(new("Level", dbm, "dBm", $"{dbm:F2} dBm"));
                    AppendStripPoint(desc.Role, elapsedSec, dbm);
                }
                statusText = "SENSING";
                break;
            }
            case "COUNTER":
            {
                var cnt = _session.FrequencyCounter(desc.Role);
                var mf = await cnt.MeasureFrequencyAsync(1, ct).ConfigureAwait(false);
                if (mf.IsSuccess)
                {
                    readings.Add(new("Frequency", mf.Value.Megahertz, "MHz", $"{mf.Value.Megahertz:F6} MHz"));
                    AppendStripPoint(desc.Role, elapsedSec, mf.Value.Megahertz);
                }
                statusText = "LOCKED";
                break;
            }
            case "LCR":
            {
                var lcr = _session.LcrMeter(desc.Role);
                var mc = await lcr.MeasureCapacitanceAsync(ct).ConfigureAwait(false);
                var mr = await lcr.MeasureResistanceAsync(ct).ConfigureAwait(false);
                if (mc.IsSuccess) readings.Add(new("Capacitance", mc.Value.Microfarads, "uF", $"{mc.Value.Microfarads:F4} uF"));
                if (mr.IsSuccess) readings.Add(new("ESR", mr.Value.Milliohms, "mOhm", $"{mr.Value.Milliohms:F2} mOhm"));
                statusText = "IMPEDANCE READY";
                break;
            }
            case "VNA":
            {
                var vna = _session.Vna(desc.Role);
                var sp = await vna.MeasureSParameterSweepAsync("S21", 21, ct).ConfigureAwait(false);
                if (sp.IsSuccess && sp.Value.Count > 0)
                {
                    var mid = sp.Value[sp.Value.Count / 2];
                    readings.Add(new("S21 Mag", mid.MagnitudeDb, "dB", $"{mid.MagnitudeDb:F2} dB"));
                    readings.Add(new("S21 Phase", mid.PhaseDegrees, "deg", $"{mid.PhaseDegrees:F1} deg"));
                }
                statusText = "SWEEP READY";
                break;
            }
            case "DAQ":
            {
                var daq = _session.Daq(desc.Role);
                var scan = await daq.ScanChannelsAsync([1, 2, 3, 4], ct).ConfigureAwait(false);
                if (scan.IsSuccess)
                {
                    foreach (var s in scan.Value)
                        readings.Add(new($"CH{s.Channel}", s.Value, s.Unit, $"{s.Value:F3} {s.Unit}"));
                }
                statusText = "SCANNING";
                break;
            }
            case "DIO":
            {
                Dictionary<string, bool> copy;
                using (_stateGate.EnterScope())
                {
                    copy = _trackedDioPins.TryGetValue(desc.Role, out var existing)
                        ? new Dictionary<string, bool>(existing, StringComparer.OrdinalIgnoreCase)
                        : new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase) { ["ARM_CMD"] = false, ["TEST_EN"] = false };
                }
                pins = copy;
                foreach (var (pin, val) in copy)
                    readings.Add(new(pin, val ? 1 : 0, "logic", val ? "HIGH" : "LOW"));
                statusText = "DIO READY";
                break;
            }
            case "INTERLOCK":
            {
                var il = _session.SafetyInterlock(desc.Role);
                var st = await il.GetStatusAsync(ct).ConfigureAwait(false);
                if (st.IsSuccess)
                {
                    interlockArmed = st.Value.IsArmed;
                    interlockTripped = st.Value.IsTripped;
                    readings.Add(new("State", interlockTripped ? 0 : 1, "bool", interlockTripped ? "TRIPPED" : (interlockArmed ? "ARMED" : "DISARMED"), interlockTripped ? "fault" : "normal"));
                    readings.Add(new("Since Kick", st.Value.TimeSinceLastWatchdogKick.TotalSeconds, "s", $"{st.Value.TimeSinceLastWatchdogKick.TotalSeconds:F1} s"));
                    statusText = interlockTripped ? $"TRIPPED: {st.Value.TripReason}" : (interlockArmed ? "ARMED & HEALTHY" : "DISARMED");
                }
                break;
            }
            default:
                readings.Add(new("Status", 1, "ok", "ONLINE"));
                break;
        }

        return new InstrumentPanelState(
            Role: desc.Role,
            InstrumentClass: cls,
            Model: $"{desc.Identity.Manufacturer} {desc.Identity.Model}",
            Backend: desc.Backend.ToString(),
            IsOutputCapable: outputCapable,
            OutputEnabled: outputEnabled,
            ComplianceTripped: complianceTripped,
            InterlockArmed: interlockArmed,
            InterlockTripped: interlockTripped,
            StatusText: statusText,
            Readings: readings,
            Setpoints: setpoints,
            HardLimits: limits,
            StripChart: GetStripChartSnapshot(desc.Role),
            WaveformVolts: waveform,
            ClosedRoutes: routes,
            DigitalPins: pins);
    }

    private void AppendStripPoint(string role, double elapsedSec, double value)
    {
        if (!double.IsFinite(value)) return;
        using (_stateGate.EnterScope())
        {
            if (!_stripCharts.TryGetValue(role, out var q))
            {
                q = new Queue<PanelStripPoint>(MaxStripPoints + 1);
                _stripCharts[role] = q;
            }
            q.Enqueue(new PanelStripPoint(Math.Round(elapsedSec, 3), Math.Round(value, 6)));
            while (q.Count > MaxStripPoints)
                q.Dequeue();
        }
    }

    private IReadOnlyList<PanelStripPoint> GetStripChartSnapshot(string role)
    {
        using (_stateGate.EnterScope())
        {
            return _stripCharts.TryGetValue(role, out var q) ? q.ToArray() : Array.Empty<PanelStripPoint>();
        }
    }

    private void RecordActivity(string role, string action, bool ok, string message, string? errorCode)
    {
        using (_stateGate.EnterScope())
        {
            _activity.AddFirst(new PanelActivityEntry(DateTimeOffset.UtcNow, role, action, ok, message, errorCode));
            while (_activity.Count > MaxActivityEntries)
                _activity.RemoveLast();
        }
    }

    private static PanelHardLimits MapLimits(InstrumentHardLimits lim) => new(
        MaxVoltageV: lim.MaxVoltage?.Volts,
        MinVoltageV: lim.MinVoltage?.Volts,
        MaxCurrentA: lim.MaxCurrent?.Amperes,
        MaxPowerW: lim.MaxPower is { } p ? (double)p.Watts : null,
        MinTemperatureC: lim.MinTemperature?.DegreesCelsius,
        MaxTemperatureC: lim.MaxTemperature?.DegreesCelsius,
        MinFrequencyHz: lim.MinFrequency?.Hertz,
        MaxFrequencyHz: lim.MaxFrequency?.Hertz,
        MinResistanceOhm: lim.MinResistance?.Ohms,
        AutoSafeOnViolation: lim.AutoSafeOnViolation,
        PolicyNote: lim.PolicyNote);
}
