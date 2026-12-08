using System.Net;
using System.Text.Json;
using BenchForge.Host.Server.Security;
using BenchForge.Outcomes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BenchForge.Host.Tests;

/// <summary>
/// Verifies RFC 9457 ProblemDetails adapters built on <c>RailwayForge.AspNetCore</c>
/// for <see cref="BenchError"/> and <see cref="BenchResult{T}"/> while preserving flight-hardware extensions.
/// </summary>
public sealed class BenchProblemDetailsTests
{
    /// <summary>Verify BenchProblemDetailsAdapter maps BenchError kinds to RFC 9457 status codes and preserves domain extensions.</summary>
    /// <returns>Async completion of HTTP ProblemDetails verification.</returns>
    [Fact]
    public async Task ProblemDetailsAdapterPreservesFlightHardwareExtensionsAndStatuses()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddProblemDetails();

        var app = builder.Build();
        app.MapGet("/test/ok", () => BenchResult<double>.Ok(28.0).ToProblemDetailsResult());
        app.MapGet("/test/limit", () => BenchResult<double>.Fail(
            BenchError.EnvelopeViolation("BF-HARDLIMIT-VOLT", "Requested 35V > 28V", "eps_psu", "Clamp to <= 28V."))
            .ToProblemDetailsResult());
        app.MapGet("/test/recovery", () => BenchResult.Fail(new BenchError(
            "BF-RECOVERY-REQ",
            BenchErrorKind.RecoveryRequired,
            "Resource quarantined pending reconciliation.",
            ResourceId: "smu1",
            CorrelationId: "corr-99",
            Confidence: PhysicalStateConfidence.UnknownRequiresRecovery,
            RequiresRecovery: true,
            Remedy: "Verify 0V and call Reconcile."))
            .ToProblemDetailsResult());
        app.MapGet("/test/missing", () => new BenchError("BF-ROLE-MISSING", BenchErrorKind.ResourceNotFound, "Missing", "dmm9").ToProblemDetails());

        await app.StartAsync();
        try
        {
            var baseUri = new Uri(app.Urls.First());
            using var http = new HttpClient { BaseAddress = baseUri };

            var okResp = await http.GetAsync("/test/ok");
            Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);

            var limitResp = await http.GetAsync("/test/limit");
            Assert.Equal(HttpStatusCode.BadRequest, limitResp.StatusCode);
            using var limitJson = JsonDocument.Parse(await limitResp.Content.ReadAsStringAsync());
            Assert.Equal("BF-HARDLIMIT-VOLT", limitJson.RootElement.GetProperty("code").GetString());
            Assert.Equal("eps_psu", limitJson.RootElement.GetProperty("resourceId").GetString());
            Assert.Equal("Clamp to <= 28V.", limitJson.RootElement.GetProperty("remedy").GetString());
            Assert.Equal("Unchanged", limitJson.RootElement.GetProperty("confidence").GetString());

            var recResp = await http.GetAsync("/test/recovery");
            Assert.Equal(HttpStatusCode.Conflict, recResp.StatusCode);
            using var recJson = JsonDocument.Parse(await recResp.Content.ReadAsStringAsync());
            Assert.True(recJson.RootElement.GetProperty("requiresRecovery").GetBoolean());
            Assert.Equal("corr-99", recJson.RootElement.GetProperty("correlationId").GetString());
            Assert.Equal("UnknownRequiresRecovery", recJson.RootElement.GetProperty("confidence").GetString());

            var missResp = await http.GetAsync("/test/missing");
            Assert.Equal(HttpStatusCode.NotFound, missResp.StatusCode);
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }
}
