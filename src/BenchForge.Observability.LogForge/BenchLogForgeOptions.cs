using System.Net;
using Microsoft.Extensions.Logging;

namespace BenchForge.Observability.LogForge;

/// <summary>
/// Configuration options for attaching a zero-dependency <c>LogForge</c> live telemetry and log sink
/// to a BenchForge <see cref="BenchForge.Client.BenchSession"/>.
/// </summary>
public sealed class BenchLogForgeOptions
{
    /// <summary>Application identifier recorded on every structured LogForge event (defaults to <c>"BenchForge"</c>).</summary>
    public string Application { get; set; } = "BenchForge";

    /// <summary>Optional logical run identifier; when unset, uses a unique identifier scoped to the attached session.</summary>
    public string? RunId { get; set; }

    /// <summary>Maximum in-memory ring-buffer capacity in <see cref="global::LogForge.Core.Storage.LogEventStore"/> (defaults to 50,000 events).</summary>
    public int StoreCapacity { get; set; } = 50_000;

    /// <summary>Optional disk directory for persistent LogForge WAL segments; leave null for in-memory operation.</summary>
    public string? DataDir { get; set; }

    /// <summary>When true, launches an embedded zero-install LogForge Web SPA and query server alongside the test bench.</summary>
    public bool StartEmbeddedViewer { get; set; }

    /// <summary>HTTP port for the embedded LogForge Web SPA when <see cref="StartEmbeddedViewer"/> is true (<c>0</c> selects an ephemeral port).</summary>
    public int EmbeddedWebPort { get; set; }

    /// <summary>Bind address for the embedded LogForge Web server (defaults to <see cref="IPAddress.Loopback"/>).</summary>
    public IPAddress BindAddress { get; set; } = IPAddress.Loopback;

    /// <summary>Bearer token protecting the embedded LogForge Web server; required when binding beyond loopback.</summary>
    public string? WebApiToken { get; set; }

    /// <summary>Enable LogForge secret and PII redaction on stored log properties and messages (defaults to <see langword="true"/>).</summary>
    public bool RedactSecrets { get; set; } = true;

    /// <summary>When true, automatically mirrors <see cref="BenchForge.Flight.FlightRecorder"/> events into the LogForge store (defaults to <see langword="true"/>).</summary>
    public bool MirrorFlightRecorder { get; set; } = true;

    /// <summary>Minimum <see cref="LogLevel"/> captured by <see cref="BenchLogForgeSink.LoggerProvider"/>.</summary>
    public LogLevel MinimumLogLevel { get; set; } = LogLevel.Trace;

    /// <summary>Optional remote LogForge TCP NDJSON collector endpoint (for example, <c>"127.0.0.1:4560"</c>).</summary>
    public string? RemoteTcpEndpoint { get; set; }

    /// <summary>Optional remote LogForge UDP collector endpoint (for example, <c>"127.0.0.1:4561"</c>).</summary>
    public string? RemoteUdpEndpoint { get; set; }

    /// <summary>Optional remote LogForge HTTP ingest endpoint (for example, <c>"http://127.0.0.1:5177"</c>).</summary>
    public string? RemoteHttpEndpoint { get; set; }
}
