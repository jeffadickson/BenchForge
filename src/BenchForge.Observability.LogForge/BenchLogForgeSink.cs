using System.Collections.ObjectModel;
using System.Net;
using System.Net.Sockets;
using System.Text;
using BenchForge.Async;
using BenchForge.Flight;
using BenchForge.Observability;
using BenchForge.Outcomes;
using LogForge.Core.Models;
using LogForge.Core.Protocol;
using LogForge.Core.Query;
using LogForge.Core.Security;
using LogForge.Core.Storage;
using LogForge.Core.Units;
using LogForge.Host;
using LogForge.Host.Logging;
using Microsoft.Extensions.Logging;
using UnitsNet;

namespace BenchForge.Observability.LogForge;

/// <summary>
/// Live, structured <c>LogForge</c> observability sink attached to a BenchForge test session.
/// Mirrors <see cref="FlightRecorder"/> trace events without affecting SHA-256 hash chain determinism,
/// indexes <c>UnitsNet</c> telemetry as unit-queryable <c>SharpUnits</c> properties, exposes an
/// <see cref="ILoggerProvider"/> for <see cref="LoggingScpiSession"/> / host diagnostics, and optionally hosts
/// an embedded LogForge Web SPA.
/// </summary>
public sealed class BenchLogForgeSink : IAsyncDisposable, IDisposable
{
    private readonly string _benchName;
    private readonly LogForgeEmbedded? _embedded;
    private readonly bool _ownsStore;
    private readonly IDisposable? _flightSubscription;
    private readonly LogForgeLoggerProvider _loggerProvider;
    private readonly CancellationTokenSource? _forwardCts;
    private readonly Task? _forwardTask;
    private long _sinkFailures;
    private bool _disposed;

    private BenchLogForgeSink(
        string benchName,
        string runId,
        LogEventStore store,
        bool ownsStore,
        LogForgeEmbedded? embedded,
        BenchLogForgeOptions options,
        FlightRecorder? recorder)
    {
        _benchName = benchName;
        RunId = runId;
        Store = store;
        _ownsStore = ownsStore;
        _embedded = embedded;
        ViewerUrl = embedded?.WebUrl;

        _loggerProvider = new LogForgeLoggerProvider(store, new LogForgeLoggerOptions
        {
            Application = options.Application,
            DefaultRunId = runId,
            MinimumLevel = options.MinimumLogLevel
        });

        if (recorder is not null && options.MirrorFlightRecorder)
            _flightSubscription = recorder.Subscribe(MirrorFlightEvent);

        if (!string.IsNullOrWhiteSpace(options.RemoteTcpEndpoint) ||
            !string.IsNullOrWhiteSpace(options.RemoteUdpEndpoint) ||
            !string.IsNullOrWhiteSpace(options.RemoteHttpEndpoint))
        {
            _forwardCts = new CancellationTokenSource();
            _forwardTask = Task.Run(() => ForwardLoopAsync(options, _forwardCts.Token));
        }
    }

    /// <summary>Backing <see cref="LogEventStore"/> containing mirrored flight events, unit telemetry, and structured logs.</summary>
    public LogEventStore Store { get; }

    /// <summary><see cref="ILoggerProvider"/> writing standard <c>Microsoft.Extensions.Logging</c> events directly into <see cref="Store"/>.</summary>
    public ILoggerProvider LoggerProvider => _loggerProvider;

    /// <summary>Embedded LogForge Web UI URL when <see cref="BenchLogForgeOptions.StartEmbeddedViewer"/> is enabled; otherwise null.</summary>
    public string? ViewerUrl { get; }

    /// <summary>Logical run identifier stamped on structured telemetry and mirrored flight-recorder events.</summary>
    public string RunId { get; }

    /// <summary>Monotonic count of sink/mirroring failures isolated without disturbing instrument or flight-recorder operations.</summary>
    public long SinkFailureCount => Interlocked.Read(ref _sinkFailures);

    internal static BenchLogForgeSink CreateInMemory(
        string benchName,
        FlightRecorder? recorder,
        BenchLogForgeOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(benchName);
        ArgumentNullException.ThrowIfNull(options);
        ValidateOptions(options);

        string runId = string.IsNullOrWhiteSpace(options.RunId) ? $"{benchName}-{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}" : options.RunId;
        var walOpts = string.IsNullOrWhiteSpace(options.DataDir)
            ? null
            : new DiskWalOptions { DataDir = options.DataDir };

        var store = new LogEventStore(options.StoreCapacity, walOpts)
        {
            Redactor = options.RedactSecrets
                ? new RedactionPipeline(new RedactionOptions { Enabled = true, Mode = RedactionMode.Erase })
                : null
        };

        return new BenchLogForgeSink(benchName, runId, store, ownsStore: true, embedded: null, options, recorder);
    }

    internal static async Task<BenchLogForgeSink> CreateAsync(
        string benchName,
        FlightRecorder? recorder,
        BenchLogForgeOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(benchName);
        ArgumentNullException.ThrowIfNull(options);
        ValidateOptions(options);

        if (!options.StartEmbeddedViewer)
            return CreateInMemory(benchName, recorder, options);

        string runId = string.IsNullOrWhiteSpace(options.RunId) ? $"{benchName}-{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}" : options.RunId;
        var embedded = await LogForgeEmbedded.StartAsync(cfg =>
        {
            cfg.StoreCapacity = options.StoreCapacity;
            cfg.DataDir = options.DataDir;
            cfg.WebPort = options.EmbeddedWebPort;
            cfg.BindAddress = options.BindAddress;
            cfg.WebOptions.ApiToken = options.WebApiToken;
            cfg.TcpPort = null;
            cfg.UdpPort = null;
            cfg.AttachStaticLogger = false;
            cfg.RedactionOptions.Enabled = options.RedactSecrets;
            cfg.RedactionOptions.Mode = RedactionMode.Erase;
        }, cancellationToken).ConfigureAwait(false);

        return new BenchLogForgeSink(benchName, runId, embedded.Store, ownsStore: false, embedded, options, recorder);
    }

    /// <summary>Create an <see cref="ILogger{TCategoryName}"/> backed directly by this LogForge store.</summary>
    /// <typeparam name="TCategory">Logger category type.</typeparam>
    /// <returns>Configured <see cref="ILogger{TCategory}"/>.</returns>
    public ILogger<TCategory> CreateLogger<TCategory>() =>
        new TypedLoggerAdapter<TCategory>(_loggerProvider.CreateLogger(typeof(TCategory).FullName ?? typeof(TCategory).Name));

    /// <summary>
    /// Wrap a synchronous <see cref="IScpiSession"/> with <see cref="LoggingScpiSession"/> writing structured events
    /// 7600/7601/7602 into this LogForge sink.
    /// </summary>
    /// <param name="inner">Caller-owned SCPI session.</param>
    /// <param name="options">Explicit SCPI payload logging and redaction options.</param>
    /// <returns>Decorated <see cref="LoggingScpiSession"/> forwarding diagnostics into LogForge.</returns>
    public LoggingScpiSession CreateScpiSession(IScpiSession inner, ScpiLoggingOptions options)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(options);
        return new LoggingScpiSession(inner, CreateLogger<LoggingScpiSession>(), options);
    }

    /// <summary>Log a voltage measurement with SI <c>SharpUnits</c> metadata into LogForge.</summary>
    /// <param name="role">Instrument role identifier.</param>
    /// <param name="propertyName">Structured field name (for example, <c>BusVoltage</c>).</param>
    /// <param name="value">Measured <see cref="ElectricPotential"/>.</param>
    /// <param name="message">Optional event message.</param>
    /// <param name="stage">Optional test stage label.</param>
    /// <param name="level">Severity level.</param>
    /// <returns>Appended <see cref="LogEvent"/>.</returns>
    public LogEvent LogMeasurement(string role, string propertyName, ElectricPotential value, string? message = null, string? stage = null, LogSeverity level = LogSeverity.Info) =>
        AppendQuantityInternal(role, propertyName, BenchQuantityLogBridge.ToUnitQuantity(value), message ?? $"{propertyName}={value.Volts:G6} V", stage, level);

    /// <summary>Log a current measurement with SI <c>SharpUnits</c> metadata into LogForge.</summary>
    /// <param name="role">Instrument role identifier.</param>
    /// <param name="propertyName">Structured field name (for example, <c>RailCurrent</c>).</param>
    /// <param name="value">Measured <see cref="ElectricCurrent"/>.</param>
    /// <param name="message">Optional event message.</param>
    /// <param name="stage">Optional test stage label.</param>
    /// <param name="level">Severity level.</param>
    /// <returns>Appended <see cref="LogEvent"/>.</returns>
    public LogEvent LogMeasurement(string role, string propertyName, ElectricCurrent value, string? message = null, string? stage = null, LogSeverity level = LogSeverity.Info) =>
        AppendQuantityInternal(role, propertyName, BenchQuantityLogBridge.ToUnitQuantity(value), message ?? $"{propertyName}={value.Amperes:G6} A", stage, level);

    /// <summary>Log a resistance measurement with SI <c>SharpUnits</c> metadata into LogForge.</summary>
    /// <param name="role">Instrument role identifier.</param>
    /// <param name="propertyName">Structured field name.</param>
    /// <param name="value">Measured <see cref="ElectricResistance"/>.</param>
    /// <param name="message">Optional event message.</param>
    /// <param name="stage">Optional test stage label.</param>
    /// <param name="level">Severity level.</param>
    /// <returns>Appended <see cref="LogEvent"/>.</returns>
    public LogEvent LogMeasurement(string role, string propertyName, ElectricResistance value, string? message = null, string? stage = null, LogSeverity level = LogSeverity.Info) =>
        AppendQuantityInternal(role, propertyName, BenchQuantityLogBridge.ToUnitQuantity(value), message ?? $"{propertyName}={value.Ohms:G6} Ohm", stage, level);

    /// <summary>Log a power measurement with SI <c>SharpUnits</c> metadata into LogForge.</summary>
    /// <param name="role">Instrument role identifier.</param>
    /// <param name="propertyName">Structured field name.</param>
    /// <param name="value">Measured <see cref="Power"/>.</param>
    /// <param name="message">Optional event message.</param>
    /// <param name="stage">Optional test stage label.</param>
    /// <param name="level">Severity level.</param>
    /// <returns>Appended <see cref="LogEvent"/>.</returns>
    public LogEvent LogMeasurement(string role, string propertyName, Power value, string? message = null, string? stage = null, LogSeverity level = LogSeverity.Info) =>
        AppendQuantityInternal(role, propertyName, BenchQuantityLogBridge.ToUnitQuantity(value), message ?? $"{propertyName}={value.Watts:G6} W", stage, level);

    /// <summary>Log a frequency measurement with SI <c>SharpUnits</c> metadata into LogForge.</summary>
    /// <param name="role">Instrument role identifier.</param>
    /// <param name="propertyName">Structured field name.</param>
    /// <param name="value">Measured <see cref="Frequency"/>.</param>
    /// <param name="message">Optional event message.</param>
    /// <param name="stage">Optional test stage label.</param>
    /// <param name="level">Severity level.</param>
    /// <returns>Appended <see cref="LogEvent"/>.</returns>
    public LogEvent LogMeasurement(string role, string propertyName, Frequency value, string? message = null, string? stage = null, LogSeverity level = LogSeverity.Info) =>
        AppendQuantityInternal(role, propertyName, BenchQuantityLogBridge.ToUnitQuantity(value), message ?? $"{propertyName}={value.Hertz:G6} Hz", stage, level);

    /// <summary>Log a temperature measurement in SI Kelvins with <c>degC</c> display unit into LogForge.</summary>
    /// <param name="role">Instrument role identifier.</param>
    /// <param name="propertyName">Structured field name (for example, <c>ChamberTemp</c>).</param>
    /// <param name="value">Measured <see cref="Temperature"/>.</param>
    /// <param name="message">Optional event message.</param>
    /// <param name="stage">Optional test stage label.</param>
    /// <param name="level">Severity level.</param>
    /// <returns>Appended <see cref="LogEvent"/>.</returns>
    public LogEvent LogMeasurement(string role, string propertyName, Temperature value, string? message = null, string? stage = null, LogSeverity level = LogSeverity.Info) =>
        AppendQuantityInternal(role, propertyName, BenchQuantityLogBridge.ToUnitQuantity(value), message ?? $"{propertyName}={value.DegreesCelsius:G6} degC", stage, level);

    /// <summary>Log a capacitance measurement with SI <c>SharpUnits</c> metadata into LogForge.</summary>
    /// <param name="role">Instrument role identifier.</param>
    /// <param name="propertyName">Structured field name.</param>
    /// <param name="value">Measured <see cref="ElectricCapacitance"/>.</param>
    /// <param name="message">Optional event message.</param>
    /// <param name="stage">Optional test stage label.</param>
    /// <param name="level">Severity level.</param>
    /// <returns>Appended <see cref="LogEvent"/>.</returns>
    public LogEvent LogMeasurement(string role, string propertyName, ElectricCapacitance value, string? message = null, string? stage = null, LogSeverity level = LogSeverity.Info) =>
        AppendQuantityInternal(role, propertyName, BenchQuantityLogBridge.ToUnitQuantity(value), message ?? $"{propertyName}={value.Farads:G6} F", stage, level);

    /// <summary>Log a duration measurement with SI <c>SharpUnits</c> metadata into LogForge.</summary>
    /// <param name="role">Instrument role identifier.</param>
    /// <param name="propertyName">Structured field name.</param>
    /// <param name="value">Measured <see cref="Duration"/>.</param>
    /// <param name="message">Optional event message.</param>
    /// <param name="stage">Optional test stage label.</param>
    /// <param name="level">Severity level.</param>
    /// <returns>Appended <see cref="LogEvent"/>.</returns>
    public LogEvent LogMeasurement(string role, string propertyName, Duration value, string? message = null, string? stage = null, LogSeverity level = LogSeverity.Info) =>
        AppendQuantityInternal(role, propertyName, BenchQuantityLogBridge.ToUnitQuantity(value), message ?? $"{propertyName}={value.Seconds:G6} s", stage, level);

    /// <summary>Record a structured <see cref="BenchError"/> into LogForge preserving error code, confidence, and recovery state.</summary>
    /// <param name="role">Target instrument role or subsystem.</param>
    /// <param name="operation">Logical operation that failed.</param>
    /// <param name="error">Structured <see cref="BenchError"/>.</param>
    /// <param name="stage">Optional test stage label.</param>
    /// <returns>Appended <see cref="LogEvent"/>.</returns>
    public LogEvent LogBenchError(string role, string operation, BenchError error, string? stage = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        ArgumentNullException.ThrowIfNull(error);

        var props = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            ["BenchName"] = _benchName,
            ["Role"] = role,
            ["Operation"] = operation,
            ["ErrorCode"] = error.Code,
            ["ErrorKind"] = error.Kind.ToString(),
            ["Confidence"] = error.Confidence.ToString(),
            ["IsRetryable"] = error.IsRetryable,
            ["RequiresRecovery"] = error.RequiresRecovery
        };
        if (!string.IsNullOrWhiteSpace(error.ResourceId))
            props["ResourceId"] = error.ResourceId;
        if (!string.IsNullOrWhiteSpace(error.CorrelationId))
            props["CorrelationId"] = error.CorrelationId;
        if (!string.IsNullOrWhiteSpace(error.Remedy))
            props["Remedy"] = error.Remedy;

        var evt = LogEventSerializer.NormalizeWithPromotedFields(new LogEvent
        {
            TimestampUtc = DateTimeOffset.UtcNow,
            Level = error.RequiresRecovery ? LogSeverity.Fatal : LogSeverity.Error,
            Logger = $"BenchForge.{role}",
            Message = $"[{error.Code}] ({error.Kind}) {error.Message}",
            RunId = RunId,
            Application = "BenchForge",
            Stage = stage ?? operation,
            ProcessId = Environment.ProcessId,
            ThreadId = Environment.CurrentManagedThreadId,
            Properties = new ReadOnlyDictionary<string, object?>(props)
        });
        return Store.Append(evt);
    }

    /// <summary>Log either a success summary or failure <see cref="BenchError"/> from a <see cref="BenchResult"/> without altering its outcome.</summary>
    /// <param name="role">Target instrument role.</param>
    /// <param name="operation">Logical operation name.</param>
    /// <param name="result">Railroad outcome to record.</param>
    /// <param name="stage">Optional test stage label.</param>
    /// <returns>The original <paramref name="result"/> unchanged.</returns>
    public BenchResult LogOutcome(string role, string operation, BenchResult result, string? stage = null)
    {
        if (result.TryGetValue(out _, out var err))
        {
            try { _ = AppendSimple(role, operation, $"{operation} succeeded", stage, LogSeverity.Info); }
            catch { Interlocked.Increment(ref _sinkFailures); }
            return result;
        }

        try { _ = LogBenchError(role, operation, err, stage); }
        catch { Interlocked.Increment(ref _sinkFailures); }
        return result;
    }

    /// <summary>Log either a success summary or failure <see cref="BenchError"/> from a <see cref="BenchResult{T}"/> without altering its outcome.</summary>
    /// <typeparam name="T">Payload type.</typeparam>
    /// <param name="role">Target instrument role.</param>
    /// <param name="operation">Logical operation name.</param>
    /// <param name="result">Railroad outcome to record.</param>
    /// <param name="stage">Optional test stage label.</param>
    /// <returns>The original <paramref name="result"/> unchanged.</returns>
    public BenchResult<T> LogOutcome<T>(string role, string operation, BenchResult<T> result, string? stage = null)
    {
        if (result.TryGetValue(out var value, out var err))
        {
            try { _ = AppendSimple(role, operation, $"{operation} succeeded: {value}", stage, LogSeverity.Info); }
            catch { Interlocked.Increment(ref _sinkFailures); }
            return result;
        }

        try { _ = LogBenchError(role, operation, err, stage); }
        catch { Interlocked.Increment(ref _sinkFailures); }
        return result;
    }

    /// <summary>Run a LogForge structured and unit-aware query against captured events.</summary>
    /// <param name="searchQuery">Query string (for example, <c>"BusVoltage&gt;27500mV ChamberTemp&gt;70degC"</c> or <c>"kind:si.voltage"</c>).</param>
    /// <param name="minLevel">Optional minimum severity filter.</param>
    /// <returns>Matching <see cref="LogEvent"/> snapshot list.</returns>
    public IReadOnlyList<LogEvent> Query(string searchQuery, LogSeverity? minLevel = null)
    {
        var filter = new LogFilter { SearchQuery = searchQuery };
        if (minLevel.HasValue)
        {
            filter.Levels = new HashSet<LogSeverity>(
                Enum.GetValues<LogSeverity>().Where(l => l >= minLevel.Value));
        }
        return LogQueryEvaluator.Filter(Store.GetSnapshot(), filter);
    }

    private LogEvent AppendSimple(string role, string operation, string message, string? stage, LogSeverity level)
    {
        var props = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            ["BenchName"] = _benchName,
            ["Role"] = role,
            ["Operation"] = operation
        };
        var evt = LogEventSerializer.NormalizeWithPromotedFields(new LogEvent
        {
            TimestampUtc = DateTimeOffset.UtcNow,
            Level = level,
            Logger = $"BenchForge.{role}",
            Message = message,
            RunId = RunId,
            Application = "BenchForge",
            Stage = stage ?? operation,
            ProcessId = Environment.ProcessId,
            ThreadId = Environment.CurrentManagedThreadId,
            Properties = new ReadOnlyDictionary<string, object?>(props)
        });
        return Store.Append(evt);
    }

    private LogEvent AppendQuantityInternal(
        string role,
        string propertyName,
        UnitQuantity quantity,
        string message,
        string? stage,
        LogSeverity level)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);

        var props = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            ["BenchName"] = _benchName,
            ["Role"] = role,
            [propertyName] = quantity
        };

        var evt = LogEventSerializer.NormalizeWithPromotedFields(new LogEvent
        {
            TimestampUtc = DateTimeOffset.UtcNow,
            Level = level,
            Logger = $"BenchForge.{role}",
            Message = message,
            RunId = RunId,
            Application = "BenchForge",
            Stage = stage,
            ProcessId = Environment.ProcessId,
            ThreadId = Environment.CurrentManagedThreadId,
            Properties = new ReadOnlyDictionary<string, object?>(props)
        });
        return Store.Append(evt);
    }

    private void MirrorFlightEvent(FlightTraceEvent ev)
    {
        try
        {
            var level = ev.Outcome switch
            {
                "Fault" or "Denied" => LogSeverity.Error,
                "TimeAdvance" => LogSeverity.Debug,
                _ => LogSeverity.Info
            };

            var props = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
            {
                ["BenchName"] = _benchName,
                ["Role"] = ev.Role,
                ["Operation"] = ev.Operation,
                ["Outcome"] = ev.Outcome,
                ["Sequence"] = ev.Sequence,
                ["SimulationElapsedMs"] = ev.SimulationElapsed.TotalMilliseconds,
                ["EntrySha256"] = ev.EntrySha256
            };
            if (!string.IsNullOrWhiteSpace(ev.ErrorCode))
                props["ErrorCode"] = ev.ErrorCode;

            var logEvt = LogEventSerializer.NormalizeWithPromotedFields(new LogEvent
            {
                TimestampUtc = ev.WallUtc,
                Level = level,
                Logger = $"BenchForge.Flight.{ev.Role}",
                Message = ev.Summary ?? $"{ev.Role}.{ev.Operation}: {ev.Outcome}",
                RunId = RunId,
                Application = "BenchForge",
                Stage = ev.Operation,
                ElapsedMs = ev.SimulationElapsed.TotalMilliseconds,
                ProcessId = Environment.ProcessId,
                ThreadId = Environment.CurrentManagedThreadId,
                Properties = new ReadOnlyDictionary<string, object?>(props)
            });

            _ = Store.Append(logEvt);
        }
        catch
        {
            Interlocked.Increment(ref _sinkFailures);
        }
    }

    private async Task ForwardLoopAsync(BenchLogForgeOptions options, CancellationToken ct)
    {
        using var http = !string.IsNullOrWhiteSpace(options.RemoteHttpEndpoint)
            ? new HttpClient { Timeout = TimeSpan.FromSeconds(5) }
            : null;
        string? udpHost = null;
        int udpPort = 0;
        if (!string.IsNullOrWhiteSpace(options.RemoteUdpEndpoint) && TryParseHostPort(options.RemoteUdpEndpoint, out var parsedUHost, out var parsedUPort))
        {
            udpHost = parsedUHost;
            udpPort = parsedUPort;
        }
        using var udp = udpHost is not null ? new UdpClient() : null;

        string? tcpHost = null;
        int tcpPort = 0;
        if (!string.IsNullOrWhiteSpace(options.RemoteTcpEndpoint) && TryParseHostPort(options.RemoteTcpEndpoint, out var parsedTHost, out var parsedTPort))
        {
            tcpHost = parsedTHost;
            tcpPort = parsedTPort;
        }

        try
        {
            await foreach (var evt in Store.Subscribe(4096, ct).ConfigureAwait(false))
            {
                string line = LogEventSerializer.SerializeNdjsonLine(evt) + "\n";
                byte[] utf8 = Encoding.UTF8.GetBytes(line);

                if (tcpHost is not null)
                {
                    try
                    {
                        using var tcp = new TcpClient();
                        await tcp.ConnectAsync(tcpHost, tcpPort, ct).ConfigureAwait(false);
                        await using var ns = tcp.GetStream();
                        await ns.WriteAsync(utf8, ct).ConfigureAwait(false);
                    }
                    catch (Exception) when (!ct.IsCancellationRequested)
                    {
                        Interlocked.Increment(ref _sinkFailures);
                    }
                }

                if (udp is not null && udpHost is not null)
                {
                    try
                    {
                        await udp.SendAsync(utf8, utf8.Length, udpHost, udpPort).ConfigureAwait(false);
                    }
                    catch (Exception) when (!ct.IsCancellationRequested)
                    {
                        Interlocked.Increment(ref _sinkFailures);
                    }
                }

                if (http is not null && !string.IsNullOrWhiteSpace(options.RemoteHttpEndpoint))
                {
                    try
                    {
                        string uri = options.RemoteHttpEndpoint.TrimEnd('/') + "/api/ingest";
                        using var content = new ByteArrayContent(utf8);
                        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/x-ndjson");
                        using var resp = await http.PostAsync(uri, content, ct).ConfigureAwait(false);
                        if (!resp.IsSuccessStatusCode)
                            Interlocked.Increment(ref _sinkFailures);
                    }
                    catch (Exception) when (!ct.IsCancellationRequested)
                    {
                        Interlocked.Increment(ref _sinkFailures);
                    }
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    private static bool TryParseHostPort(string endpoint, out string host, out int port)
    {
        host = string.Empty;
        port = 0;
        int idx = endpoint.LastIndexOf(':');
        if (idx <= 0 || idx >= endpoint.Length - 1) return false;
        host = endpoint[..idx].Trim();
        return host.Length > 0 && int.TryParse(endpoint[(idx + 1)..], out port) && port is > 0 and <= 65535;
    }

    private static void ValidateOptions(BenchLogForgeOptions options)
    {
        if (options.StoreCapacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(options), options.StoreCapacity, "StoreCapacity must be positive.");
        if (options.StartEmbeddedViewer && !IPAddress.IsLoopback(options.BindAddress) && string.IsNullOrWhiteSpace(options.WebApiToken))
        {
            throw new InvalidOperationException(
                "Binding the embedded LogForge viewer beyond loopback requires a non-empty BenchLogForgeOptions.WebApiToken (fail-closed policy).");
        }
    }

    /// <summary>Unsubscribe flight-recorder mirroring and dispose owned LogForge store or embedded host.</summary>
    /// <returns>Async completion of shutdown.</returns>
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        _flightSubscription?.Dispose();
        if (_forwardCts is not null)
        {
            await _forwardCts.CancelAsync().ConfigureAwait(false);
            if (_forwardTask is not null)
            {
                try { await _forwardTask.ConfigureAwait(false); } catch { }
            }
            _forwardCts.Dispose();
        }
        _loggerProvider.Dispose();
        if (_embedded is not null)
            await _embedded.DisposeAsync().ConfigureAwait(false);
        else if (_ownsStore)
            Store.Dispose();
    }

    /// <summary>Synchronously dispose the attached LogForge observability sink.</summary>
    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    private sealed class TypedLoggerAdapter<T>(ILogger inner) : ILogger<T>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => inner.BeginScope(state);
        public bool IsEnabled(LogLevel logLevel) => inner.IsEnabled(logLevel);
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            inner.Log(logLevel, eventId, state, exception, formatter);
    }
}
