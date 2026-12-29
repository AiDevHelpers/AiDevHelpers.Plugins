using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AiDevHelpers.Plugins.Loader;

/// <summary>A hosted service of a plugin that could not start or stopped with an error (immutable).</summary>
/// <param name="Service">The service's class name.</param>
/// <param name="Code">The error code.</param>
public sealed record ServiceFailure(string Service, string Code);
// Starts, stops and disposes a plugin's services. Plugin code can throw, hang or block at every step, so each one runs off-thread with a
// time limit and its failure is only logged.
[System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1848:Use the LoggerMessage delegates", Justification = "Only rare failures are logged.")]
internal sealed class PluginServices(ServiceProvider services, IReadOnlyList<Type> hosted, TimeSpan limit, ILogger logger) : IDisposable
{
    private readonly List<IHostedService> started = [];
    private bool disposed;
    private readonly ConcurrentQueue<ServiceFailure> failures = new();

    public IReadOnlyList<ServiceFailure> Failures => [.. failures];

    public event EventHandler? Failed;
    public void Start()
    {
        foreach (var type in hosted)
        {
            var ok = Run($"start {type.Name}", async token =>
            {
                var service = (IHostedService)services.GetRequiredService(type);
                await service.StartAsync(token).ConfigureAwait(false);
                started.Add(service);
                Observe(service);
            });
            if (!ok)
            {
                Report(type.Name);
            }
        }
    }

    // A background service keeps running after its start, so a later fault has to be picked up from its task.
    private void Observe(IHostedService service)
    {
        if (service is not BackgroundService { ExecuteTask: { } work })
        {
            return;
        }

        _ = work.ContinueWith(
            done =>
            {
                logger.LogWarning("The plugin could not run {Service}: {Failure}.", service.GetType().Name, done.Exception?.InnerException?.GetType().Name);
                Report(service.GetType().Name);
            },
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A host's handler must not break a plugin's start.")]
    private void Report(string service)
    {
        failures.Enqueue(new ServiceFailure(service, "PLG310"));
        try
        {
            Failed?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "A service failure handler failed.");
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
    private bool Run(string what, Func<CancellationToken, Task> step)
    {
        using var stop = new CancellationTokenSource(limit);
        try
        {
            Task.Run(() => step(stop.Token), CancellationToken.None).WaitAsync(limit).GetAwaiter().GetResult();
            return true;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "The plugin could not {Step}.", what);
            return false;
        }
    }
}
