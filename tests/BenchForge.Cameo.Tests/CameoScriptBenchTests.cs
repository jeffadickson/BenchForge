using BenchForge.Cameo;
using BenchForge.Client;
using UnitsNet;
using Xunit;

namespace BenchForge.Cameo.Tests;

/// <summary>
/// Verification of real <c>Cameo-script</c> (<c>.cameo</c>) bench &amp; mock authoring with native <c>SharpUnits</c>
/// physical unit literals, time-driven simulation callbacks, fail-closed dimensional checks, and the streamlined
/// <see cref="Bench"/> front door across all 81 built-in SCPI models.
/// </summary>
public sealed class CameoScriptBenchTests
{
    private static string RepoRoot => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    /// <summary>Verify DefaultMocksCameoScript and examples/cameo/default_mocks.cameo provision all 16 canonical classes with live Cameo unit callbacks.</summary>
    /// <returns>Completion of default Cameo-script mock assertions.</returns>
    [Fact]
    public async Task RealCameoDefaultMocksScriptRunsWithUnitsTimeAndHardLimits()
    {
        string path = Path.Combine(RepoRoot, "examples", "cameo", "default_mocks.cameo");
        Assert.True(File.Exists(path), $"Expected real Cameo script at {path}");

        var res = CameoScriptBenchLoader.BuildBenchFromFile(path);
        Assert.True(res.IsSuccess, res.IsFailure ? res.Error.Message : null);
        await using var bench = res.Value;

        Assert.Equal("benchforge-cameo-default-mocks", bench.BenchName);
        Assert.Equal(17, bench.Describe().Count);

        // 1. Live Cameo eps_bus_load(v, t_s) callback: at 28 V -> 28/14 + 0.25 = 2.25 A!
        Assert.True((await bench.PowerSupply("psu").SetCurrentLimitAsync(ElectricCurrent.FromAmperes(4.0))).IsSuccess);
        Assert.True((await bench.PowerSupply("psu").SetVoltageAsync(ElectricPotential.FromVolts(28.0))).IsSuccess);
        Assert.True((await bench.PowerSupply("psu").SetOutputEnabledAsync(true)).IsSuccess);
        var current = await bench.PowerSupply("psu").MeasureCurrentAsync();
        Assert.True(current.IsSuccess);
        Assert.Equal(2.25, current.Value.Amperes, 4);

        // 2. Cameo hard_limit("psu", max_v = 32.0V) blocks 33.0 V fail-closed
        var overV = await bench.PowerSupply("psu").SetVoltageAsync(ElectricPotential.FromVolts(33.0));
        Assert.True(overV.IsFailure);
        Assert.Equal("BF-HARDLIMIT-VOLT", overV.Error.Code);

        // 3. Live Cameo tvac_step(setpoint_c, current_c, dt_s) advances on BenchSession.AdvanceSimulationTime!
        Assert.True((await bench.Thermal("thermal").SetSetpointAsync(Temperature.FromDegreesCelsius(85.0))).IsSuccess);
        double t0 = (await bench.Thermal("thermal").MeasureTemperatureAsync()).Value.DegreesCelsius;
        Assert.Equal(25.0, t0, 3);
        Assert.True(bench.AdvanceSimulationTime(TimeSpan.FromSeconds(60)).IsSuccess);
        double t60 = (await bench.Thermal("thermal").MeasureTemperatureAsync()).Value.DegreesCelsius;
        // 25 + (85 - 25) * (1 - e^-1) ~= 62.927 C
        Assert.InRange(t60, 62.5, 63.5);

        // 4. Native unit literals across RF, Counter, LCR, and Watchdog Interlock
        Assert.Equal(10.0, (await bench.FrequencyCounter("counter").MeasureFrequencyAsync()).Value.Megahertz, 6);
        Assert.Equal(1.0, (double)(await bench.RfPowerMeter("rf_pwrmeter").MeasurePowerAsync()).Value.Milliwatts, 4);
        Assert.Equal(1.0, (await bench.LcrMeter("lcr").MeasureCapacitanceAsync()).Value.Microfarads, 6);
        Assert.Equal(50.0, (await bench.LcrMeter("lcr").MeasureResistanceAsync()).Value.Milliohms, 6);

        // 30s Cameo watchdog literal already elapsed 60s -> tripped!
        Assert.True((await bench.SafetyInterlock("interlock").GetStatusAsync()).Value.IsTripped);
    }

    /// <summary>Verify time-varying Cameo DMM callback and ISO 80000 dimensional mismatch rejection.</summary>
    /// <returns>Completion of time callback and dimensional safety assertions.</returns>
    [Fact]
    public async Task CameoTimeVaryingDmmAndDimensionalMismatchFailClosed()
    {
        string rampScript = """
bench.name("cameo-time-ramp")
fn rail_ramp(t_s: number) -> SharpUnits.Quantity {
    return units.qty(5.0 + 0.5 * t_s, "V")
}
bench.mock_dmm("rail_dmm", v = 5.0V, r = 100.0Ohm, measure_v_fn = rail_ramp)
""";

        var ok = CameoScriptBenchLoader.BuildBenchFromScript(rampScript);
        Assert.True(ok.IsSuccess, ok.IsFailure ? ok.Error.Message : null);
        await using var bench = ok.Value;

        Assert.Equal(5.0, (await bench.Dmm("rail_dmm").MeasureDcVoltageAsync()).Value.Volts, 4);
        Assert.True(bench.AdvanceSimulationTime(TimeSpan.FromSeconds(10)).IsSuccess);
        Assert.Equal(10.0, (await bench.Dmm("rail_dmm").MeasureDcVoltageAsync()).Value.Volts, 4);

        // Dimensional mismatch: passing frequency (10.0MHz) to max_v must fail closed!
        string badDim = """
bench.mock_psu("psu")
bench.hard_limit("psu", max_v = 10.0MHz)
""";
        var fail = CameoScriptBenchLoader.BuildBenchFromScript(badDim);
        Assert.True(fail.IsFailure);
        Assert.Equal("BF-CAMEO-UNIT", fail.Error.Code);
    }

    /// <summary>Verify streamlined Bench front door and 1-line BenchBuilder.AddModel across all 81 built-in SCPI models.</summary>
    /// <returns>Completion of model catalog and C# front-door assertions.</returns>
    [Fact]
    public async Task StreamlinedBenchFrontDoorLoadsBuiltInScpiModelsByNameAndInsideCameo()
    {
        var models = Bench.AvailableModels();
        Assert.True(models.Count >= 81, $"Expected >= 81 built-in SCPI models, found {models.Count}.");
        Assert.Contains("KeysightN6705C", models);
        Assert.Contains("Keysight34461A", models);
        Assert.Contains("LakeShore336", models);

        await using var bench = Bench.Create("lab-rack-demo")
            .AddModel("eps_psu", "KeysightN6705C", "mock")
            .AddModel("bus_dmm", "Keysight-34461A", "mock")
            .AddModel("cryo", "LakeShore336", "mock")
            .UseCameoScript("""
bench.hard_limit("eps_psu", max_v = 28.0V, max_i = 3.0A, max_p = 80.0W)
bench.model("aux_smu", "Keithley2450", "mock")
""")
            .Build();

        Assert.Equal(4, bench.Describe().Count);
        Assert.True((await bench.PowerSupply("eps_psu").SetCurrentLimitAsync(ElectricCurrent.FromAmperes(2.0))).IsSuccess);
        Assert.True((await bench.PowerSupply("eps_psu").SetVoltageAsync(ElectricPotential.FromVolts(24.0))).IsSuccess);
        var blocked = await bench.PowerSupply("eps_psu").SetVoltageAsync(ElectricPotential.FromVolts(30.0));
        Assert.True(blocked.IsFailure);
        Assert.Equal("BF-HARDLIMIT-VOLT", blocked.Error.Code);

        Assert.True((await bench.Dmm("bus_dmm").MeasureDcVoltageAsync()).IsSuccess);
        Assert.True((await bench.Thermal("cryo").MeasureTemperatureAsync()).IsSuccess);
    }
}
