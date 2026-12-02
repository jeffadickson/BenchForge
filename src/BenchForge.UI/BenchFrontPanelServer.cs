using System.Net;
using System.Text;
using System.Text.Json;
using BenchForge.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BenchForge.UI;

/// <summary>Startup configuration for the embedded zero-install <see cref="BenchFrontPanelServer"/>.</summary>
/// <param name="Host">Bind address (defaults to <c>127.0.0.1</c> loopback for safe local lab use).</param>
/// <param name="Port">TCP port (<c>0</c> selects an available ephemeral port automatically).</param>
/// <param name="StreamInterval">Push interval for the SSE telemetry stream (defaults to 500 ms).</param>
/// <param name="BearerToken">Optional shared secret required via <c>Authorization: Bearer ...</c> when exposing on a private lab LAN.</param>
public sealed record BenchFrontPanelOptions(
    string Host = "127.0.0.1",
    int Port = 0,
    TimeSpan? StreamInterval = null,
    string? BearerToken = null);

/// <summary>
/// Embedded zero-install Kestrel live front-panel web server exposing reusable aerospace instrument Web Components,
/// a JSON snapshot endpoint (<c>/api/frontpanel/snapshot</c>), an SSE telemetry stream (<c>/api/frontpanel/events</c>),
/// and a hard-limited operator command endpoint (<c>/api/frontpanel/command</c>).
/// </summary>
public sealed class BenchFrontPanelServer : IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly WebApplication _app;

    private BenchFrontPanelServer(WebApplication app, BenchFrontPanelController controller, Uri baseUri)
    {
        _app = app;
        Controller = controller;
        BaseUri = baseUri;
    }

    /// <summary>Headless C# front-panel controller backing this live server.</summary>
    public BenchFrontPanelController Controller { get; }

    /// <summary>Live listening HTTP URI (for example, <c>http://127.0.0.1:5055/</c>).</summary>
    public Uri BaseUri { get; }

    /// <summary>Start an embedded live front-panel server bound to <paramref name="session"/>.</summary>
    /// <param name="session">Active physical, simulated, or Cameo-scripted bench session.</param>
    /// <param name="options">Optional bind address, port, SSE interval, and private-LAN bearer token.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Running <see cref="BenchFrontPanelServer"/> ready for browser or HTTP client access.</returns>
    public static async Task<BenchFrontPanelServer> StartAsync(
        BenchSession session,
        BenchFrontPanelOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        var opts = options ?? new BenchFrontPanelOptions();
        var controller = new BenchFrontPanelController(session);
        TimeSpan interval = opts.StreamInterval is { } t && t >= TimeSpan.FromMilliseconds(50)
            ? t
            : TimeSpan.FromMilliseconds(500);

        if (!IPAddress.TryParse(opts.Host, out var bindIp))
            bindIp = IPAddress.Loopback;

        // Fail closed: binding to a non-loopback lab network interface requires an explicit bearer token.
        if (!IPAddress.IsLoopback(bindIp) && string.IsNullOrWhiteSpace(opts.BearerToken))
        {
            throw new InvalidOperationException(
                $"Binding BenchFrontPanelServer to non-loopback address '{opts.Host}' requires a non-empty BearerToken.");
        }

        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k => k.Listen(bindIp, opts.Port));

        var app = builder.Build();
        MapFrontPanelEndpoints(app, controller, interval, opts.BearerToken);

        await app.StartAsync(cancellationToken).ConfigureAwait(false);
        var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses;
        string rawUri = addresses?.FirstOrDefault() ?? $"http://{bindIp}:{opts.Port}";
        return new BenchFrontPanelServer(app, controller, new Uri(rawUri.TrimEnd('/') + "/"));
    }

    /// <summary>Map the BenchForge live front-panel HTML, snapshot, SSE, and command routes onto any ASP.NET Core <see cref="WebApplication"/>.</summary>
    /// <param name="app">Target ASP.NET Core web application.</param>
    /// <param name="controller">Headless front-panel controller bound to a <see cref="BenchSession"/>.</param>
    /// <param name="streamInterval">SSE telemetry push interval.</param>
    /// <param name="bearerToken">Optional bearer token required on API routes.</param>
    /// <param name="routePrefix">Optional URL prefix (defaults to root <c>""</c>).</param>
    public static void MapFrontPanelEndpoints(
        WebApplication app,
        BenchFrontPanelController controller,
        TimeSpan? streamInterval = null,
        string? bearerToken = null,
        string routePrefix = "")
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(controller);
        string prefix = string.IsNullOrWhiteSpace(routePrefix) ? string.Empty : "/" + routePrefix.Trim('/');
        TimeSpan interval = streamInterval is { } t && t >= TimeSpan.FromMilliseconds(50) ? t : TimeSpan.FromMilliseconds(500);

        app.MapGet(prefix + "/", () => Results.Content(FrontPanelWebAssets.IndexHtml, "text/html; charset=utf-8"));

        app.MapGet(prefix + "/api/frontpanel/snapshot", async (HttpContext ctx, CancellationToken ct) =>
        {
            if (!IsAuthorized(ctx, bearerToken)) return Results.Unauthorized();
            var snap = await controller.CaptureSnapshotAsync(ct).ConfigureAwait(false);
            return Results.Json(snap, JsonOptions);
        });

        app.MapPost(prefix + "/api/frontpanel/command", async (HttpContext ctx, CancellationToken ct) =>
        {
            if (!IsAuthorized(ctx, bearerToken)) return Results.Unauthorized();
            PanelCommandRequest? req;
            try
            {
                req = await JsonSerializer.DeserializeAsync<PanelCommandRequest>(ctx.Request.Body, JsonOptions, ct).ConfigureAwait(false);
            }
            catch (JsonException ex)
            {
                return Results.BadRequest(new { succeeded = false, errorCode = "BF-UI-JSON", message = ex.Message });
            }

            if (req is null || string.IsNullOrWhiteSpace(req.Action))
                return Results.BadRequest(new { succeeded = false, errorCode = "BF-UI-ARG", message = "Missing required 'action' field." });

            var resp = await controller.ExecuteCommandAsync(req, ct).ConfigureAwait(false);
            return Results.Json(resp, JsonOptions, statusCode: resp.Succeeded ? 200 : 409);
        });

        app.MapGet(prefix + "/api/frontpanel/events", async (HttpContext ctx, CancellationToken ct) =>
        {
            if (!IsAuthorized(ctx, bearerToken))
            {
                ctx.Response.StatusCode = 401;
                return;
            }
            ctx.Response.Headers.ContentType = "text/event-stream; charset=utf-8";
            ctx.Response.Headers.CacheControl = "no-cache";
            ctx.Response.Headers.Connection = "keep-alive";

            while (!ct.IsCancellationRequested)
            {
                var snap = await controller.CaptureSnapshotAsync(ct).ConfigureAwait(false);
                string payload = JsonSerializer.Serialize(snap, JsonOptions);
                await ctx.Response.WriteAsync($"data: {payload}\n\n", Encoding.UTF8, ct).ConfigureAwait(false);
                await ctx.Response.Body.FlushAsync(ct).ConfigureAwait(false);
                try { await Task.Delay(interval, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
            }
        });
    }

    private static bool IsAuthorized(HttpContext ctx, string? bearerToken)
    {
        if (string.IsNullOrWhiteSpace(bearerToken)) return true;
        string auth = ctx.Request.Headers.Authorization.ToString();
        if (!auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return false;
        string supplied = auth["Bearer ".Length..].Trim();
        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(supplied),
            Encoding.UTF8.GetBytes(bearerToken));
    }

    /// <summary>Stop the embedded Kestrel server and release its bound port.</summary>
    /// <returns>Completion of graceful server shutdown.</returns>
    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync().ConfigureAwait(false);
        await _app.DisposeAsync().ConfigureAwait(false);
    }
}

/// <summary>Fluent extension launching a live zero-install Web Front Panel directly from any <see cref="BenchSession"/>.</summary>
public static class BenchFrontPanelSessionExtensions
{
    /// <summary>Launch an embedded live Web Front Panel server for this <see cref="BenchSession"/>.</summary>
    /// <param name="session">Active bench session (physical, simulated, or Cameo-scripted).</param>
    /// <param name="port">TCP port (<c>0</c> selects an available local port automatically).</param>
    /// <param name="host">Bind IP address (defaults to <c>127.0.0.1</c>).</param>
    /// <param name="bearerToken">Optional bearer token (required when binding non-loopback).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Running <see cref="BenchFrontPanelServer"/> instance.</returns>
    public static Task<BenchFrontPanelServer> StartFrontPanelAsync(
        this BenchSession session,
        int port = 0,
        string host = "127.0.0.1",
        string? bearerToken = null,
        CancellationToken cancellationToken = default) =>
        BenchFrontPanelServer.StartAsync(session, new BenchFrontPanelOptions(host, port, null, bearerToken), cancellationToken);
}
