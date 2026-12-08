using BenchForge.Client;

namespace BenchForge.Observability.LogForge;

/// <summary>
/// Fluent opt-in extension methods attaching a live <see cref="BenchLogForgeSink"/> to a
/// <see cref="BenchSession"/> without introducing any logging dependency into core <c>BenchForge</c>.
/// </summary>
public static class BenchLogForgeExtensions
{
    /// <summary>
    /// Attach an in-memory (and optional WAL-backed) <see cref="BenchLogForgeSink"/> to <paramref name="session"/>,
    /// mirroring <see cref="BenchSession.Recorder"/> events and binding disposal to <paramref name="session"/>.
    /// </summary>
    /// <param name="session">Active bench session.</param>
    /// <param name="configure">Optional callback to customize <see cref="BenchLogForgeOptions"/>.</param>
    /// <returns>Configured <see cref="BenchLogForgeSink"/> disposed automatically with <paramref name="session"/>.</returns>
    public static BenchLogForgeSink AttachLogForge(
        this BenchSession session,
        Action<BenchLogForgeOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        var options = new BenchLogForgeOptions();
        configure?.Invoke(options);
        if (options.StartEmbeddedViewer)
            return AttachLogForgeAsync(session, configure).GetAwaiter().GetResult();

        var sink = BenchLogForgeSink.CreateInMemory(session.BenchName, session.Recorder, options);
        session.RegisterOwnedDisposable(sink);
        return sink;
    }

    /// <summary>
    /// Asynchronously attach a <see cref="BenchLogForgeSink"/> to <paramref name="session"/>, optionally starting
    /// an embedded zero-install LogForge Web SPA when <see cref="BenchLogForgeOptions.StartEmbeddedViewer"/> is true.
    /// </summary>
    /// <param name="session">Active bench session.</param>
    /// <param name="configure">Optional callback to customize <see cref="BenchLogForgeOptions"/>.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Configured <see cref="BenchLogForgeSink"/> disposed automatically with <paramref name="session"/>.</returns>
    public static async Task<BenchLogForgeSink> AttachLogForgeAsync(
        this BenchSession session,
        Action<BenchLogForgeOptions>? configure = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        var options = new BenchLogForgeOptions();
        configure?.Invoke(options);
        var sink = await BenchLogForgeSink.CreateAsync(session.BenchName, session.Recorder, options, cancellationToken).ConfigureAwait(false);
        session.RegisterOwnedDisposable(sink);
        return sink;
    }
}
