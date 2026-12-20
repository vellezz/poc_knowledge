using MediatR;
using Microsoft.Extensions.Options;
using Materials.Application.Features.Search.SyncEditorialSearch;
using Materials.Infrastructure.Search.Editorial;

namespace Materials.Worker;

/// <summary>
/// Keeps the index of the panel in Meilisearch up with the versions, drafts included. It starts from the beginning after
/// every start, so an index that was lost fills itself again; several pods sending the same versions do no harm.
/// </summary>
internal sealed partial class EditorialSearchSyncService(
    IServiceScopeFactory scopes, IOptions<EditorialSearchOptions> options, ILogger<EditorialSearchSyncService> logger) : BackgroundService
{
    private long _contents;
    private long _courses;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.Value.Engine != EditorialSearchEngine.Meilisearch) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            await SyncAsync(stoppingToken);
            await Task.Delay(options.Value.SyncInterval, stoppingToken);
        }
    }

    private async Task SyncAsync(CancellationToken stoppingToken)
    {
        try
        {
            var sent = 0;
            int last;
            do
            {
                await using var scope = scopes.CreateAsyncScope();
                var result = await scope.ServiceProvider.GetRequiredService<ISender>()
                    .Send(new SyncEditorialSearchCommand(_contents, _courses, options.Value.BatchSize), stoppingToken);
                if (!result.TryGetValue(out var done, out _)) break;
                (_contents, _courses, last) = (done.ContentsUpTo, done.CoursesUpTo, done.Indexed);
                sent += last;
            }
            while (last >= options.Value.BatchSize && !stoppingToken.IsCancellationRequested);
            if (sent > 0) LogSent(logger, sent);
        }
        catch (Exception e) when (!stoppingToken.IsCancellationRequested)
        {
            LogFailed(logger, e);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Indeks wyszukiwania panelu: wysłano {Count} wersji.")]
    private static partial void LogSent(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Odświeżanie indeksu wyszukiwania panelu przerwał błąd; następna próba po przerwie.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
