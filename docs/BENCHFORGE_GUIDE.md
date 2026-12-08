# BenchForge Programmer's Guide

**A practical guide for engineers coming from Python, C++, Go, Rust, MATLAB, or LabVIEW.**

BenchForge is a **.NET 11 (C#)** hardware-test and Electrical Ground Support Equipment (EGSE) library designed to replace fragile VISA/SCPI scripts and LabVIEW racks with:

- **One clean front door** ([`Bench`](../src/BenchForge/Client/BenchFrontDoor.cs)) across **16 instrument classes** and **81 built-in SCPI driver/mock pairs** — no NI-VISA or vendor IO Libraries required for TCP/LXI instruments.
- **Unbypassable fail-safe hard limits** ([`InstrumentHardLimits`](../src/BenchForge/Flight/InstrumentHardLimits.cs)) enforced before any command hits the wire, shared identically by your tests, the live Web Front Panel, and AI agents (MCP).
- **Unit-checked, time-aware mocks in `Cameo-script`** ([`.cameo`](../examples/cameo/default_mocks.cameo)) with physical literals (`28.0V`, `500mA`, `14.0Ohm`, `30s`) and deterministic time acceleration.
- **Tamper-evident qualification evidence**: SHA-256 hash-chained Brotli flight traces ([`FlightRecorder`](../src/BenchForge/Flight/FlightRecorder.cs)), deterministic replay, and standalone HTML acceptance reports.

You do **not** need prior C# experience to use BenchForge effectively. This guide teaches the small subset of C# idioms you will actually see, demonstrates every major feature with copy-pasteable examples, and walks step-by-step through adding a brand-new SCPI instrument and mocking its physics with Cameo.

---

## Table of Contents

1. [5-Minute Zero-Code Smoke Test](#1-5-minute-zero-code-smoke-test)
2. [C# & UnitsNet Survival Guide (for Non-C# Programmers)](#2-c--unitsnet-survival-guide-for-non-c-programmers)
3. [Feature Tour with Copy-Pasteable Examples](#3-feature-tour-with-copy-pasteable-examples)
   - [3.1 The 10-Line Bench Front Door & 16 Instrument Classes](#31-the-10-line-bench-front-door--16-instrument-classes)
   - [3.2 Unbypassable Fail-Safe Hard Limits & Monotonic Tightening](#32-unbypassable-fail-safe-hard-limits--monotonic-tightening)
   - [3.3 Mocking with Cameo-script (`.cameo`) & Native Physical Units](#33-mocking-with-cameo-script-cameo--native-physical-units)
   - [3.4 Deterministic Simulation Clocks & Closed-Loop Digital Twins](#34-deterministic-simulation-clocks--closed-loop-digital-twins)
   - [3.5 SIMD Oscilloscope Ripple & Noise Analysis](#35-simd-oscilloscope-ripple--noise-analysis)
   - [3.6 Zero-Install Live Web Front Panel GUI](#36-zero-install-live-web-front-panel-gui)
   - [3.7 Brotli FlightRecorder, Replay & HTML Acceptance Reports](#37-brotli-flightrecorder-replay--html-acceptance-reports)
   - [3.8 Safe AI-Agent Control via Built-In MCP Server](#38-safe-ai-agent-control-via-built-in-mcp-server)
   - [3.9 Dual-Mode Testing: Same Code on Mocks & Real SCPI-TCP Hardware](#39-dual-mode-testing-same-code-on-mocks--real-scpi-tcp-hardware)
   - [3.10 `RailwayForge` Pipelines, `ValidationBag`, OpenTelemetry & RFC 9457 ProblemDetails](#310-railwayforge-pipelines-validationbag-opentelemetry--rfc-9457-problemdetails)
   - [3.11 Opt-In Live Structured Observability with `LogForge`](#311-opt-in-live-structured-observability-with-logforge)
4. [Step-by-Step: Add a New SCPI Instrument & Mock It with Cameo](#4-step-by-step-add-a-new-scpi-instrument--mock-it-with-cameo)
   - [4.1 Schema v1 vs Schema v2 (Important Distinction)](#41-schema-v1-vs-schema-v2-important-distinction)
   - [4.2 Step 1 — Create the Instrument Definition JSON (Schema v1)](#42-step-1--create-the-instrument-definition-json-schema-v1)
   - [4.3 Step 2 — Generate the Typed Driver & SCPI Mock](#43-step-2--generate-the-typed-driver--scpi-mock)
   - [4.4 Step 3 — Use the New Driver Immediately (Mock or Real TCP)](#44-step-3--use-the-new-driver-immediately-mock-or-real-tcp)
   - [4.5 Step 4 — Mock Its Dynamic Physics in Cameo (`.cameo`)](#45-step-4--mock-its-dynamic-physics-in-cameo-cameo)
   - [4.6 Reference Tables: Allowed Units & Magic `AsBench*` Parameter Names](#46-reference-tables-allowed-units--magic-asbench-parameter-names)
5. [Honest Sharp Edges & Current Limitations](#5-honest-sharp-edges--current-limitations)

---

## 1. 5-Minute Zero-Code Smoke Test

BenchForge pins **.NET 11 (`11.0.100`)** via [`global.json`](../global.json) and requires **zero Python**. If you do not have .NET 11 installed globally, the bootstrap script downloads a self-contained SDK into `.tools/dotnet/`:

```bash
# Linux / macOS
bash scripts/bootstrap.sh
export PATH="$PWD/.tools/dotnet:$PATH"

# Windows (PowerShell)
pwsh -File scripts/bootstrap.ps1
```

Once `dotnet --version` prints `11.0.100`, try these four commands — no C# code required:

```bash
# 1. Run all 10 dual-mode aerospace/lab example tests (both Cameo mocks AND live SCPI-TCP sockets)
dotnet run --project examples/BenchForge.LabExamples -c Release -- --mode both

# 2. Inspect the built-in Cameo default mocks (roles, hard limits, clock mode) as JSON
dotnet run --project tools/BenchForge.Cli -c Release -- describe-cameo examples/cameo/default_mocks.cameo

# 3. Run a Cameo bench headless and export an HTML acceptance report + Brotli flight trace
dotnet run --project tools/BenchForge.Cli -c Release -- run-cameo examples/cameo/default_mocks.cameo \
    --report out/report.html --trace out/run.bftrace.br

# 4. Pop up the zero-install live Web Front Panel (open http://127.0.0.1:5055 in your browser)
dotnet run --project tools/BenchForge.Cli -c Release -- ui examples/cameo/default_mocks.cameo --port 5055
```

---

## 2. C# & UnitsNet Survival Guide (for Non-C# Programmers)

If you know Python, C++, Go, or Rust, you already know 95% of what you need. Here is the 5% that trips people up on day one.

### Minimal Standalone Project Setup

To write your own console test script outside the repository's internal test projects, create a `net11.0` console app and reference only the modules you need:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net11.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <!-- Core front door, 16 interfaces, 81 SCPI drivers/mocks, hard limits, FlightRecorder -->
    <ProjectReference Include="path/to/BenchForge/src/BenchForge/BenchForge.csproj" />
    <!-- Optional: add ONLY if you load .cameo scripts -->
    <ProjectReference Include="path/to/BenchForge/src/BenchForge.Cameo/BenchForge.Cameo.csproj" />
    <!-- Optional: add ONLY if you call bench.StartFrontPanelAsync(...) -->
    <ProjectReference Include="path/to/BenchForge/src/BenchForge.UI/BenchForge.UI.csproj" />
  </ItemGroup>
</Project>
```

> **Why did `UseCameoScript(...)` or `StartFrontPanelAsync(...)` disappear from autocomplete?**
> In C#, *extension methods* attach helper methods onto `BenchBuilder` / `BenchSession` from separate packages. You must add **both** the `<ProjectReference>` above **and** the matching `using` directive at the top of your `.cs` file:
> - `using BenchForge.Client;` → `Bench.Create(...)`, `.AddModel(...)`
> - `using BenchForge.Flight;` → `InstrumentHardLimits`, `DigitalTwinPlant`, `FlightRecorder`, `FlightAcceptanceReportGenerator`
> - `using BenchForge.Cameo;` → `.UseCameoScript(...)`, `.UseCameoFile(...)`, `CameoScriptBenchLoader`
> - `using BenchForge.UI;` → `bench.StartFrontPanelAsync(...)`
> - `using BenchForge.Oscilloscopes;` → `WaveformAnalyzer`
> - `using UnitsNet;` → `ElectricPotential`, `ElectricCurrent`, `Power`, `Frequency`, `Temperature`, `ElectricResistance`

### The 4 C# Gotchas to Know Up Front

| Gotcha | What happens if you miss it | What to write instead |
| :--- | :--- | :--- |
| **1. `Power` uses `decimal` (`m` suffix)** | `Power.FromWatts(120.0)` fails to compile (`CS1503`), whereas `ElectricPotential.FromVolts(28.0)` takes `double`. | Always write `Power.FromWatts(120m)` or `Power.FromMilliwatts(5m)` with the `m` suffix! |
| **2. Never ignore a `BenchResult`** | Discarding `await psu.SetVoltageAsync(v);` or writing `default(BenchResult)` now triggers compile-time `RF0001` / `RF0002` diagnostics via `RailwayForge.Analyzers` (`BenchResult<T>` also bridges directly to `Result<T, BenchError>`). | Always check `.IsFailure`, call `.ThrowIfFailure()`, extract values with `.GetValueOrThrow()`, or explicitly discard `_ = ...` when intentional. |
| **3. Only read `.Error` when `.IsFailure`** | Accessing `result.Error` on a successful `BenchResult` throws `InvalidOperationException` (even with `result.Error?.Code`!). | Guard with `if (res.IsFailure) Console.WriteLine(res.Error.Code);` or use `res.Match(ok => ..., err => ...)`. |
| **4. `await using var bench = ...` is RAII** | Looks unfamiliar if coming from Python (`async with`) or C++ (destructors). | `await using var bench = ...` automatically runs `EmergencySafeAllAsync()` when the block exits (even on exception). Also, ignore `.ConfigureAwait(false)` in internal library code — you do **not** need it in console apps or tests. |

### Error-Handling Mental Model: Exceptions vs. `BenchResult<T>`

BenchForge splits errors cleanly along the same line Rust does (`panic!` vs `Result<T, E>`):
- **Setup / programmer typos throw** (`Bench.Create(...).Build()`, `bench.PowerSupply("typo")` — or use `bench.TryGetPowerSupply("typo")` if you want a `BenchResult`).
- **Every instrument operation returns `BenchResult` or `BenchResult<T>`** (never throws on timeouts, disconnects, or limit trips). Each `BenchError` tells you:
  - `Code` (e.g., `BF-HARDLIMIT-VOLT`, `BF-HARDLIMIT-NO-COMPLIANCE`, `BF-GEN-IO`)
  - `Kind` (`Validation`, `SafetyLimit`, `Timeout`, `TransportFault`, `Forbidden`, etc.)
  - `PhysicalStateConfidence` (`Unchanged`, `TransportOnly`, `Verified`, `UnknownRequiresRecovery`) — so you never blindly retry a command that may already have energized hardware!
  - `Remedy` — actionable recovery guidance for humans and AI agents.

---

## 3. Feature Tour with Copy-Pasteable Examples

### 3.1 The 10-Line Bench Front Door & 16 Instrument Classes

One `BenchSession` manages all instruments by logical role name (`"eps_psu"`, `"bus_dmm"`, `"tvac"`). Swap `"mock"` to `"tcp://<ip>:5025"` and your test body stays identical:

```csharp
using BenchForge.Client;
using BenchForge.Flight;
using UnitsNet;

await using var bench = Bench.Create("eps-turnon")
    .AddModel("eps_psu", "KeysightN6705C", "mock") // Or "tcp://10.0.0.12:5025" for real hardware
    .AddModel("bus_dmm", "Keysight34461A", "mock")
    .WithHardLimits("eps_psu", new InstrumentHardLimits(
        MinVoltage: ElectricPotential.Zero,
        MaxVoltage: ElectricPotential.FromVolts(28.0),
        MaxCurrent: ElectricCurrent.FromAmperes(4.0),
        MaxPower: Power.FromWatts(120m),
        AutoSafeOnViolation: true))
    .Build();

var psu = bench.PowerSupply("eps_psu");
var dmm = bench.Dmm("bus_dmm");

// Safety policy: compliance current MUST be programmed before enabling output
(await psu.SetCurrentLimitAsync(ElectricCurrent.FromAmperes(3.5))).ThrowIfFailure();
(await psu.SetVoltageAsync(ElectricPotential.FromVolts(28.0))).ThrowIfFailure();
(await psu.SetOutputEnabledAsync(true)).ThrowIfFailure();

var v = (await dmm.MeasureDcVoltageAsync()).GetValueOrThrow();
Console.WriteLine($"Bus voltage: {v.Volts:F3} V");
// Leaving scope automatically calls bench.EmergencySafeAllAsync()!
```

All **16 canonical instrument classes** share the exact same pattern:

| # | Instrument Class | C# Accessor (`bench.*`) | Cameo Function (`bench.*`) | Generated `AddModel` Support |
| :-: | :--- | :--- | :--- | :--- |
| 1 | Power Supply | `PowerSupply(role)` | `mock_psu(...)` | Yes (e.g., `KeysightN6705C`, `RigolDp832`) |
| 2 | Digital Multimeter | `Dmm(role)` | `mock_dmm(...)` | Yes (e.g., `Keysight34461A`, `KeithleyDmm6500`) |
| 3 | Source Measure Unit | `Smu(role)` | `mock_smu(...)` | Custom `IBenchSourceMeasureUnit` / Cameo mock |
| 4 | Thermal Controller | `Thermal(role)` | `mock_thermal(...)` | Yes (e.g., `LakeShore336`, `LakeShore350`) |
| 5 | Function Generator | `FunctionGenerator(role)` | `mock_fgen(...)` | Yes (e.g., `Keysight33500B`, `TektronixAfg31000`) |
| 6 | Oscilloscope | `Oscilloscope(role)` | `mock_scope(...)` | Custom `IBenchOscilloscope` wrapper / Cameo mock* |
| 7 | Switch Matrix | `SwitchMatrix(role)` | `mock_switch(...)` | Custom `IBenchSwitchMatrix` / Cameo mock |
| 8 | Electronic Load | `ElectronicLoad(role)` | `mock_eload(...)` | Yes (e.g., `KeysightEl34143A`, `Chroma63600`) |
| 9 | RF Signal Generator | `RfSignalGenerator(role)` | `mock_rf_siggen(...)` | Yes (e.g., `RohdeSchwarzSmb100A`, `KeysightN5183B`) |
| 10 | Spectrum Analyzer | `SpectrumAnalyzer(role)` | `mock_spec_an(...)` | Yes (e.g., `KeysightN9020B`, `SiglentSsa3021X`) |
| 11 | RF Power Meter | `RfPowerMeter(role)` | `mock_rf_pwrmeter(...)` | Yes (e.g., `KeysightN1912A`, `RohdeSchwarzNrp`) |
| 12 | Frequency Counter | `FrequencyCounter(role)` | `mock_counter(...)` | Yes (e.g., `Keysight53230A`) |
| 13 | LCR Meter | `LcrMeter(role)` | `mock_lcr(...)` | Yes (e.g., `AgilentE4980`, `HiokiIm3536`) |
| 14 | Vector Network Analyzer | `Vna(role)` | `mock_vna(...)` | Custom `IBenchVectorNetworkAnalyzer` / Cameo mock* |
| 15 | DAQ Scanner | `Daq(role)` | `mock_daq(...)` | Custom `IBenchDaq` / Cameo mock |
| 16 | Digital I/O & Safety Interlock | `DigitalIo(role)`, `SafetyInterlock(role)` | `mock_dio(...)`, `mock_interlock(...)` | Custom `IBench*` / Cameo mock |

*\*Generated SCPI scope/VNA drivers (such as `KeysightDsox3024T`) provide full typed SCPI setters/getters (`TrySetVerticalScaleAsync`, `TryGetVerticalScaleAsync`), and can be wrapped in a 30-line `IBenchOscilloscope` adapter as shown in [`LabExampleSuite.cs`](../examples/BenchForge.LabExamples/LabExampleSuite.cs#L615-L670).*

To list all **81 built-in SCPI models** programmatically:

```csharp
foreach (string model in Bench.AvailableModels())
    Console.WriteLine(model);
```

---

### 3.2 Unbypassable Fail-Safe Hard Limits & Monotonic Tightening

Hard limits are registered **before `Build()`** (which seals the registry) and can **only ever be tightened** at runtime — never relaxed or removed:

```csharp
// Initial envelope: 30 V / 4 A / 100 W
await using var bench = Bench.Create("ovp-check")
    .AddModel("eps_psu", "KeysightN6705C", "mock")
    .WithHardLimits("eps_psu", new InstrumentHardLimits(
        MaxVoltage: ElectricPotential.FromVolts(30.0),
        MaxCurrent: ElectricCurrent.FromAmperes(4.0),
        MaxPower: Power.FromWatts(100m),
        AutoSafeOnViolation: true))
    .Build();

// Program hardware-resident OVP/OCP registers on instruments that support it
(await bench.ProgramAllHardwareLimitsAsync()).ThrowIfFailure();

// Monotonically tighten MaxVoltage from 30 V -> 28 V (keeps 4 A and 100 W ceilings)
var tightened = bench.TryTightenHardLimits("eps_psu",
    new InstrumentHardLimits(MaxVoltage: ElectricPotential.FromVolts(28.0)));

// Attempted relaxation to 40 V is DENIED (BF-HARDLIMIT-RELAX-DENIED)
var relaxAttempt = bench.HardLimits.TryRegister("eps_psu",
    new InstrumentHardLimits(MaxVoltage: ElectricPotential.FromVolts(40.0),
        MaxCurrent: ElectricCurrent.FromAmperes(4.0), MaxPower: Power.FromWatts(100m)));
Console.WriteLine(relaxAttempt.IsFailure ? relaxAttempt.Error.Code : "unexpected");

// Exceeding voltage (29 V > 28 V) is blocked BEFORE hitting SCPI (BF-HARDLIMIT-VOLT)
var overV = await bench.PowerSupply("eps_psu").SetVoltageAsync(ElectricPotential.FromVolts(29.0));
// Exceeding V * I power product (27 V * 4 A = 108 W > 100 W) is also blocked (BF-HARDLIMIT-POWER)!
```

Tip: Call `.RequireHardLimitsForPhysical()` on `BenchBuilder` to make `Build()` refuse to start if any real `tcp://` source instrument is missing a hard limit.

---

### 3.3 Mocking with Cameo-script (`.cameo`) & Native Physical Units

> **Quick clarification — `.cameo` vs `.cameo.json`:**
> - **`.cameo` (`Cameo-script`)** is BenchForge's recommended unit-typed scripting DSL (powered by `external/cameo-script` + `SharpUnits`), with inline physics functions (`load_fn`, `measure_v_fn`, `step_fn`) and compile-time ISO-80000 dimensional analysis.
> - **`.cameo.json`** is an optional declarative SysML QUDV JSON manifest format (`DeclarativeBenchLoader`) that can also configure a coupled `DigitalTwinPlant` declaratively.

Here is a complete `.cameo` file showing native unit literals, hard limits, and a live physics callback:

```cameo
// my_eps_bench.cameo
bench.name("spacecraft-eps")
bench.sim_clock("Manual", 100.0)

// Native SharpUnits math: V / Ohm -> A, plus 250 mA quiescent draw once bus > 3 V
fn eps_bus_load(v: SharpUnits.Quantity, t_s: number) -> SharpUnits.Quantity {
    let load_i = (v / 14.0Ohm).in_unit("A")
    if v.in_unit("V").value > 3.0 {
        return load_i + 250mA
    }
    return load_i
}

// First-order TVAC chamber thermal step model (called when simulation time advances)
fn tvac_step(sp_c: number, cur_c: number, dt_s: number) -> number {
    return cur_c + (sp_c - cur_c) * (1.0 - math.exp(-dt_s / 60.0))
}

bench.mock_psu("eps_psu", load_r = 14.0Ohm, default_i = 500mA, load_fn = eps_bus_load)
bench.hard_limit("eps_psu", min_v = 0.0V, max_v = 28.0V, max_i = 4.0A, max_p = 120.0W, auto_safe = true)

bench.mock_dmm("bus_dmm", v = 28.0V, r = 14.0Ohm)
bench.mock_thermal("tvac", init_t = units.point(25.0, "degC"), step_fn = tvac_step)
bench.hard_limit("tvac", min_t = units.point(-40.0, "degC"), max_t = units.point(85.0, "degC"))

bench.mock_rf_siggen("rf_tx")
bench.hard_limit("rf_tx", min_f = 2.0GHz, max_f = 2.5GHz, max_p = bench.dbm(10.0))
bench.mock_interlock("interlock", timeout = 30s)
```

Load it from C# in one line:

```csharp
using BenchForge.Cameo;

await using var bench = CameoScriptBenchLoader
    .BuildBenchFromFile("my_eps_bench.cameo")
    .GetValueOrThrow();
```

#### Cameo-script Syntax Cheat Sheet
- **Numeric type**: `number` (not `float`/`double`).
- **Physical literals**: `28.0V`, `250mA`, `14.0Ohm`, `50mOhm`, `120.0W`, `10.0MHz`, `2.4GHz`, `1.0uF`, `30s`.
- **Affine temperatures**: `units.point(25.0, "degC")` (distinguishes absolute °C points from temperature deltas).
- **RF power in dBm**: `bench.dbm(10.0)` (converts to linear watts automatically).
- **Physics callback signatures**:
  - `mock_psu` / `mock_smu` (`load_fn`): `fn(v: SharpUnits.Quantity, t_s: number) -> SharpUnits.Quantity`
  - `mock_dmm` (`measure_v_fn`): `fn(t_s: number) -> SharpUnits.Quantity`
  - `mock_thermal` (`step_fn`): `fn(setpoint_c: number, current_c: number, dt_s: number) -> number`
- **Built-in SCPI model from Cameo**: `bench.model("eps_psu", "KeysightN6705C", "mock")` or `"tcp://10.0.0.12:5025"`.

---

### 3.4 Deterministic Simulation Clocks & Closed-Loop Digital Twins

Never `Thread.Sleep` for a 30-minute thermal soak or a 30-second watchdog timeout in CI:

```csharp
// Advance simulated time deterministically by 3 minutes in < 1 millisecond!
(await bench.Thermal("tvac").SetSetpointAsync(Temperature.FromDegreesCelsius(75.0))).ThrowIfFailure();
bench.AdvanceSimulationTime(TimeSpan.FromSeconds(180));
var tHot = (await bench.Thermal("tvac").MeasureTemperatureAsync()).GetValueOrThrow();
```

When multiple instruments need to **interact electrically** (e.g., increasing ELoad current causes harness IR voltage droop on the DMM, or opening a switch-matrix relay drops the DMM reading to 0 V), wire them to a shared [`DigitalTwinPlant`](../src/BenchForge/Flight/DigitalTwinPlant.cs):

```csharp
var twin = new DigitalTwinPlant(new DigitalTwinParameters(
    BaseLoadResistanceOhms: 14.0,
    BusSeriesResistanceOhms: 0.10));
var sw = new StatefulMockSwitchMatrix("sw");

await using var bench = Bench.Create("coupled-bus")
    .WithDigitalTwin(twin)
    .AddInstrument(sw)
    .AddInstrument(new CoupledTwinPowerSupply("psu", twin))
    .AddInstrument(new CoupledTwinElectronicLoad("eload", twin))
    .AddInstrument(new CoupledTwinDmm("dmm", twin, sw, "BUS_A->UUT_V"))
    .Build();
```

---

### 3.5 SIMD Oscilloscope Ripple & Noise Analysis

[`WaveformAnalyzer.Analyze`](../src/BenchForge/Oscilloscopes/WaveformAnalyzer.cs) validates finiteness (preventing NaN poisoning) and uses .NET `Vector<double>` SIMD instructions with zero native libraries:

```csharp
using BenchForge.Oscilloscopes;

var wf = (await bench.Oscilloscope("bus_scope").AcquireWaveformVoltsAsync(channel: 1)).GetValueOrThrow();
var stats = WaveformAnalyzer.Analyze(wf).GetValueOrThrow();
Console.WriteLine($"Mean={stats.Mean:F3} V, AC RMS={stats.AcRms * 1000:F2} mV, Vpp={stats.PeakToPeak * 1000:F2} mV, SIMD={stats.SimdAccelerated}");
```

---

### 3.6 Zero-Install Live Web Front Panel GUI

One line exposes a live, zero-CDN HTML5 Front Panel bound to your exact `BenchSession` (gauges, PSU controls, oscilloscope SVG trace, hard-limit enforcement returning HTTP `409 Conflict`, and a big red **E-STOP** button):

```csharp
using BenchForge.UI;

await using var ui = await bench.StartFrontPanelAsync(port: 5055);
Console.WriteLine($"Front Panel live at {ui.BaseUri}");
```

> **Security note:** Non-loopback binds (e.g., `0.0.0.0`) require an explicit bearer token (`authToken`) so nobody on your lab LAN can energize hardware unauthenticated.

---

### 3.7 Brotli FlightRecorder, Replay & HTML Acceptance Reports

Every command, hard-limit check, and custom telemetry event is SHA-256 hash-chained with both logical simulation time and UTC wall clock, compressed with Brotli, verifiable offline, and rendered into a standalone HTML qualification report:

```csharp
bench.Recorder.Record("eps_psu", "TurnOnCheck", "Pass", "28.00 V / 2.25 A within envelope");
bench.RecordStep("BusTurnOn", passed: true, "Nominal voltage & inrush verified");

(await bench.Recorder.SaveBrotliAsync("out/run.bftrace.br")).ThrowIfFailure();
var loaded = (await FlightRecorder.LoadBrotliAsync("out/run.bftrace.br")).GetValueOrThrow();
var replay = FlightTraceReplayer.Replay(loaded).GetValueOrThrow(); // Verifies every SHA-256 chain link!

var evidence = bench.SealEvidence(uutSerial: "FM-01", operatorName: "J. Engineer");
string html = FlightAcceptanceReportGenerator.RenderHtml(
    evidence, bench.HardLimits, Array.Empty<HardwareProtectionReport>(), bench.SimulationClock.Status(), loaded);
File.WriteAllText("out/report.html", html);
```

---

### 3.8 Safe AI-Agent Control via Built-In MCP Server

Run BenchForge as a Model Context Protocol (MCP) stdio server:

```bash
dotnet run --project tools/BenchForge.Cli -c Release -- mcp-serve examples/cameo/default_mocks.cameo
```

AI agents can inspect bench roles (`bench_describe`), read telemetry (`bench_dmm_measure_dc_v`), tighten limits (`bench_tighten_hard_limits`), advance simulation clocks, or trigger `bench_emergency_safe_all` — and **structurally cannot relax or bypass hard limits** because every MCP call routes through the same sealed `BenchSession`.

---

### 3.9 Dual-Mode Testing: Same Code on Mocks & Real SCPI-TCP Hardware

See all 10 complete, runnable dual-mode scenarios in [`examples/BenchForge.LabExamples/LabExampleSuite.cs`](../examples/BenchForge.LabExamples/LabExampleSuite.cs) (`BD-EX-001` through `BD-EX-010`):
- **PSU turn-on & compliance-before-output-on** (`BD-EX-001`)
- **OVP/OPP & monotonic limit tightening** (`BD-EX-002`)
- **Multi-point I-V load regulation sweep** (`BD-EX-003`)
- **Rail ripple SIMD scope check** (`BD-EX-004`)
- **TVAC accelerated thermal cycling** (`BD-EX-005`)
- **Switch-matrix isolation & continuity** (`BD-EX-006`)
- **S-Band RF link & +10 dBm LNA damage ceiling** (`BD-EX-007`)
- **VNA S21 passband sweep & LCR capacitor ESR** (`BD-EX-008`)
- **Watchdog interlock, DIO arming, DAQ scan & E-STOP** (`BD-EX-009`)
- **Live Web Front Panel + Brotli replay + HTML report** (`BD-EX-010`)

Run them against mocks, loopback SCPI-TCP, or real lab hardware:

```bash
dotnet run --project examples/BenchForge.LabExamples -c Release -- --mode both
```

---

### 3.10 `RailwayForge` Pipelines, `ValidationBag`, OpenTelemetry & RFC 9457 ProblemDetails

`BenchError` implements `RailwayForge.IForgeError` (while retaining `PhysicalStateConfidence`, `RequiresRecovery`, and `Remedy`), `BenchResult` implements C# 15 `[Union]` / `IUnion` with compile-time `RF0001`/`RF0002` checks across the solution, and `BenchResult<T>` converts zero-boxing to `Result<T, BenchError>`:

```csharp
using System.Diagnostics;
using BenchForge.Outcomes;
using RailwayForge;

// 1. Accumulate multiple preflight validation errors before failing
var bag = new ValidationBag<BenchError>();
bag.Check(volts <= 28.0, BenchError.Validation("BF-V", "Voltage exceeds 28V", "eps_psu"))
   .Check(currentLimit > 0.0, BenchError.Validation("BF-I", "Current limit required", "eps_psu"));
BenchResult<string> config = bag.BuildBenchResult(() => "ready");

// 2. Zero-boxing railway pipeline + fallback recovery
Result<double, BenchError> rw = (await bench.Dmm("bus_dmm").MeasureDcVoltageAsync()).Map(v => v.Volts);
double voltsOrSafe = rw.TryGetValue(out double val) ? val : 0.0;

// 3. Zero-dependency OpenTelemetry span + metrics (tags railway.outcome + error.code)
using var source = new ActivitySource("MyLab.Bench");
var traced = await source.TraceBenchAsync("dmm.measure", () => bench.Dmm("bus_dmm").MeasureDcVoltageAsync());
```

---

### 3.11 Opt-In Live Structured Observability with `LogForge`

Keep `FlightRecorder` as your deterministic SHA-256 qualification trace (`.bftrace.br`), and optionally attach `BenchForge.Observability.LogForge` for live structured telemetry, unit-aware `SharpUnits` queries (`BusVoltage>27500mV`, `ChamberTemp>70degC`), SCPI logging, secret redaction, and an optional zero-install LogForge Web SPA:

```csharp
using BenchForge.Observability.LogForge;
using UnitsNet;

await using var bench = Bench.Create("obs-bench")
    .AddModel("dmm", "Keysight34461A", "mock")
    .Build();

var sink = bench.AttachLogForge(); // Disposed automatically with bench!
var v = (await bench.Dmm("dmm").MeasureDcVoltageAsync()).GetValueOrThrow();
_ = sink.LogMeasurement("dmm", "BusVoltage", v);
_ = sink.LogMeasurement("tvac", "ChamberTemp", Temperature.FromDegreesCelsius(75.0));

// Unit-aware queries convert mV <-> V and degC <-> K automatically:
var highVoltage = sink.Query("BusVoltage>=0V kind:si.voltage");
var hotSoak = sink.Query("ChamberTemp>70degC");
```

---

## 4. Step-by-Step: Add a New SCPI Instrument & Mock It with Cameo

### 4.1 Schema v1 vs Schema v2 (Important Distinction)

Before creating a JSON file, know which schema does what:

| Schema | File Pattern & Folder | Tooling | What It Produces |
| :--- | :--- | :--- | :--- |
| **Schema v1 (Active Production)** | `instrument-definitions/<vendor>/<model>.instrument.json` | `tools/BenchForge.DriverGen` | Real typed SCPI driver + `*Mock.g.cs` in `src/BenchForge/Generated/`, **auto-discovered by `BenchBuilder.AddModel(...)` and Cameo `bench.model(...)`**. |
| **Schema v2 (Review-Gated Preview)** | `instrument-definitions/drafts/<model>.definition.json` | `tools/BenchForge.InstrumentDefiner` (`validate`, `review-gate`) + `DriverGen --preview-v2` | Simulation-only preview in `generated/BenchForge.Instruments/Code` with strict provenance/manual-review gating. Not yet wired into `AddModel(...)`. |

**To add a working driver right now, use Schema v1 below.**

---

### 4.2 Step 1 — Create the Instrument Definition JSON (Schema v1)

Create `instrument-definitions/acme/ps2000.instrument.json` (clean-room SCPI commands verified from the manufacturer's programming manual):

```json
{
  "schemaVersion": 1,
  "manufacturer": "Acme",
  "model": "PS2000",
  "class": "PowerSupply",
  "driverName": "AcmePs2000",
  "description": "Clean-room SCPI profile for Acme PS2000 dual-channel DC power supply; validate against manual before physical use.",
  "channels": {
    "count": 2
  },
  "parameters": [
    {
      "name": "Voltage",
      "kind": "setting",
      "quantity": "ElectricPotential",
      "unit": "Volt",
      "description": "Programmed DC output voltage",
      "mock": { "defaultValue": 0.0 },
      "query": "SOUR{channel}:VOLT?",
      "set": "SOUR{channel}:VOLT {value}",
      "minimum": 0,
      "maximum": 60
    },
    {
      "name": "CurrentLimit",
      "kind": "setting",
      "quantity": "ElectricCurrent",
      "unit": "Ampere",
      "description": "Programmed current compliance limit",
      "mock": { "defaultValue": 1.0 },
      "query": "SOUR{channel}:CURR?",
      "set": "SOUR{channel}:CURR {value}",
      "minimum": 0,
      "maximum": 10
    },
    {
      "name": "MeasuredVoltage",
      "kind": "measurement",
      "quantity": "ElectricPotential",
      "unit": "Volt",
      "description": "Measured terminal voltage",
      "mock": { "defaultValue": 0.0 },
      "query": "MEAS:VOLT? CH{channel}",
      "minimum": 0,
      "maximum": 62
    },
    {
      "name": "MeasuredCurrent",
      "kind": "measurement",
      "quantity": "ElectricCurrent",
      "unit": "Ampere",
      "description": "Measured output current",
      "mock": { "defaultValue": 0.0 },
      "query": "MEAS:CURR? CH{channel}",
      "minimum": 0,
      "maximum": 10.5
    }
  ]
}
```

**Three Schema v1 rules to remember:**
1. Only characters `[A-Za-z0-9_:+? .{}-]` are allowed in `query` / `set` templates (no commas `,` or parentheses `()`).
2. If `channels.count > 1`, every parameter's `query` and `set` must include `{channel}`.
3. Use the exact parameter names in [Section 4.6](#46-reference-tables-allowed-units--magic-asbench-parameter-names) so `DriverGen` automatically emits the canonical `AsBenchPowerSupply(...)` / `AsBenchDmm(...)` adapter!

---

### 4.3 Step 2 — Generate the Typed Driver & SCPI Mock

Run `BenchForge.DriverGen` — it reads every `*.instrument.json` and emits **both** `src/BenchForge/Generated/AcmePs2000.g.cs` (typed driver + `AsBenchPowerSupply` adapter) and `AcmePs2000Mock.g.cs` (in-memory SCPI register mock), complete with XML documentation:

```bash
# 1. Generate driver + mock
dotnet run --project tools/BenchForge.DriverGen -c Release -- instrument-definitions src/BenchForge/Generated

# 2. Verify generated code matches definitions (no drift)
dotnet run --project tools/BenchForge.DriverGen -c Release -- instrument-definitions src/BenchForge/Generated --check

# 3. Build and run documentation + requirement checks (zero new doc gaps required!)
dotnet build BenchForge.slnx -c Release --verbosity minimal
make docs-check
```

No manual registration table to edit! `BenchFrontDoor` discovers `AcmePs2000` automatically via reflection as soon as `BenchForge` compiles.

---

### 4.4 Step 3 — Use the New Driver Immediately (Mock or Real TCP)

```csharp
using BenchForge.Client;
using BenchForge.Flight;
using UnitsNet;

// Swap "mock" -> "tcp://10.0.0.50:5025" when ready for the physical bench!
await using var bench = Bench.Create("acme-checkout")
    .AddModel("dut_psu", "AcmePs2000", "mock")
    .WithHardLimits("dut_psu", new InstrumentHardLimits(
        MaxVoltage: ElectricPotential.FromVolts(28.0),
        MaxCurrent: ElectricCurrent.FromAmperes(4.0),
        MaxPower: Power.FromWatts(112m),
        AutoSafeOnViolation: true))
    .Build();

var psu = bench.PowerSupply("dut_psu");
(await psu.SetCurrentLimitAsync(ElectricCurrent.FromAmperes(2.5), channel: 1)).ThrowIfFailure();
(await psu.SetVoltageAsync(ElectricPotential.FromVolts(28.0), channel: 1)).ThrowIfFailure();
(await psu.SetOutputEnabledAsync(true, channel: 1)).ThrowIfFailure();
var v = (await psu.MeasureVoltageAsync(channel: 1)).GetValueOrThrow();
```

---

### 4.5 Step 4 — Mock Its Dynamic Physics in Cameo (`.cameo`)

Notice the difference between the **two mock layers** — each has a specific job:

1. **Generated `AcmePs2000Mock` (`AddModel(..., "mock")` or Cameo `bench.model("dut_psu", "AcmePs2000", "mock")`)**:
   - Great for testing **exact SCPI wire formatting**, bounds validation, and command transcripts.
   - It is a **static register map**: setting `Voltage` stores the setpoint register, but does *not* dynamically compute `MeasuredCurrent = V / R(t)`.
2. **Behavioral Cameo Mock (`bench.mock_psu("dut_psu", ..., load_fn = ...)`)**:
   - Great for testing **real test logic & physics**: Ohm's law load draw, inrush transients, thermal drift, and time-accelerated soaks!

Because both bind to the **exact same role name (`"dut_psu"`) and hard limits**, you keep your test procedure 100% identical and switch only the bench setup:

```cameo
// acme_ps2000_twin.cameo
bench.name("acme-checkout")
bench.sim_clock("Manual", 10.0)

// Realistic UUT load: 1.5 A inrush during first 2 s, then steady 14 Ohm + 200 mA quiescent draw
fn uut_load(v: SharpUnits.Quantity, t_s: number) -> SharpUnits.Quantity {
    let steady = (v / 14.0Ohm).in_unit("A") + 200mA
    if t_s < 2.0 && v.in_unit("V").value > 5.0 {
        return steady + 1.5A
    }
    return steady
}

bench.mock_psu("dut_psu", load_r = 14.0Ohm, default_i = 200mA, load_fn = uut_load)
bench.hard_limit("dut_psu", max_v = 28.0V, max_i = 4.0A, max_p = 112.0W, auto_safe = true)
```

Now run the exact same checkout function in both modes:

```csharp
async Task RunCheckoutAsync(BenchSession bench)
{
    var psu = bench.PowerSupply("dut_psu");
    (await psu.SetCurrentLimitAsync(ElectricCurrent.FromAmperes(4.0))).ThrowIfFailure();
    (await psu.SetVoltageAsync(ElectricPotential.FromVolts(28.0))).ThrowIfFailure();
    (await psu.SetOutputEnabledAsync(true)).ThrowIfFailure();

    var iInrush = (await psu.MeasureCurrentAsync()).GetValueOrThrow();
    bench.AdvanceSimulationTime(TimeSpan.FromSeconds(5));
    var iSteady = (await psu.MeasureCurrentAsync()).GetValueOrThrow();
    Console.WriteLine($"Inrush={iInrush.Amperes:F2} A -> Steady={iSteady.Amperes:F2} A");
}

// Mode 1: Dynamic Cameo physics mock
await using (var simBench = CameoScriptBenchLoader.BuildBenchFromFile("acme_ps2000_twin.cameo").GetValueOrThrow())
    await RunCheckoutAsync(simBench);

// Mode 2: Real Acme PS2000 over SCPI-TCP
await using (var hwBench = Bench.Create("acme-checkout")
    .AddModel("dut_psu", "AcmePs2000", "tcp://10.0.0.50:5025")
    .WithHardLimits("dut_psu", new InstrumentHardLimits(
        MaxVoltage: ElectricPotential.FromVolts(28.0),
        MaxCurrent: ElectricCurrent.FromAmperes(4.0),
        MaxPower: Power.FromWatts(112m), AutoSafeOnViolation: true))
    .Build())
    await RunCheckoutAsync(hwBench);
```

---

### 4.6 Reference Tables: Allowed Units & Magic `AsBench*` Parameter Names

#### Allowed `quantity` / `unit` Pairs in Schema v1 (`BenchForge.DriverGen`)

| `quantity` | `unit` | Generated C# Type (`UnitsNet`) |
| :--- | :--- | :--- |
| `ElectricPotential` | `Volt` | `ElectricPotential` |
| `ElectricCurrent` | `Ampere` | `ElectricCurrent` |
| `ElectricResistance` | `Ohm` | `ElectricResistance` |
| `ElectricCapacitance` | `Farad` | `ElectricCapacitance` |
| `Power` | `Watt` | `Power` (`decimal` backing) |
| `Frequency` | `Hertz` | `Frequency` |
| `Temperature` | `DegreeCelsius` | `Temperature` |
| `Duration` | `Second` | `Duration` |
| `Ratio` | `Percent` | `Ratio` |

#### Parameter Names That Auto-Generate `AsBench*` Adapters

`BenchForge.DriverGen` selects which canonical `IBench*` adapter to emit based on your parameter names (regardless of the JSON `"class"` label):

| Adapter Generated | Required Parameter Names (R = `query`, W = `set`, R/W = both) |
| :--- | :--- |
| `AsBenchDmm` | R: `DcVoltage`, `DcCurrent`, `Resistance` |
| `AsBenchPowerSupply` | R/W: `Voltage` (or `SourceVoltage`) + `CurrentLimit` (or `CurrentCompliance`); R: `MeasuredVoltage`, `MeasuredCurrent` |
| `AsBenchThermalController` | W: `SetpointTemperature`; R: `MeasuredTemperature` |
| `AsBenchFunctionGenerator` | R/W: `Frequency`, `Amplitude` |
| `AsBenchRfSignalGenerator` | R/W: `Frequency`, `OutputPower` |
| `AsBenchSpectrumAnalyzer` | R/W: `CenterFrequency`; W: `SpanFrequency`, `ResolutionBandwidth` |
| `AsBenchElectronicLoad` | W: `CurrentSink`, `ResistanceLoad`; R: `MeasuredVoltage`, `MeasuredCurrent`, `MeasuredPower` |
| `AsBenchRfPowerMeter` | W: `SensorFrequency`; R: `MeasuredPower` |
| `AsBenchFrequencyCounter` | R: `MeasuredFrequency`, `MeasuredPeriod` |
| `AsBenchLcrMeter` | W: `TestFrequency`, `TestVoltage`; R: `MeasuredCapacitance`, `MeasuredResistance` |

For classes not in this table (Oscilloscope, SMU, SwitchMatrix, VNA, DAQ, DIO, SafetyInterlock), implement the matching `IBench*` interface in C# and register it with `builder.AddInstrument(myAdapter)` (see `ScpiTcpOscilloscopeAdapter` in [`LabExampleSuite.cs`](../examples/BenchForge.LabExamples/LabExampleSuite.cs#L615-L670)).

---

## 5. Honest Sharp Edges & Current Limitations

BenchForge is explicit about what is verified vs. still evolving (see [`requirements/COVERAGE.md`](../requirements/COVERAGE.md)):

1. **Physical hardware validation**: All 81 clean-room SCPI profiles are verified against unit tests and loopback SCPI-TCP sockets, **not** energized physical instruments yet. Always verify SCPI strings and channel syntax against your instrument's programming manual before connecting real hardware.
2. **Multi-channel PSU output enable**: `GeneratedBenchPowerSupply.SetOutputEnabledAsync` currently sends `OUTP ON` / `OUTP OFF` without a channel suffix (e.g., `,(@1)`), and `SafeStateAsync` zeroes channel 1 voltage without sending `OUTP OFF`. Verify channel-enable syntax for multi-channel supplies.
3. **Cameo callbacks**: Behavioral callbacks (`load_fn`, `measure_v_fn`, `step_fn`) currently attach to `mock_psu`/`mock_smu`, `mock_dmm`, and `mock_thermal` — not yet to generated `*Mock.g.cs` sessions or coupled `DigitalTwinPlant` graphs (use C# `WithDigitalTwin(...)` or `.cameo.json` for coupled electrical twins).
4. **Checking `BenchResult` vs `BenchResult<T>`**: `RailwayForge.Analyzers` enforces compile-time `RF0001`/`RF0002` checks on void actuation/safety calls returning `BenchResult` and `RailwayForge.Result<T, BenchError>`, while generic `BenchResult<T>` keeps `.Value` compatibility (bridge it via `.ToRailway()` or inspect `.IsFailure`/`.GetValueOrThrow()`).
5. **TCP session lifetime**: `AddModel(..., "tcp://...")` opens a `ScpiTcpSession`; for long-running services that create/destroy many short-lived `BenchSession` instances, dispose custom `ScpiTcpSession` handles explicitly.
