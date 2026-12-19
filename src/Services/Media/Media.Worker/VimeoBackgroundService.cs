using Media.Application.Features;
using Media.Application.Ports;
using Media.Infrastructure.Conversion;
using MediatR;
using Microsoft.Extensions.Options;

namespace Media.Worker;

/// <summary>Takes the files on their way to Vimeo one after another; more of them at once means more pods.</summary>
internal sealed partial class VimeoBackgroundService(
    IServiceScopeFactory scopes, IVideoPlatform videos, IOptions<WorkerOptions> options, ILogger<VimeoBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!videos.Enabled)
        {
            LogDisabled(logger);
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            if (!await ProcessOneAsync(stoppingToken)) await Task.Delay(options.Value.PollInterval, stoppingToken);
        }
    }

    private async Task<bool> ProcessOneAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ISender>().Send(new ProcessVimeoFileCommand(), stoppingToken);
        }
        catch (Exception e) when (!stoppingToken.IsCancellationRequested)
        {
            LogFailed(logger, e);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Vimeo nie jest skonfigurowane (Vimeo:AccessToken), więc worker nie ma nic do roboty.")]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Przetwarzanie pliku przerwał błąd; następna próba po przerwie.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
