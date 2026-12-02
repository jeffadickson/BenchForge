using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BenchForge.Cameo;
using BenchForge.Client;
using BenchForge.UI;
using Xunit;

namespace BenchForge.UI.Tests;

/// <summary>
/// End-to-end verification of headless <see cref="BenchFrontPanelController"/> ViewModels, unbypassable hard-limit
/// enforcement through UI controls, E-STOP safe-all, simulation time stepping, and the embedded live
/// <see cref="BenchFrontPanelServer"/> HTML, JSON, SSE, and bearer-auth endpoints.
/// </summary>
public sealed class FrontPanelServerTests
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Verify headless BenchFrontPanelController drives Cameo-scripted mocks, enforces hard limits, and executes E-STOP.</summary>
    /// <returns>Completion of headless controller assertions.</returns>
    [Fact]
    public async Task HeadlessFrontPanelControllerDrivesCameoBenchAndEnforcesHardLimits()
    {
        var benchRes = CameoScriptBenchLoader.BuildDefaultCameoBench("ui-headless-test");
        Assert.True(benchRes.IsSuccess, benchRes.IsFailure ? benchRes.Error.Message : null);
        await using var bench = benchRes.Value;

        var controller = new BenchFrontPanelController(bench);
        var snap0 = await controller.CaptureSnapshotAsync();
        Assert.Equal("ui-headless-test", snap0.BenchName);
        Assert.Equal(17, snap0.Panels.Count);
        Assert.False(snap0.AnyOutputEnergized);

        // Energize PSU within Cameo hard limits (28 V, 4 A <= 32 V, 5 A, 150 W)
        var onResp = await controller.ExecuteCommandAsync(new PanelCommandRequest("psu_set", Role: "psu", VoltageV: 28.0, CurrentA: 4.0, Enabled: true));
        Assert.True(onResp.Succeeded, onResp.Message);
        Assert.True(onResp.Snapshot.AnyOutputEnergized);

        // Attempt to exceed Cameo hard limit (35 V > 32 V) -> blocked fail-closed with BF-HARDLIMIT-VOLT!
        var blockResp = await controller.ExecuteCommandAsync(new PanelCommandRequest("psu_set", Role: "psu", VoltageV: 35.0));
        Assert.False(blockResp.Succeeded);
        Assert.Equal("BF-HARDLIMIT-VOLT", blockResp.ErrorCode);
        Assert.Contains(blockResp.Snapshot.RecentActivity, a => !a.Succeeded && a.ErrorCode == "BF-HARDLIMIT-VOLT");

        // Switch toggle + DIO write + Thermal setpoint + Simulation time advance (60 s trips 30 s watchdog)
        Assert.True((await controller.ExecuteCommandAsync(new PanelCommandRequest("switch_toggle", Role: "switch", FromTerminal: "BUS_A", ToTerminal: "UUT_V", Enabled: true))).Succeeded);
        Assert.True((await controller.ExecuteCommandAsync(new PanelCommandRequest("dio_write", Role: "dio", PinName: "ARM_CMD", Enabled: true))).Succeeded);
        Assert.True((await controller.ExecuteCommandAsync(new PanelCommandRequest("thermal_set", Role: "thermal", TemperatureC: 80.0))).Succeeded);
        var adv = await controller.ExecuteCommandAsync(new PanelCommandRequest("sim_advance", Seconds: 60.0));
        Assert.True(adv.Succeeded);
        Assert.True(adv.Snapshot.AnyInterlockTripped);

        // Reset interlock & execute E-STOP
        Assert.True((await controller.ExecuteCommandAsync(new PanelCommandRequest("interlock_reset", Role: "interlock", Note: "Verified safe"))).Succeeded);
        var estop = await controller.ExecuteCommandAsync(new PanelCommandRequest("estop"));
        Assert.True(estop.Succeeded);
        Assert.False(estop.Snapshot.AnyOutputEnergized);
    }

    /// <summary>Verify embedded BenchFrontPanelServer serves HTML5 UI, JSON snapshot, hard-limited command POST, SSE stream, and bearer auth.</summary>
    /// <returns>Completion of live embedded front-panel HTTP/SSE assertions.</returns>
    [Fact]
    public async Task EmbeddedWebFrontPanelServerServesHtmlSnapshotCommandsSseAndAuth()
    {
        var benchRes = CameoScriptBenchLoader.BuildDefaultCameoBench("ui-live-web");
        Assert.True(benchRes.IsSuccess, benchRes.IsFailure ? benchRes.Error.Message : null);
        await using var bench = benchRes.Value;

        // Fail-closed check: binding non-loopback without a bearer token is rejected
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            BenchFrontPanelServer.StartAsync(bench, new BenchFrontPanelOptions(Host: "0.0.0.0", Port: 0, BearerToken: null)));

        await using var ui = await bench.StartFrontPanelAsync(port: 0, bearerToken: "lab-secret-token");
        using var http = new HttpClient { BaseAddress = ui.BaseUri };

        // 1. Standalone zero-CDN HTML front panel loads cleanly
        string html = await http.GetStringAsync("/");
        Assert.Contains("BENCHFORGE", html);
        Assert.Contains("E-STOP / SAFE ALL", html);
        Assert.Contains("/api/frontpanel/events", html);

        // 2. Unauthenticated API request rejected with 401
        var unauth = await http.GetAsync("/api/frontpanel/snapshot");
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        // 3. Authenticated snapshot returns all 17 roles
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "lab-secret-token");
        var snap = await http.GetFromJsonAsync<BenchFrontPanelSnapshot>("/api/frontpanel/snapshot", JsonOptions);
        Assert.NotNull(snap);
        Assert.Equal("ui-live-web", snap.BenchName);
        Assert.Equal(17, snap.Panels.Count);

        // 4. Hard-limit violation over HTTP returns 409 Conflict with structured railroad error
        var badPost = await http.PostAsJsonAsync("/api/frontpanel/command", new PanelCommandRequest("psu_set", Role: "psu", VoltageV: 50.0));
        Assert.Equal(HttpStatusCode.Conflict, badPost.StatusCode);
        var badPayload = await badPost.Content.ReadFromJsonAsync<PanelCommandResponse>(JsonOptions);
        Assert.NotNull(badPayload);
        Assert.False(badPayload.Succeeded);
        Assert.Equal("BF-HARDLIMIT-VOLT", badPayload.ErrorCode);

        // 5. SSE stream yields live JSON data frame
        using var sseCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var sseResp = await http.GetAsync("/api/frontpanel/events", HttpCompletionOption.ResponseHeadersRead, sseCts.Token);
        Assert.Equal(HttpStatusCode.OK, sseResp.StatusCode);
        using var reader = new StreamReader(await sseResp.Content.ReadAsStreamAsync(sseCts.Token));
        string? line = await reader.ReadLineAsync(sseCts.Token);
        Assert.NotNull(line);
        Assert.StartsWith("data: {", line);
    }
}
