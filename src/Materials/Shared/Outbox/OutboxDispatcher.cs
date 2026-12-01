using System.Text.Json;
using Materials.Shared.Http;
using Microsoft.Extensions.Options;

namespace Materials.Shared.Outbox;

/// <summary>
/// Czyta niewysłane wiadomości ze wszystkich źródeł outboxa i dostarcza je: najpierw do transportu, potem do
/// subskrybentów w procesie (co najmniej raz, subskrybenci muszą być idempotentni). Singleton. Źródła żyją w zakresie
/// DI przebiegu; transport i subskrybenci dostają osobny zakres na każdą wiadomość, poza transakcją źródła.
/// Naraz jeden dispatcher na źródło (patrz <see cref="EfOutboxSource{TContext}"/>); błąd jednego źródła nie blokuje
/// pozostałych. W źródle wiadomości wychodzą w kolejności (CreatedAt, Id) wśród zatwierdzonych wierszy.
/// </summary>
/// <remarks>
/// Wiersz ma jeden stan dostarczenia (<see cref="OutboxMessage.SentAt"/>) dla transportu i subskrybentów razem; kolejność
/// to: transport, potem subskrybenci, potem oznaczenie wysłania. Skutki przy transporcie <c>rabbitmq</c> (znane
/// ograniczenie, poprawka wymaga osobnych stanów dostarczenia, czyli zmiany schematu — decyzja otwarta, patrz
/// <c>docs/contracts/events.md</c>):
/// <list type="bullet">
/// <item>broker niedostępny → wiadomość nie dociera też do subskrybentów w procesie (np. indeksowania wyszukiwania), więc
/// indeks katalogu jest nieaktualny przez cały czas awarii brokera, a kolejne wiadomości źródła czekają;</item>
/// <item>subskrybent zawodzi (np. Meilisearch niedostępny) po udanej publikacji → wiersz zostaje niewysłany i każdy przebieg
/// ponowienia (z narastającą przerwą, najwyżej co 60 s) publikuje tę samą wiadomość na brokera ponownie, z tym samym
/// <c>MessageId</c>; odbiorcy muszą eliminować duplikaty po <c>MessageId</c>.</item>
/// </list>
/// </remarks>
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

        foreach (var source in services.GetServices<IOutboxSource>())
        {
            try
            {
                var result = await source.DispatchBatchAsync(batchSize, DeliverAsync, ct);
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

    private async Task DeliverAsync(OutboxMessage message, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(options.Value.DeliveryTimeout);
        try
        {
            // WaitAsync: transport ignorujący token też nie zawiesi przebiegu.
            await DeliverCoreAsync(message, timeout.Token).WaitAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            throw new TimeoutException($"Dostarczenie przekroczyło limit {options.Value.DeliveryTimeout}.");
        }
    }

    private async Task DeliverCoreAsync(OutboxMessage message, CancellationToken ct)
    {
        var type = EventTypeRegistry.Resolve(message.Type);
        var payload = JsonSerializer.Deserialize(message.Payload, type, JsonSerializerOptions.Web)
                      ?? throw new InvalidOperationException($"Pusta treść wiadomości typu '{message.Type}'.");

        // Własny zakres na wiadomość: subskrybent dostaje własny DbContext i połączenie, poza transakcją źródła.
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IEventTransport>().PublishAsync(message.Id, payload, ct);
        foreach (var subscriber in scope.ServiceProvider.GetServices<IEventSubscriber>().Where(s => s.Handles(type)))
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
