using Materials.Application.Features.Library.ClientEvents.ForgetOldClientEvents;
using MediatR;
using Microsoft.Extensions.Options;

namespace Materials.Worker;

/// <summary>Removes the identifiers of events from phones that are too old to come again. Several pods doing it at once do no harm.</summary>
internal sealed partial class ClientEventCleanupService(
    IServiceScopeFactory scopes, IOptions<ClientEventCleanupOptions> options, ILogger<ClientEventCleanupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await CleanAsync(stoppingToken);
            await Task.Delay(options.Value.Interval, stoppingToken);
        }
    }

    private async Task CleanAsync(CancellationToken stoppingToken)
    {
        var (keepFor, batchSize) = (options.Value.KeepFor, options.Value.BatchSize);
        try
        {
            var removed = 0;
            int last;
            do
            {
                await using var scope = scopes.CreateAsyncScope();
                var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new ForgetOldClientEventsCommand(keepFor, batchSize), stoppingToken);
                if (!result.TryGetValue(out last, out _)) break;
                removed += last;
            }
            while (last == batchSize && !stoppingToken.IsCancellationRequested);
            if (removed > 0) LogRemoved(logger, removed, keepFor);
        }
        catch (Exception e) when (!stoppingToken.IsCancellationRequested)
        {
            LogFailed(logger, e);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Usunięto {Count} identyfikatorów zdarzeń klienta starszych niż {KeepFor}.")]
    private static partial void LogRemoved(ILogger logger, int count, TimeSpan keepFor);

    [LoggerMessage(Level = LogLevel.Error, Message = "Usuwanie starych identyfikatorów zdarzeń klienta przerwał błąd; następna próba po przerwie.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
