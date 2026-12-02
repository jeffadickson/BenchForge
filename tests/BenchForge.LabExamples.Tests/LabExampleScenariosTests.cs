using BenchForge.LabExamples;
using Xunit;

namespace BenchForge.LabExamples.Tests;

/// <summary>
/// Dual-mode xUnit verification executing all 10 canonical aerospace &amp; lab example tests
/// (<c>BD-EX-001</c>..`BD-EX-010`) against both <see cref="LabRunMode.CameoMock"/> (<c>Cameo-script</c>
/// unit-typed mocks &amp; digital twin) and <see cref="LabRunMode.ScpiTcp"/> (live raw-TCP <c>ScpiTcpSession</c>
/// transport and generated SCPI drivers).
/// </summary>
public sealed class LabExampleScenariosTests
{
    /// <summary>Verify BD-EX-001 (28V Power Bus Turn-On &amp; Inrush Compliance) passes in both mock and SCPI-TCP modes.</summary>
    /// <param name="mode">Execution mode under test.</param>
    /// <returns>Completion of BD-EX-001 assertions.</returns>
    [Theory]
    [InlineData(LabRunMode.CameoMock)]
    [InlineData(LabRunMode.ScpiTcp)]
    public async Task Example01_PowerBusTurnOn_Passes(LabRunMode mode)
    {
        var r = await LabExampleSuite.Example01_PowerBusTurnOnAsync(mode);
        Assert.Equal("BD-EX-001", r.RequirementId);
        Assert.True(r.Passed, r.Summary);
    }

    /// <summary>Verify BD-EX-002 (Fail-Safe Hard Limits &amp; OVP/OPP) passes in both mock and SCPI-TCP modes.</summary>
    /// <param name="mode">Execution mode under test.</param>
    /// <returns>Completion of BD-EX-002 assertions.</returns>
    [Theory]
    [InlineData(LabRunMode.CameoMock)]
    [InlineData(LabRunMode.ScpiTcp)]
    public async Task Example02_FailSafeHardLimits_Passes(LabRunMode mode)
    {
        var r = await LabExampleSuite.Example02_FailSafeHardLimitsAndOvpAsync(mode);
        Assert.Equal("BD-EX-002", r.RequirementId);
        Assert.True(r.Passed, r.Summary);
    }

    /// <summary>Verify BD-EX-003 (Multi-Point I-V Load Regulation Sweep) passes in both mock and SCPI-TCP modes.</summary>
    /// <param name="mode">Execution mode under test.</param>
    /// <returns>Completion of BD-EX-003 assertions.</returns>
    [Theory]
    [InlineData(LabRunMode.CameoMock)]
    [InlineData(LabRunMode.ScpiTcp)]
    public async Task Example03_LoadRegulationIvSweep_Passes(LabRunMode mode)
    {
        var r = await LabExampleSuite.Example03_LoadRegulationIvSweepAsync(mode);
        Assert.Equal("BD-EX-003", r.RequirementId);
        Assert.True(r.Passed, r.Summary);
    }

    /// <summary>Verify BD-EX-004 (Power Rail Switching Ripple SIMD Scope) passes in both mock and SCPI-TCP modes.</summary>
    /// <param name="mode">Execution mode under test.</param>
    /// <returns>Completion of BD-EX-004 assertions.</returns>
    [Theory]
    [InlineData(LabRunMode.CameoMock)]
    [InlineData(LabRunMode.ScpiTcp)]
    public async Task Example04_RailRippleSimdScope_Passes(LabRunMode mode)
    {
        var r = await LabExampleSuite.Example04_RailRippleSimdScopeAsync(mode);
        Assert.Equal("BD-EX-004", r.RequirementId);
        Assert.True(r.Passed, r.Summary);
    }

    /// <summary>Verify BD-EX-005 (TVAC Thermal Soak &amp; Cycling) passes in both mock and SCPI-TCP modes.</summary>
    /// <param name="mode">Execution mode under test.</param>
    /// <returns>Completion of BD-EX-005 assertions.</returns>
    [Theory]
    [InlineData(LabRunMode.CameoMock)]
    [InlineData(LabRunMode.ScpiTcp)]
    public async Task Example05_TvacThermalCycling_Passes(LabRunMode mode)
    {
        var r = await LabExampleSuite.Example05_TvacThermalCyclingAsync(mode);
        Assert.Equal("BD-EX-005", r.RequirementId);
        Assert.True(r.Passed, r.Summary);
    }

    /// <summary>Verify BD-EX-006 (Switch-Matrix Isolation &amp; Continuity) passes in both mock and SCPI-TCP modes.</summary>
    /// <param name="mode">Execution mode under test.</param>
    /// <returns>Completion of BD-EX-006 assertions.</returns>
    [Theory]
    [InlineData(LabRunMode.CameoMock)]
    [InlineData(LabRunMode.ScpiTcp)]
    public async Task Example06_SwitchMatrixContinuity_Passes(LabRunMode mode)
    {
        var r = await LabExampleSuite.Example06_SwitchMatrixContinuityAsync(mode);
        Assert.Equal("BD-EX-006", r.RequirementId);
        Assert.True(r.Passed, r.Summary);
    }

    /// <summary>Verify BD-EX-007 (S-Band RF Link &amp; +10 dBm Damage Ceiling) passes in both mock and SCPI-TCP modes.</summary>
    /// <param name="mode">Execution mode under test.</param>
    /// <returns>Completion of BD-EX-007 assertions.</returns>
    [Theory]
    [InlineData(LabRunMode.CameoMock)]
    [InlineData(LabRunMode.ScpiTcp)]
    public async Task Example07_SBandRfLinkAndDamageLimit_Passes(LabRunMode mode)
    {
        var r = await LabExampleSuite.Example07_SBandRfLinkAndDamageLimitAsync(mode);
        Assert.Equal("BD-EX-007", r.RequirementId);
        Assert.True(r.Passed, r.Summary);
    }

    /// <summary>Verify BD-EX-008 (VNA S-Parameter Sweep &amp; LCR Impedance) passes in both mock and SCPI-TCP modes.</summary>
    /// <param name="mode">Execution mode under test.</param>
    /// <returns>Completion of BD-EX-008 assertions.</returns>
    [Theory]
    [InlineData(LabRunMode.CameoMock)]
    [InlineData(LabRunMode.ScpiTcp)]
    public async Task Example08_VnaSweepAndLcrImpedance_Passes(LabRunMode mode)
    {
        var r = await LabExampleSuite.Example08_VnaSweepAndLcrImpedanceAsync(mode);
        Assert.Equal("BD-EX-008", r.RequirementId);
        Assert.True(r.Passed, r.Summary);
    }

    /// <summary>Verify BD-EX-009 (Watchdog Interlock, DIO Arming &amp; E-STOP) passes in both mock and SCPI-TCP modes.</summary>
    /// <param name="mode">Execution mode under test.</param>
    /// <returns>Completion of BD-EX-009 assertions.</returns>
    [Theory]
    [InlineData(LabRunMode.CameoMock)]
    [InlineData(LabRunMode.ScpiTcp)]
    public async Task Example09_WatchdogInterlockDioAndEstop_Passes(LabRunMode mode)
    {
        var r = await LabExampleSuite.Example09_WatchdogInterlockDioAndEstopAsync(mode);
        Assert.Equal("BD-EX-009", r.RequirementId);
        Assert.True(r.Passed, r.Summary);
    }

    /// <summary>Verify BD-EX-010 (Brotli FlightRecorder Replay, HTML Report &amp; Live UI) passes in both mock and SCPI-TCP modes.</summary>
    /// <param name="mode">Execution mode under test.</param>
    /// <returns>Completion of BD-EX-010 assertions.</returns>
    [Theory]
    [InlineData(LabRunMode.CameoMock)]
    [InlineData(LabRunMode.ScpiTcp)]
    public async Task Example10_EvidenceBrotliReplayReportAndLiveUi_Passes(LabRunMode mode)
    {
        var r = await LabExampleSuite.Example10_EvidenceBrotliReplayReportAndLiveUiAsync(mode);
        Assert.Equal("BD-EX-010", r.RequirementId);
        Assert.True(r.Passed, r.Summary);
    }
}
