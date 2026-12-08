using BenchForge.Outcomes;
using Microsoft.AspNetCore.Http;
using RailwayForge.AspNetCore;

namespace BenchForge.Host.Server.Security;

/// <summary>
/// Wraps a domain <see cref="BenchError"/> as a <c>RailwayForge.AspNetCore</c> <see cref="IHttpError"/>
/// so HTTP handlers can emit standardized RFC 9457 ProblemDetails while preserving flight-hardware fields
/// (<see cref="BenchError.Confidence"/>, <see cref="BenchError.RequiresRecovery"/>, and <see cref="BenchError.Remedy"/>).
/// </summary>
public sealed class BenchHttpError : IHttpError
{
    private readonly IDictionary<string, object?> _extensions;

    /// <summary>Wrap a <see cref="BenchError"/> for RFC 9457 ProblemDetails serialization.</summary>
    /// <param name="error">BenchForge domain error.</param>
    public BenchHttpError(BenchError error)
    {
        Error = error ?? throw new ArgumentNullException(nameof(error));
        var ext = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["kind"] = error.Kind.ToString(),
            ["confidence"] = error.Confidence.ToString(),
            ["isRetryable"] = error.IsRetryable,
            ["requiresRecovery"] = error.RequiresRecovery
        };
        if (!string.IsNullOrWhiteSpace(error.ResourceId))
            ext["resourceId"] = error.ResourceId;
        if (!string.IsNullOrWhiteSpace(error.CorrelationId))
            ext["correlationId"] = error.CorrelationId;
        if (!string.IsNullOrWhiteSpace(error.Remedy))
            ext["remedy"] = error.Remedy;
        _extensions = ext;
    }

    /// <summary>Underlying BenchForge domain error.</summary>
    public BenchError Error { get; }

    /// <inheritdoc />
    public string Code => Error.Code;

    /// <inheritdoc />
    public string Message => Error.Message;

    /// <inheritdoc />
    public int StatusCode => MapStatusCode(Error.Kind);

    /// <inheritdoc />
    public string Title => MapTitle(Error.Kind);

    /// <inheritdoc />
    public string? Type => $"https://benchforge.dev/errors/{Uri.EscapeDataString(Error.Code)}";

    /// <inheritdoc />
    public IDictionary<string, object?>? Extensions => _extensions;

    internal static int MapStatusCode(BenchErrorKind kind) => kind switch
    {
        BenchErrorKind.Unauthorized => StatusCodes.Status401Unauthorized,
        BenchErrorKind.Forbidden => StatusCodes.Status403Forbidden,
        BenchErrorKind.ResourceNotFound => StatusCodes.Status404NotFound,
        BenchErrorKind.LeaseFenced
            or BenchErrorKind.RecoveryRequired
            or BenchErrorKind.QueueSaturated
            or BenchErrorKind.ComplianceTripped
            or BenchErrorKind.CalibrationExpired => StatusCodes.Status409Conflict,
        BenchErrorKind.EnvelopeViolation
            or BenchErrorKind.LimitExceeded
            or BenchErrorKind.GuardDenied
            or BenchErrorKind.Validation => StatusCodes.Status400BadRequest,
        BenchErrorKind.Timeout => StatusCodes.Status504GatewayTimeout,
        BenchErrorKind.UnsupportedCapability => StatusCodes.Status501NotImplemented,
        BenchErrorKind.TransportFault => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError
    };

    internal static string MapTitle(BenchErrorKind kind) => kind switch
    {
        BenchErrorKind.Validation => "Validation Error",
        BenchErrorKind.Unauthorized => "Unauthorized",
        BenchErrorKind.Forbidden => "Forbidden",
        BenchErrorKind.LeaseFenced => "Lease Fenced",
        BenchErrorKind.GuardDenied => "Safety Guard Denied",
        BenchErrorKind.EnvelopeViolation => "Safety Envelope Violation",
        BenchErrorKind.CalibrationExpired => "Calibration Expired",
        BenchErrorKind.ResourceNotFound => "Resource Not Found",
        BenchErrorKind.UnsupportedCapability => "Unsupported Capability",
        BenchErrorKind.QueueSaturated => "Command Queue Saturated",
        BenchErrorKind.Timeout => "Instrument Timeout",
        BenchErrorKind.TransportFault => "Transport Fault",
        BenchErrorKind.ProtocolFault => "Protocol Fault",
        BenchErrorKind.PersistenceFault => "Persistence Fault",
        BenchErrorKind.CancelledBeforeDispatch => "Cancelled Before Dispatch",
        BenchErrorKind.UncertainPhysicalState => "Uncertain Physical State",
        BenchErrorKind.RecoveryRequired => "Recovery Required",
        BenchErrorKind.LimitExceeded => "Hard Limit Exceeded",
        BenchErrorKind.ComplianceTripped => "Compliance Tripped",
        _ => "Internal Bench Fault"
    };
}

/// <summary>
/// RFC 9457 ProblemDetails adapters built on <c>RailwayForge.AspNetCore</c> for
/// <see cref="BenchError"/>, <see cref="BenchResult"/>, and <see cref="BenchResult{T}"/>.
/// </summary>
public static class BenchProblemDetailsAdapter
{
    /// <summary>Convert <paramref name="error"/> into an RFC 9457 ProblemDetails <see cref="IResult"/>.</summary>
    /// <param name="error">Structured BenchForge error.</param>
    /// <returns>HTTP ProblemDetails response carrying typed status and safety extensions.</returns>
    public static IResult ToProblemDetails(this BenchError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new BenchHttpError(error).ToProblemDetails();
    }

    /// <summary>Convert <paramref name="result"/> into HTTP 204 No Content (or custom <paramref name="onOk"/>) or RFC 9457 ProblemDetails.</summary>
    /// <param name="result">Void-equivalent BenchForge outcome.</param>
    /// <param name="onOk">Optional custom success response factory.</param>
    /// <returns>HTTP result preserving structured flight-hardware error details.</returns>
    public static IResult ToProblemDetailsResult(this BenchResult result, Func<IResult>? onOk = null)
    {
        if (result.TryGetValue(out _, out var error))
            return onOk is not null ? onOk() : Results.NoContent();
        return error.ToProblemDetails();
    }

    /// <summary>Convert <paramref name="result"/> into HTTP 200 OK (or custom <paramref name="onOk"/>) or RFC 9457 ProblemDetails.</summary>
    /// <typeparam name="T">Success payload type.</typeparam>
    /// <param name="result">Value-producing BenchForge outcome.</param>
    /// <param name="onOk">Optional custom success response factory.</param>
    /// <returns>HTTP result preserving structured flight-hardware error details.</returns>
    public static IResult ToProblemDetailsResult<T>(this BenchResult<T> result, Func<T, IResult>? onOk = null)
    {
        if (result.TryGetValue(out var value, out var error))
            return onOk is not null ? onOk(value) : Results.Ok(value);
        return error.ToProblemDetails();
    }
}
