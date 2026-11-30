using System.Text.Json;
using Materials.Api.Http;
using Materials.Shared.Outbox;
using Microsoft.Extensions.Options;

namespace Materials.Api.Outbox;

/// <summary>
/// Czyta niewysłane wiadomości ze wszystkich źródeł outboxa i dostarcza je: najpierw do transportu, potem do
/// subskrybentów w procesie (co najmniej raz, subskrybenci muszą być idempotentni). Singleton; każdy przebieg ma własny
/// zakres DI. Błąd jednego źródła nie blokuje pozostałych; kolejność w źródle zostaje zachowana.
/// </summary>
public sealed partial class OutboxDispatcher(
    IServiceScopeFactory scopes, IOptions<OutboxOptions> options, ILogger<OutboxDispatcher> logger) : BackgroundService
{
    /// <summary>Jeden przebieg: po jednej partii z każdego źródła. Zwraca liczbę dostarczonych wiadomości.</summary>
    public async Task<int> DispatchOnceAsync(CancellationToken ct) => (await RunCycleAsync(ct)).Delivered;

    private async Task<(int Delivered, bool Failed)> RunCycleAsync(CancellationToken ct)
    {
        var batchSize = options.Value.BatchSize;
        var delivered = 0;
        var failed = false;

        // Zakres przebiegu: źródła, transport i subskrybenci (a przez nich DbContexty) żyją do końca przebiegu.
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var transport = services.GetRequiredService<IEventTransport>();
        var subscribers = services.GetServices<IEventSubscriber>().ToList();

        foreach (var source in services.GetServices<IOutboxSource>())
        {
            try
            {
                var result = await source.DispatchBatchAsync(batchSize, (m, token) => DeliverAsync(m, transport, subscribers, token), ct);
                delivered += result.Delivered;
                if (result.Failure is { } failure)
                {
                    failed = true;
                    LogDeliveryFailed(failure.Exception, source.Name, failure.MessageId, failure.Type);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception e) when (DatabaseBusyExceptionHandler.IsDeadlockVictim(e))
            {
                failed = true;
                LogDeadlock(source.Name);
            }
            catch (Exception e)
            {
                failed = true;
                LogSourceFailed(e, source.Name);
            }
        }

        return (delivered, failed);
    }

    private static async Task DeliverAsync(OutboxMessage message, IEventTransport transport, List<IEventSubscriber> subscribers, CancellationToken ct)
    {
        var type = EventTypeRegistry.Resolve(message.Type);
        var payload = JsonSerializer.Deserialize(message.Payload, type, JsonSerializerOptions.Web)
                      ?? throw new InvalidOperationException($"Pusta treść wiadomości typu '{message.Type}'.");

        await transport.PublishAsync(message.Id, payload, ct);
        foreach (var subscriber in subscribers.Where(s => s.Handles(type)))
            await subscriber.HandleAsync(payload, ct);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            LogDisabled();
            return;
        }

        var failures = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            var delivered = 0;
            try
            {
                var cycle = await RunCycleAsync(stoppingToken);
                delivered = cycle.Delivered;
                failures = cycle.Failed ? failures + 1 : 0;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                // Pętla tła nie może przewrócić hosta (np. brak transportu w DI, błąd rozwiązywania usług).
                failures++;
                LogCycleFailed(e);
            }

            // Zaległości wybieramy bez czekania, dopóki przebieg coś dostarcza.
            if (failures == 0 && delivered > 0)
                continue;

            try
            {
                await Task.Delay(OutboxBackoff.Delay(options.Value.PollInterval, failures), TimeProvider.System, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox {Source}: dostarczenie wiadomości {MessageId} ({Type}) nie powiodło się; wiadomość i późniejsze z tego źródła czekają")]
    private partial void LogDeliveryFailed(Exception exception, string source, Guid messageId, string type);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox {Source}: ofiara zakleszczenia, przebieg zostanie ponowiony")]
    private partial void LogDeadlock(string source);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox {Source}: przebieg zakończony błędem")]
    private partial void LogSourceFailed(Exception exception, string source);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox: przebieg dispatchera zakończony błędem")]
    private partial void LogCycleFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Outbox: dispatcher wyłączony (Outbox:Enabled=false)")]
    private partial void LogDisabled();
}
