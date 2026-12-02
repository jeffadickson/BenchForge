using BenchForge.Outcomes;

namespace BenchForge.UI;

/// <summary>Single formatted physical measurement displayed on a BenchForge front-panel instrument control.</summary>
/// <param name="Label">Short measurement label (for example, <c>Bus Voltage</c>, <c>Load Current</c>, <c>Chamber Temp</c>).</param>
/// <param name="Value">Numeric value expressed in <paramref name="Unit"/>.</param>
/// <param name="Unit">Physical unit symbol (for example, <c>V</c>, <c>A</c>, <c>W</c>, <c>degC</c>, <c>MHz</c>, <c>dBm</c>, <c>Ohm</c>).</param>
/// <param name="Formatted">Human-readable fixed-precision readout string with unit.</param>
/// <param name="Status">Visual severity status (<c>normal</c>, <c>warn</c>, or <c>fault</c>).</param>
public sealed record PanelReading(
    string Label,
    double Value,
    string Unit,
    string Formatted,
    string Status = "normal");

/// <summary>Single time-series point stored in a panel's bounded live strip-chart history buffer.</summary>
/// <param name="ElapsedSeconds">Logical simulation elapsed seconds (or wall seconds when idle).</param>
/// <param name="Value">Sampled scalar value in the instrument's primary display unit.</param>
public sealed record PanelStripPoint(double ElapsedSeconds, double Value);

/// <summary>Fail-safe hard-limit bounds projected onto a front-panel control so sliders and inputs display exact red-zone ceilings.</summary>
/// <param name="MaxVoltageV">Optional maximum permitted voltage in volts.</param>
/// <param name="MinVoltageV">Optional minimum permitted voltage in volts.</param>
/// <param name="MaxCurrentA">Optional maximum permitted current in amperes.</param>
/// <param name="MaxPowerW">Optional maximum permitted power in watts.</param>
/// <param name="MinTemperatureC">Optional minimum permitted temperature in degrees Celsius.</param>
/// <param name="MaxTemperatureC">Optional maximum permitted temperature in degrees Celsius.</param>
/// <param name="MinFrequencyHz">Optional minimum permitted frequency in hertz.</param>
/// <param name="MaxFrequencyHz">Optional maximum permitted frequency in hertz.</param>
/// <param name="MinResistanceOhm">Optional minimum permitted resistance in ohms.</param>
/// <param name="AutoSafeOnViolation">True when an attempted violation automatically commands safe state.</param>
/// <param name="PolicyNote">Optional ICD or safety traceability note.</param>
public sealed record PanelHardLimits(
    double? MaxVoltageV = null,
    double? MinVoltageV = null,
    double? MaxCurrentA = null,
    double? MaxPowerW = null,
    double? MinTemperatureC = null,
    double? MaxTemperatureC = null,
    double? MinFrequencyHz = null,
    double? MaxFrequencyHz = null,
    double? MinResistanceOhm = null,
    bool AutoSafeOnViolation = false,
    string? PolicyNote = null);

/// <summary>Simulation clock status projected into the front-panel simulation toolbar.</summary>
/// <param name="Mode">Clock mode (<c>Manual</c>, <c>Paused</c>, <c>RealTime</c>, <c>Accelerated</c>, <c>Slowed</c>).</param>
/// <param name="Speed">Logical seconds per wall second.</param>
/// <param name="ElapsedSeconds">Accumulated logical simulation seconds.</param>
public sealed record SimulationClockPanelState(
    string Mode,
    double Speed,
    double ElapsedSeconds);

/// <summary>Headless, framework-agnostic ViewModel snapshot of a single instrument tile on a BenchForge front panel.</summary>
/// <param name="Role">Logical bench role identifier.</param>
/// <param name="InstrumentClass">Canonical instrument class tag (<c>PSU</c>, <c>SMU</c>, <c>DMM</c>, <c>THERMAL</c>, <c>SCOPE</c>, <c>ELOAD</c>, <c>SWITCH</c>, <c>RFSIGGEN</c>, <c>VNA</c>, <c>DAQ</c>, <c>DIO</c>, <c>INTERLOCK</c>, etc.).</param>
/// <param name="Model">Instrument model string.</param>
/// <param name="Backend">Explicit provenance (<c>Physical</c>, <c>Simulated</c>, or <c>Mock</c>).</param>
/// <param name="IsOutputCapable">True when the instrument can energize or source energy to a UUT.</param>
/// <param name="OutputEnabled">Current energized/output-enabled state when applicable.</param>
/// <param name="ComplianceTripped">True when an SMU/PSU is actively clamped by current compliance.</param>
/// <param name="InterlockArmed">True when a safety interlock is armed.</param>
/// <param name="InterlockTripped">True when a safety interlock has tripped.</param>
/// <param name="StatusText">Short human-readable operational status banner.</param>
/// <param name="Readings">Ordered live physical measurements with units.</param>
/// <param name="Setpoints">Current programmed setpoint key-value pairs for pre-populating UI inputs.</param>
/// <param name="HardLimits">Optional registered fail-safe ceilings for red-zone rendering.</param>
/// <param name="StripChart">Recent bounded strip-chart samples for live sparkline/trend rendering.</param>
/// <param name="WaveformVolts">Optional decimated oscilloscope waveform samples in volts.</param>
/// <param name="ClosedRoutes">Optional list of currently closed switch-matrix routes.</param>
/// <param name="DigitalPins">Optional map of discrete digital I/O pin states.</param>
public sealed record InstrumentPanelState(
    string Role,
    string InstrumentClass,
    string Model,
    string Backend,
    bool IsOutputCapable,
    bool OutputEnabled,
    bool ComplianceTripped,
    bool InterlockArmed,
    bool InterlockTripped,
    string StatusText,
    IReadOnlyList<PanelReading> Readings,
    IReadOnlyDictionary<string, double> Setpoints,
    PanelHardLimits? HardLimits = null,
    IReadOnlyList<PanelStripPoint>? StripChart = null,
    IReadOnlyList<double>? WaveformVolts = null,
    IReadOnlyList<string>? ClosedRoutes = null,
    IReadOnlyDictionary<string, bool>? DigitalPins = null);

/// <summary>Recent operator command or safety event entry rendered in the front-panel audit rail.</summary>
/// <param name="TimestampUtc">UTC timestamp when the event occurred.</param>
/// <param name="Role">Instrument role or <c>bench</c>.</param>
/// <param name="Action">Command or action identifier.</param>
/// <param name="Succeeded">True when the operation succeeded; false when denied or faulted.</param>
/// <param name="Message">Concise outcome or structured error message.</param>
/// <param name="ErrorCode">Optional railroad <see cref="BenchError.Code"/> when <paramref name="Succeeded"/> is false.</param>
public sealed record PanelActivityEntry(
    DateTimeOffset TimestampUtc,
    string Role,
    string Action,
    bool Succeeded,
    string Message,
    string? ErrorCode = null);

/// <summary>Complete immutable front-panel ViewModel snapshot consumable by Web Components, Avalonia, Blazor, or WPF.</summary>
/// <param name="BenchName">Logical bench name.</param>
/// <param name="CapturedUtc">UTC timestamp when this snapshot was captured.</param>
/// <param name="SimulationClock">Current simulation clock state.</param>
/// <param name="HasDigitalTwin">True when coupled digital-twin physics back this bench.</param>
/// <param name="AnyOutputEnergized">True when at least one output-capable instrument is currently energized.</param>
/// <param name="AnyInterlockTripped">True when any safety interlock is currently tripped.</param>
/// <param name="Panels">Ordered per-instrument panel ViewModels.</param>
/// <param name="RecentActivity">Recent operator actions, hard-limit blocks, and E-STOP events (newest first).</param>
public sealed record BenchFrontPanelSnapshot(
    string BenchName,
    DateTimeOffset CapturedUtc,
    SimulationClockPanelState SimulationClock,
    bool HasDigitalTwin,
    bool AnyOutputEnergized,
    bool AnyInterlockTripped,
    IReadOnlyList<InstrumentPanelState> Panels,
    IReadOnlyList<PanelActivityEntry> RecentActivity);

/// <summary>Structured front-panel command payload dispatched from any UI control into <see cref="BenchFrontPanelController"/>.</summary>
/// <param name="Action">Command action (<c>estop</c>, <c>sim_advance</c>, <c>psu_set</c>, <c>thermal_set</c>, <c>eload_set</c>, <c>switch_toggle</c>, <c>rf_set</c>, <c>dio_write</c>, <c>interlock_kick</c>, <c>interlock_trip</c>, <c>interlock_reset</c>).</param>
/// <param name="Role">Target instrument role (ignored for bench-wide commands like <c>estop</c> and <c>sim_advance</c>).</param>
/// <param name="VoltageV">Optional voltage setpoint in volts.</param>
/// <param name="CurrentA">Optional current setpoint or compliance limit in amperes.</param>
/// <param name="TemperatureC">Optional temperature setpoint in degrees Celsius.</param>
/// <param name="FrequencyHz">Optional frequency setpoint in hertz.</param>
/// <param name="PowerDbm">Optional RF power setpoint in dBm.</param>
/// <param name="Enabled">Optional output/input/pin enabled state.</param>
/// <param name="Seconds">Optional logical simulation advance duration in seconds.</param>
/// <param name="FromTerminal">Optional switch source terminal name.</param>
/// <param name="ToTerminal">Optional switch destination terminal name.</param>
/// <param name="PinName">Optional discrete digital I/O pin name.</param>
/// <param name="Note">Optional operator note or trip reason.</param>
public sealed record PanelCommandRequest(
    string Action,
    string? Role = null,
    double? VoltageV = null,
    double? CurrentA = null,
    double? TemperatureC = null,
    double? FrequencyHz = null,
    double? PowerDbm = null,
    bool? Enabled = null,
    double? Seconds = null,
    string? FromTerminal = null,
    string? ToTerminal = null,
    string? PinName = null,
    string? Note = null);

/// <summary>Railroad-oriented outcome of executing a front-panel control command, including an updated snapshot.</summary>
/// <param name="Succeeded">True when the command was accepted and applied.</param>
/// <param name="Message">Human-readable summary of the command result.</param>
/// <param name="ErrorCode">Optional railroad <see cref="BenchError.Code"/> when blocked (for example, <c>BF-HARDLIMIT-VOLT</c>).</param>
/// <param name="Remedy">Optional actionable recovery hint from <see cref="BenchError.Remedy"/>.</param>
/// <param name="Snapshot">Fresh <see cref="BenchFrontPanelSnapshot"/> captured immediately after execution.</param>
public sealed record PanelCommandResponse(
    bool Succeeded,
    string Message,
    string? ErrorCode,
    string? Remedy,
    BenchFrontPanelSnapshot Snapshot);
