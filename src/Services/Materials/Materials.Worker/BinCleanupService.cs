using MediatR;
using Microsoft.Extensions.Options;
using Materials.Application.Features.Bin.EmptyBin;

namespace Materials.Worker;

/// <summary>Removes for good what has waited in the bin of the panel long enough. Several pods doing it at once do no harm.</summary>
internal sealed partial class BinCleanupService(
    IServiceScopeFactory scopes, IOptions<BinCleanupOptions> options, ILogger<BinCleanupService> logger) : BackgroundService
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
            var (contents, courses) = (0, 0);
            EmptiedBin? last;
            do
            {
                await using var scope = scopes.CreateAsyncScope();
                var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new EmptyBinCommand(keepFor, batchSize), stoppingToken);
                if (!result.TryGetValue(out last, out _)) break;
                (contents, courses) = (contents + last.Contents, courses + last.Courses);
            }
            while (last.Contents + last.Courses > 0 && !stoppingToken.IsCancellationRequested);
            if (contents + courses > 0) LogRemoved(logger, contents, courses, keepFor);
        }
        catch (Exception e) when (!stoppingToken.IsCancellationRequested)
        {
            LogFailed(logger, e);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Kosz: usunięto na stałe {Contents} materiałów i {Courses} kursów, które czekały dłużej niż {KeepFor}.")]
    private static partial void LogRemoved(ILogger logger, int contents, int courses, TimeSpan keepFor);

    [LoggerMessage(Level = LogLevel.Error, Message = "Opróżnianie kosza przerwał błąd; następna próba po przerwie.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
