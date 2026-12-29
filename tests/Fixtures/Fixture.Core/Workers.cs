using Microsoft.Extensions.Hosting;

namespace Fixture.Core;

// The tests read the marker files, because a plugin's types live in their own load context.
public sealed class Marker(string folder)
{
    public void Write(string name) => File.WriteAllText(Path.Combine(folder, name), name);
}

public sealed class Worker(Marker marker) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        marker.Write("started");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        marker.Write("stopped");
        return Task.CompletedTask;
    }
}

public sealed class ThrowingWorker : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => throw new InvalidOperationException("no start");

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class BlockingWorker : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        Thread.Sleep(Timeout.Infinite);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class FaultingWorker : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(100, stoppingToken);
        throw new InvalidOperationException("hunter2");
    }
}

// Makes the provider build AsyncOnly, so disposing the provider has to dispose it.
public sealed class NeedsAsyncOnly(AsyncOnly dependency) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => Task.FromResult(dependency);

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class AsyncOnly(Marker marker) : IAsyncDisposable
{
    public ValueTask DisposeAsync()
    {
        marker.Write("disposed");
        return ValueTask.CompletedTask;
    }
}
