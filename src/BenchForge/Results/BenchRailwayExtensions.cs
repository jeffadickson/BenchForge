using System.Diagnostics;
using RailwayForge;
using RailwayForge.OpenTelemetry;

namespace BenchForge.Outcomes;

/// <summary>
/// Bridges <see cref="ValidationBag{TError}"/> multi-error accumulation and <c>RailwayForge.OpenTelemetry</c>
/// <see cref="ActivitySource"/> tracing directly onto <see cref="BenchResult"/> and <see cref="BenchResult{T}"/>.
/// </summary>
public static class BenchRailwayExtensions
{
    /// <summary>
    /// Build a single <see cref="BenchResult{T}"/> from a <see cref="ValidationBag{TError}"/> of <see cref="BenchError"/>,
    /// aggregating every recorded validation message if one or more checks failed.
    /// </summary>
    /// <typeparam name="T">Success payload type.</typeparam>
    /// <param name="bag">Accumulated validation bag.</param>
    /// <param name="factory">Success factory invoked only when zero validation errors occurred.</param>
    /// <param name="aggregateCode">Stable error code assigned when multiple validation errors occurred (single failures preserve their own error).</param>
    /// <returns>Successful <see cref="BenchResult{T}"/> or aggregated <see cref="BenchError"/> failure.</returns>
    public static BenchResult<T> BuildBenchResult<T>(
        this ValidationBag<BenchError> bag,
        Func<T> factory,
        string aggregateCode = "BF-VALIDATION-MULTI")
    {
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentException.ThrowIfNullOrWhiteSpace(aggregateCode);

        var built = bag.Build(factory);
        if (built.TryGetValue(out var value, out var errors))
            return BenchResult<T>.Ok(value);

        if (errors.Count == 1)
            return BenchResult<T>.Fail(errors[0]);

        string combined = string.Join("; ", errors.Select(e => $"[{e.Code}] {e.Message}"));
        var resources = errors.Select(e => e.ResourceId).Where(r => !string.IsNullOrWhiteSpace(r)).Distinct(StringComparer.Ordinal).ToArray();
        string? resource = resources.Length == 1 ? resources[0] : null;
        return BenchResult<T>.Fail(BenchError.Validation(
            aggregateCode,
            combined,
            resource,
            errors[0].Remedy));
    }

    /// <summary>
    /// Build a raw multi-error <c>RailwayForge</c> <see cref="Result{T, TError}"/> preserving all accumulated <see cref="BenchError"/> entries.
    /// </summary>
    /// <typeparam name="T">Success payload type.</typeparam>
    /// <param name="bag">Accumulated validation bag.</param>
    /// <param name="factory">Success factory invoked only when zero validation errors occurred.</param>
    /// <returns>Multi-error <see cref="Result{T, TError}"/>.</returns>
    public static Result<T, IReadOnlyList<BenchError>> BuildAll<T>(
        this ValidationBag<BenchError> bag,
        Func<T> factory)
    {
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(factory);
        return bag.Build(factory);
    }

    /// <summary>
    /// Execute a value-producing async bench operation inside an OpenTelemetry <see cref="Activity"/> span and
    /// <c>RailwayForge.OpenTelemetry</c> metric recorder, tagging <c>railway.outcome</c> and <c>error.code</c>.
    /// </summary>
    /// <typeparam name="T">Success payload type.</typeparam>
    /// <param name="source">Instrumentation activity source.</param>
    /// <param name="operationName">Logical operation or span name.</param>
    /// <param name="operation">Async operation returning <see cref="BenchResult{T}"/>.</param>
    /// <param name="kind">OpenTelemetry span kind.</param>
    /// <param name="cancellationToken">Cancellation token checked prior to execution.</param>
    /// <returns>Original <see cref="BenchResult{T}"/> outcome.</returns>
    public static async Task<BenchResult<T>> TraceBenchAsync<T>(
        this ActivitySource source,
        string operationName,
        Func<Task<BenchResult<T>>> operation,
        ActivityKind kind = ActivityKind.Internal,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationName);
        ArgumentNullException.ThrowIfNull(operation);

        var traced = await source.TraceAsync<T, BenchError>(
            operationName,
            async () => (await operation().ConfigureAwait(false)).ToRailway(),
            kind,
            cancellationToken).ConfigureAwait(false);

        return BenchResult<T>.FromRailway(traced);
    }

    /// <summary>
    /// Execute a void-equivalent async bench operation inside an OpenTelemetry <see cref="Activity"/> span and
    /// <c>RailwayForge.OpenTelemetry</c> metric recorder, tagging <c>railway.outcome</c> and <c>error.code</c>.
    /// </summary>
    /// <param name="source">Instrumentation activity source.</param>
    /// <param name="operationName">Logical operation or span name.</param>
    /// <param name="operation">Async operation returning <see cref="BenchResult"/>.</param>
    /// <param name="kind">OpenTelemetry span kind.</param>
    /// <param name="cancellationToken">Cancellation token checked prior to execution.</param>
    /// <returns>Original <see cref="BenchResult"/> outcome.</returns>
    public static async Task<BenchResult> TraceBenchAsync(
        this ActivitySource source,
        string operationName,
        Func<Task<BenchResult>> operation,
        ActivityKind kind = ActivityKind.Internal,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationName);
        ArgumentNullException.ThrowIfNull(operation);

        var traced = await source.TraceAsync<BenchError>(
            operationName,
            async () => (await operation().ConfigureAwait(false)).ToRailway(),
            kind,
            cancellationToken).ConfigureAwait(false);

        return BenchResult.FromRailway(traced);
    }
}
