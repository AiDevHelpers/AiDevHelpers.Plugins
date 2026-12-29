using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AiDevHelpers.Plugins.Loader;

// Starts, stops and disposes a plugin's services. Plugin code can throw, hang or block at every step, so each one runs off-thread with a
// time limit and its failure is only logged.
[System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1848:Use the LoggerMessage delegates", Justification = "Only rare failures are logged.")]
internal sealed class PluginServices(ServiceProvider services, IReadOnlyList<Type> hosted, TimeSpan limit, ILogger logger) : IDisposable
{
    private readonly List<IHostedService> started = [];
    private bool disposed;

    public void Start()
    {
        foreach (var type in hosted)
        {
            Run($"start {type.Name}", async token =>
            {
                var service = (IHostedService)services.GetRequiredService(type);
                await service.StartAsync(token).ConfigureAwait(false);
                started.Add(service);
            });
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        foreach (var service in Enumerable.Reverse(started.ToArray()))
        {
            Run($"stop {service.GetType().Name}", service.StopAsync);
        }

        // Handles async-only disposables, which the synchronous Dispose refuses.
        Run("dispose the services", _ => services.DisposeAsync().AsTask());
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A plugin's code can throw anything and must never take the host down.")]
    private void Run(string what, Func<CancellationToken, Task> step)
    {
        using var stop = new CancellationTokenSource(limit);
        try
        {
            Task.Run(() => step(stop.Token), CancellationToken.None).WaitAsync(limit).GetAwaiter().GetResult();
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "The plugin could not {Step}.", what);
        }
    }
}
