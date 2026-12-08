using System.Diagnostics;
using System.Runtime.CompilerServices;
using BenchForge.Outcomes;
using RailwayForge;
using Xunit;

namespace BenchForge.Tests;

/// <summary>
/// Verifies core <c>RailwayForge</c> integration across <see cref="BenchError"/> (<see cref="IForgeError"/>),
/// C# 15 <c>[Union]</c>/<see cref="IUnion"/> on <see cref="BenchResult"/>, zero-boxing <see cref="BenchResult{T}"/>
/// interop, <see cref="ValidationBag{TError}"/>, and <see cref="BenchRailwayExtensions.TraceBenchAsync{T}"/>.
/// </summary>
public sealed class RailwayForgeIntegrationTests
{
    /// <summary>Verify BenchError implements IForgeError without losing physical-state safety metadata.</summary>
    [Fact]
    public void BenchErrorImplementsIForgeErrorWithSafetyMetadata()
    {
        var err = new BenchError(
            "BF-HARDLIMIT-VOLT",
            BenchErrorKind.EnvelopeViolation,
            "29 V exceeds 28 V ceiling.",
            ResourceId: "eps_psu",
            CorrelationId: "corr-42",
            Confidence: PhysicalStateConfidence.Unchanged,
            IsRetryable: false,
            RequiresRecovery: false,
            Remedy: "Command <= 28 V.");

        IForgeError asIForge = err;
        Assert.Equal("BF-HARDLIMIT-VOLT", asIForge.Code);
        Assert.Equal("29 V exceeds 28 V ceiling.", asIForge.Message);
        Assert.Equal(PhysicalStateConfidence.Unchanged, err.Confidence);
        Assert.False(err.IsRetryable);
        Assert.False(err.RequiresRecovery);
        Assert.Equal("Command <= 28 V.", err.Remedy);
        Assert.Equal("corr-42", err.CorrelationId);
    }

    /// <summary>Verify BenchResult implements C# 15 [Union] / IUnion, 3-state semantics, and round-trips to RailwayForge.</summary>
    [Fact]
    public void BenchResultSupportsUnionTryGetValueAndRailwayRoundTrip()
    {
        BenchResult ok = BenchResult.Ok();
        Assert.True(ok.IsSuccess);
        Assert.False(ok.IsFailure);
        Assert.False(ok.IsUninitialized);
        Assert.True(ok.HasValue);
        Assert.True(ok.TryGetValue(out Unit _));
        Assert.False(ok.TryGetValue(out BenchError _));
        Assert.True(ok.TryGetValue(out Unit _, out _));

        IUnion unionOk = ok;
        Assert.NotNull(unionOk.Value);
        Result<BenchError> rwOk = ok;
        Assert.True(rwOk.IsOk);
        BenchResult backOk = rwOk;
        Assert.Equal(ok, backOk);
        Assert.Equal(ok.GetHashCode(), backOk.GetHashCode());

        var err = BenchError.Validation("BF-TEST", "Invalid parameter", "psu_1");
        BenchResult fail = err;
        Assert.False(fail.IsSuccess);
        Assert.True(fail.IsFailure);
        Assert.False(fail.IsUninitialized);
        Assert.True(fail.TryGetValue(out BenchError captured));
        Assert.Equal("BF-TEST", captured.Code);
        Assert.False(fail.TryGetValue(out Unit _, out var errOut));
        Assert.Equal("BF-TEST", errOut.Code);

        Result<BenchError> rwFail = fail.ToRailway();
        Assert.True(rwFail.IsError);
        BenchResult backFail = BenchResult.FromRailway(rwFail);
        Assert.Equal(fail, backFail);

#pragma warning disable RF0002 // Intentionally testing uninitialized default(BenchResult) safety contract
        BenchResult uninit = default;
#pragma warning restore RF0002
        Assert.True(uninit.IsUninitialized);
        Assert.False(uninit.HasValue);
        Assert.True(uninit.IsFailure);
        Assert.Throws<InvalidOperationException>(() => uninit.ToRailway());
    }

    /// <summary>Verify BenchResult&lt;T&gt; preserves Value and bridges zero-boxing to RailwayForge Result&lt;T, BenchError&gt;.</summary>
    [Fact]
    public void BenchResultGenericBridgesToRailwayAndRecovers()
    {
        var ok = BenchResult<double>.Ok(28.05);
        Assert.True(ok.TryGetValue(out double val, out _));
        Assert.Equal(28.05, val, precision: 6);
        Assert.Equal(28.05, ok.Recover(_ => 0.0), precision: 6);

        Result<double, BenchError> rwOk = ok;
        Assert.True(rwOk.TryGetValue(out double rwVal));
        Assert.Equal(28.05, rwVal, precision: 6);
        BenchResult<double> roundTrip = rwOk;
        Assert.Equal(ok, roundTrip);

        var err = new BenchError("BF-READ", BenchErrorKind.Timeout, "Readback timed out.", "dmm");
        var fail = BenchResult<double>.Fail(err);
        Assert.False(fail.TryGetValue(out _, out var outErr));
        Assert.Equal("BF-READ", outErr.Code);
        Assert.Equal(-1.0, fail.Recover(_ => -1.0));

        Result<double, BenchError> rwFail = fail;
        Assert.True(rwFail.IsError);
        Assert.Equal(fail, BenchResult<double>.FromRailway(rwFail));
    }

    /// <summary>Verify ValidationBag&lt;BenchError&gt; accumulates multiple validation failures into BuildBenchResult and BuildAll.</summary>
    [Fact]
    public void ValidationBagAccumulatesErrorsIntoBenchResult()
    {
        var bag = new ValidationBag<BenchError>();
        bag.Check(false, BenchError.Validation("BF-V1", "Voltage out of range", "psu"))
           .Check(true, BenchError.Validation("BF-SKIP", "Should not trigger", "psu"))
           .Check(false, BenchError.Validation("BF-I1", "Current limit missing", "psu"));

        BenchResult<string> aggregated = bag.BuildBenchResult(() => "configured", "BF-PREFLIGHT-MULTI");
        Assert.True(aggregated.IsFailure);
        Assert.Equal("BF-PREFLIGHT-MULTI", aggregated.Error.Code);
        Assert.Contains("BF-V1", aggregated.Error.Message);
        Assert.Contains("BF-I1", aggregated.Error.Message);
        Assert.Equal("psu", aggregated.Error.ResourceId);

        Result<string, IReadOnlyList<BenchError>> all = bag.BuildAll(() => "configured");
        Assert.True(all.TryGetError(out var list));
        Assert.Equal(2, list.Count);
    }

    /// <summary>Verify TraceBenchAsync emits RailwayForge OpenTelemetry span tags on both success and failure.</summary>
    /// <returns>Async completion of OpenTelemetry verification.</returns>
    [Fact]
    public async Task TraceBenchAsyncEmitsOpenTelemetryOutcomeTags()
    {
        string sourceName = "BenchForge.Tests.Otel." + Guid.NewGuid().ToString("N");
        var activities = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name == sourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = a => activities.Add(a)
        };
        ActivitySource.AddActivityListener(listener);

        using var source = new ActivitySource(sourceName);

        var ok = await source.TraceBenchAsync(
            "psu.set_voltage",
            () => Task.FromResult(BenchResult<double>.Ok(28.0)));
        Assert.True(ok.IsSuccess);
        Assert.Equal(28.0, ok.Value, precision: 6);

        var err = BenchError.EnvelopeViolation("BF-HARDLIMIT-VOLT", "35V > 28V", "eps_psu", "Clamp <= 28V.");
        var fail = await source.TraceBenchAsync(
            "psu.set_voltage_over",
            () => Task.FromResult(BenchResult.Fail(err)));
        Assert.True(fail.IsFailure);

        Assert.Equal(2, activities.Count);
        Assert.Equal("ok", activities[0].GetTagItem("railway.outcome"));
        Assert.Equal("error", activities[1].GetTagItem("railway.outcome"));
        Assert.Equal("BF-HARDLIMIT-VOLT", activities[1].GetTagItem("error.code"));
    }
}
