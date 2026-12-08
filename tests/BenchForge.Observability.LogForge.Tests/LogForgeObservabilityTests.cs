using System.Net;
using BenchForge.Client;
using BenchForge.Flight;
using BenchForge.Observability;
using BenchForge.Observability.LogForge;
using BenchForge.Outcomes;
using BenchForge.Simulation;
using LogForge.Core.Models;
using Microsoft.Extensions.Logging;
using UnitsNet;
using Xunit;

namespace BenchForge.Observability.LogForge.Tests;

/// <summary>
/// Verifies opt-in <c>LogForge</c> integration: failure-isolated <see cref="FlightRecorder"/> mirroring,
/// <c>UnitsNet</c> -&gt; <c>SharpUnits</c> unit-aware queries, <see cref="LoggingScpiSession"/> forwarding,
/// secret redaction, fail-closed non-loopback auth, and the embedded LogForge web viewer.
/// </summary>
public sealed class LogForgeObservabilityTests
{
    /// <summary>Verify AttachLogForge mirrors FlightRecorder events into LogEventStore without mutating the SHA-256 hash chain.</summary>
    /// <returns>Async completion of mirroring verification.</returns>
    [Fact]
    public async Task AttachLogForgeMirrorsFlightRecorderEventsCleanly()
    {
        BenchLogForgeSink sink;
        await using (var bench = Bench.Create("logforge-mirror-bench")
            .AddModel("psu", "KeysightN6705C", "mock")
            .WithHardLimits("psu", new InstrumentHardLimits(MaxVoltage: ElectricPotential.FromVolts(28.0)))
            .Build())
        {
            sink = bench.AttachLogForge(opts => opts.RunId = "run-mirror-01");
            Assert.Null(sink.ViewerUrl);

            bench.Recorder.Record("psu", "NominalTurnOn", "Ok", "28.0V verified");
            _ = bench.AdvanceSimulationTime(TimeSpan.FromSeconds(10)).GetValueOrThrow();

            var overV = await bench.PowerSupply("psu").SetVoltageAsync(ElectricPotential.FromVolts(35.0));
            Assert.True(overV.IsFailure);
            _ = sink.LogOutcome("psu", "SetVoltage", overV);

            var verified = FlightRecorder.VerifyBundle(bench.Recorder.ExportBundle());
            Assert.True(verified.IsSuccess);
            Assert.Equal(0, bench.Recorder.ObserverFailureCount);

            var events = sink.Store.GetSnapshot();
            Assert.True(events.Count >= 3);
            Assert.Contains(events, e => e.Logger == "BenchForge.Flight.psu" && e.Message.Contains("28.0V verified", StringComparison.Ordinal));
            Assert.Contains(events, e => e.Level == LogSeverity.Error && e.Properties.TryGetValue("ErrorCode", out var code) && Equals(code, "BF-HARDLIMIT-VOLT"));
        }

        // Owned disposable shuts down automatically with BenchSession disposal.
        Assert.Equal(0, sink.SinkFailureCount);
    }

    /// <summary>Verify throwing FlightRecorder subscribers are isolated in ObserverFailureCount without breaking trace chain integrity.</summary>
    [Fact]
    public void ThrowingFlightRecorderObserverIsIsolatedWithoutBreakingChain()
    {
        var clock = new AdjustableSimulationClock();
        var recorder = new FlightRecorder("fault-iso", clock);
        using var sub = recorder.Subscribe(_ => throw new InvalidOperationException("boom"));

        var ev1 = recorder.Record("psu", "SetVoltage", "Ok", "12V");
        var ev2 = recorder.Record("dmm", "Measure", "Ok", "12.01V");

        Assert.Equal(2, recorder.ObserverFailureCount);
        Assert.Equal(2, ev2.Sequence);
        Assert.Equal(ev1.EntrySha256, ev2.PreviousSha256);
        Assert.True(FlightRecorder.VerifyBundle(recorder.ExportBundle()).IsSuccess);
    }

    /// <summary>Verify UnitsNet telemetry logs expose SharpUnits quantities that evaluate unit-aware queries accurately.</summary>
    /// <returns>Async completion of unit query verification.</returns>
    [Fact]
    public async Task UnitsNetMeasurementsEvaluateSharpUnitsQueriesAcrossUnits()
    {
        await using var bench = Bench.Create("unit-query-bench").Build();
        var sink = bench.AttachLogForge(o => o.MirrorFlightRecorder = false);

        _ = sink.LogMeasurement("dmm", "BusVoltage", ElectricPotential.FromVolts(28.0));
        _ = sink.LogMeasurement("psu", "RailCurrent", ElectricCurrent.FromAmperes(2.25));
        _ = sink.LogMeasurement("tvac", "ChamberTemp", Temperature.FromDegreesCelsius(75.0));
        _ = sink.LogMeasurement("rf", "CarrierFreq", Frequency.FromGigahertz(2.25));
        _ = sink.LogMeasurement("psu", "BusPower", Power.FromWatts(63m));
        _ = sink.LogMeasurement("lcr", "DecoupleCap", ElectricCapacitance.FromMicrofarads(1.0));

        Assert.Single(sink.Query("BusVoltage>27500mV"));
        Assert.Empty(sink.Query("BusVoltage>30V"));
        Assert.Single(sink.Query("RailCurrent>=2000mA"));
        Assert.Single(sink.Query("ChamberTemp>70degC"));
        Assert.Empty(sink.Query("ChamberTemp>80degC"));
        Assert.Single(sink.Query("has:quantity kind:si.voltage"));
    }

    /// <summary>Verify LoggingScpiSession + LogForgeLoggerProvider forwards SCPI events 7600/7601/7602 while LogForge redacts secrets.</summary>
    /// <returns>Async completion of SCPI logging and redaction verification.</returns>
    [Fact]
    public async Task LoggingScpiSessionAndSecretRedactionFlowIntoLogForge()
    {
        await using var bench = Bench.Create("scpi-redact-bench").Build();
        var sink = bench.AttachLogForge(opts =>
        {
            opts.MirrorFlightRecorder = false;
            opts.RedactSecrets = true;
            opts.MinimumLogLevel = LogLevel.Trace;
        });

        var scpi = sink.CreateScpiSession(new LoopbackFakeScpiSession(), new ScpiLoggingOptions("Keysight34461A"));
        string reading = scpi.Query("MEAS:VOLT:DC?");
        Assert.Equal("28.001", reading);

        var logger = sink.CreateLogger<LogForgeObservabilityTests>();
        logger.LogInformation("Authenticated remote host token={token} password={password}", "secret-tok-999", "hunter2");

        var events = sink.Store.GetSnapshot();
        Assert.Contains(events, e => e.Message.Contains("Keysight34461A", StringComparison.Ordinal) && e.Message.Contains("[redacted]", StringComparison.Ordinal));
        var authEvent = Assert.Single(events, e => e.Properties.ContainsKey("token"));
        Assert.DoesNotContain("secret-tok-999", authEvent.Properties["token"]?.ToString() ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", authEvent.Message, StringComparison.Ordinal);
    }

    /// <summary>Verify embedded LogForge viewer starts on ephemeral port and enforces fail-closed non-loopback token policy.</summary>
    /// <returns>Async completion of embedded web viewer verification.</returns>
    [Fact]
    public async Task EmbeddedLogForgeViewerStartsAndEnforcesFailClosedNonLoopbackPolicy()
    {
        await using var failBench = Bench.Create("non-loopback-fail").Build();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            failBench.AttachLogForgeAsync(opts =>
            {
                opts.StartEmbeddedViewer = true;
                opts.BindAddress = IPAddress.Any;
                opts.WebApiToken = null;
            }));

        await using var bench = Bench.Create("embedded-viewer-bench")
            .AddMockDmm("dmm", ElectricPotential.FromVolts(5.0))
            .Build();

        var sink = await bench.AttachLogForgeAsync(opts =>
        {
            opts.StartEmbeddedViewer = true;
            opts.EmbeddedWebPort = 0;
        });

        Assert.NotNull(sink.ViewerUrl);
        _ = sink.LogMeasurement("dmm", "LogicRail", ElectricPotential.FromVolts(5.05));

        using var http = new HttpClient { BaseAddress = new Uri(sink.ViewerUrl!) };
        var rootResp = await http.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, rootResp.StatusCode);

        var apiResp = await http.GetAsync("/api/events");
        Assert.Equal(HttpStatusCode.OK, apiResp.StatusCode);
        string body = await apiResp.Content.ReadAsStringAsync();
        Assert.Contains("LogicRail", body, StringComparison.Ordinal);
    }

    private sealed class LoopbackFakeScpiSession : IScpiSession
    {
        public void Write(string command) { }
        public string Query(string command) => "28.001";
    }
}
