using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Materials.Infrastructure.Storage;

/// <summary>
/// Zakłada kubełek przy starcie (tylko przy <see cref="S3StorageOptions.CreateBucketIfMissing"/>), ponawiając z narastającą
/// przerwą, aż się uda. Gotowość (<c>/health/ready</c>) wymaga kubełka, więc zakładanie nie może czekać na pierwszy zapis.
/// </summary>
internal sealed partial class S3BucketProvisioner(S3MediaStorage storage, ILogger<S3BucketProvisioner> logger) : BackgroundService
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var delay = FirstDelay;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await storage.CreateBucketAsync(stoppingToken);
                return;
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                LogBucketNotCreated(logger, e, delay);
                await Task.Delay(delay, stoppingToken).ContinueWith(_ => { }, CancellationToken.None);
                delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, MaxDelay.Ticks));
            }
        }
    }

    [LoggerMessage(410, LogLevel.Warning, "Nie udało się założyć kubełka magazynu plików, ponowienie za {Delay}.")]
    private static partial void LogBucketNotCreated(ILogger logger, Exception exception, TimeSpan delay);
}
