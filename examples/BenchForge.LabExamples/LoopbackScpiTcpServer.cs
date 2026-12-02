using System.Net;
using System.Net.Sockets;
using System.Text;
using BenchForge.Async;

namespace BenchForge.LabExamples;

/// <summary>
/// Lightweight loopback SCPI-over-TCP wire responder backed by any <see cref="IAsyncScpiSession"/>.
/// Enables exercising BenchForge's real <see cref="BenchForge.Transports.ScpiTcpSession"/> raw-TCP socket transport,
/// generated SCPI drivers, and pre-dispatch hard-limit guards identically to a physical Ethernet/LXI bench instrument.
/// </summary>
public sealed class LoopbackScpiTcpServer : IAsyncDisposable
{
    private readonly IAsyncScpiSession _handler;
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _acceptLoop;

    private LoopbackScpiTcpServer(IAsyncScpiSession handler, TcpListener listener)
    {
        _handler = handler;
        _listener = listener;
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        EndpointUri = $"tcp://127.0.0.1:{port}";
        _acceptLoop = Task.Run(() => AcceptLoopAsync(_cts.Token));
    }

    /// <summary>Live <c>tcp://127.0.0.1:&lt;port&gt;</c> SCPI endpoint URI for <c>BenchBuilder.AddModel(...)</c>.</summary>
    public string EndpointUri { get; }

    /// <summary>Start a loopback SCPI-over-TCP responder backed by <paramref name="handler"/> on an ephemeral port.</summary>
    /// <param name="handler">SCPI session handling incoming line-terminated commands and queries.</param>
    /// <returns>Running <see cref="LoopbackScpiTcpServer"/> instance.</returns>
    public static LoopbackScpiTcpServer Start(IAsyncScpiSession handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return new LoopbackScpiTcpServer(handler, listener);
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var client = await _listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
                _ = Task.Run(() => HandleClientAsync(client, ct), ct);
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (SocketException) { }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        await using (var stream = client.GetStream())
        using (var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true))
        await using (var writer = new StreamWriter(stream, Encoding.ASCII, leaveOpen: true) { AutoFlush = true, NewLine = "\n" })
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    string? line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                    if (line is null) break;
                    string trimmed = line.Trim();
                    if (trimmed.Length == 0) continue;

                    if (trimmed.Contains('?', StringComparison.Ordinal))
                    {
                        string reply;
                        try
                        {
                            reply = await _handler.QueryAsync(trimmed, ct).ConfigureAwait(false);
                        }
                        catch (NotSupportedException)
                        {
                            reply = FallbackQueryResponse(trimmed);
                        }
                        await writer.WriteLineAsync(reply).ConfigureAwait(false);
                    }
                    else
                    {
                        try
                        {
                            await _handler.WriteAsync(trimmed, ct).ConfigureAwait(false);
                        }
                        catch (NotSupportedException)
                        {
                            // Acknowledge standard SCPI/IEEE-488.2 state commands (OUTP ON/OFF, INP ON/OFF, *RST, *CLS)
                            // that scalar DefinitionDrivenScpiMockSession schemas do not model explicitly.
                        }
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (IOException) { }
            catch (SocketException) { }
        }
    }

    private static string FallbackQueryResponse(string query)
    {
        if (query.Equals("*IDN?", StringComparison.OrdinalIgnoreCase))
            return "BenchForge,LoopbackSCPI,0001,1.0";
        if (query.Equals("*OPC?", StringComparison.OrdinalIgnoreCase))
            return "1";
        if (query.StartsWith("SYST:ERR", StringComparison.OrdinalIgnoreCase))
            return "+0,\"No error\"";
        return "0";
    }

    /// <summary>Stop accepting connections and release the loopback listening port.</summary>
    /// <returns>Completion of listener shutdown.</returns>
    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync().ConfigureAwait(false);
        _listener.Stop();
        try { await _acceptLoop.ConfigureAwait(false); } catch { }
        _cts.Dispose();
    }
}
