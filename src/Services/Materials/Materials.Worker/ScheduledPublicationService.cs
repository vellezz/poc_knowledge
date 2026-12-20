using MediatR;
using Microsoft.Extensions.Options;
using Materials.Application.Features.Publications.PublishDueVersions;

namespace Materials.Worker;

/// <summary>Publishes the approved versions whose planned time has come. Two pods trying the same version do no harm: the row version lets one of them through.</summary>
internal sealed partial class ScheduledPublicationService(
    IServiceScopeFactory scopes, IOptions<ScheduledPublicationOptions> options, ILogger<ScheduledPublicationService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await PublishAsync(stoppingToken);
            await Task.Delay(options.Value.Interval, stoppingToken);
        }
    }

    private async Task PublishAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new PublishDueVersionsCommand(options.Value.BatchSize), stoppingToken);
            if (result.TryGetValue(out var done, out _) && done.Published + done.GivenUp > 0) LogPublished(logger, done.Published, done.GivenUp);
        }
        catch (Exception e) when (!stoppingToken.IsCancellationRequested)
        {
            LogFailed(logger, e);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Zaplanowane publikacje: opublikowano {Published}, nie udało się {GivenUp}.")]
    private static partial void LogPublished(ILogger logger, int published, int givenUp);

    [LoggerMessage(Level = LogLevel.Error, Message = "Publikowanie zaplanowanych wersji przerwał błąd; następna próba po przerwie.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
