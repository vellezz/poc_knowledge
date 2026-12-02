using System.Text.Json;
using Materials.Infrastructure.Persistence;
using Microsoft.Extensions.Options;

namespace Materials.Infrastructure.Outbox;

/// <summary>
/// Czyta zaległe wiadomości ze wszystkich źródeł outboxa i dostarcza je dwoma niezależnymi kanałami
/// (<see cref="OutboxChannel"/>): do subskrybentów w procesie (np. indeksowania wyszukiwania) i do transportu (brokera).
/// Każdy kanał ma w wierszu własny stan, własną kolejkę zaległości i własne ponawianie; wiersz jest skończony
/// (<see cref="OutboxMessage.SentAt"/>), gdy dostarczyły go oba. Singleton. Źródła żyją w zakresie DI przebiegu; transport
/// i subskrybenci dostają osobny zakres na każdą wiadomość, poza transakcją źródła. Naraz jeden dispatcher na źródło (patrz
/// <see cref="EfOutboxSource{TContext}"/>); błąd jednego źródła lub kanału nie blokuje pozostałych. W źródle i kanale
/// wiadomości wychodzą w kolejności (CreatedAt, Id) wśród zatwierdzonych wierszy, co najmniej raz.
/// </summary>
/// <remarks>
/// <para>Skutki rozdzielenia kanałów (przy transporcie <c>rabbitmq</c>):</para>
/// <list type="bullet">
/// <item>broker niedostępny → stoi tylko kanał transportu tego źródła (od wiersza, który zawiódł); subskrybenci w procesie
/// dostają kolejne wiadomości jak zwykle, a po powrocie brokera zaległe wiadomości wychodzą na brokera w kolejności, raz;</item>
/// <item>subskrybent zawodzi (np. Meilisearch niedostępny) → stoi tylko kanał subskrybentów; wiadomości wychodzą na brokera
/// raz, ponowienia subskrybentów nie publikują ich ponownie.</item>
/// </list>
/// <para>Duplikat na brokerze (ten sam <c>MessageId</c>) jest możliwy tylko wtedy, gdy broker przyjął publikację, ale
/// potwierdzenie do nas nie dotarło (limit czasu, zerwane połączenie) albo nie udało się zapisać znacznika po publikacji
/// (np. awaria bazy) — wtedy wiadomość jest wysyłana ponownie. Subskrybent w procesie może dostać wiadomość ponownie z tych
/// samych powodów oraz gdy zawiedzie inny subskrybent tej samej wiadomości (kanał subskrybentów ponawia wiadomość w całości).</para>
/// <para>Ponawianie w pętli tła jest osobne dla każdej pary (źródło, kanał): kanał, który zawiódł, czeka z narastającą
/// przerwą (<see cref="OutboxBackoff"/>, najwyżej 60 s), a pozostałe pracują w zwykłym rytmie. Partie obu kanałów źródła
/// biorą tę samą blokadę źródła, więc partia kanału, który właśnie czeka na niedziałający system (najdłużej limit
/// dostarczenia jednej wiadomości — partia kończy się na pierwszym błędzie), opóźnia na ten czas drugi kanał tego źródła,
/// ale go nie zatrzymuje.</para>
/// </remarks>
public sealed partial class OutboxDispatcher(
    IServiceScopeFactory scopes, IOptions<OutboxOptions> options, TimeProvider time, ILogger<OutboxDispatcher> logger) : BackgroundService
{
    /// <summary>Kolejność kanałów w przebiegu: najpierw subskrybenci w procesie (krótkie operacje, np. indeks), potem broker.</summary>
    private static readonly OutboxChannel[] Channels = [OutboxChannel.Subscribers, OutboxChannel.Transport];

    /// <summary>Stan ponawiania kanałów w pętli tła (używany wyłącznie przez nią, więc bez synchronizacji).</summary>
    private readonly Dictionary<(string Source, OutboxChannel Channel), (int Failures, DateTimeOffset RetryAt)> _backoff = [];

    /// <summary>
    /// Jeden przebieg: po jednej partii każdego kanału z każdego źródła, bez względu na przerwy ponawiania pętli tła.
    /// Zwraca liczbę wierszy, które w tym przebiegu stały się skończone (dostarczone w obu kanałach).
    /// </summary>
    public async Task<int> DispatchOnceAsync(CancellationToken ct) => (await RunCycleAsync(withBackoff: false, ct)).Completed;

    private async Task<(int Delivered, int Completed)> RunCycleAsync(bool withBackoff, CancellationToken ct)
    {
        var batchSize = options.Value.BatchSize;
        var delivered = 0;
        var completed = 0;

        // Zakres przebiegu: źródła (a przez nie DbContexty) żyją do końca przebiegu.
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;

        foreach (var source in services.GetServices<IOutboxSource>())
        {
            foreach (var channel in Channels)
            {
                var key = (source.Name, channel);
                if (withBackoff && _backoff.TryGetValue(key, out var waiting) && waiting.RetryAt > time.GetUtcNow())
                    continue;

                var failed = false;
                try
                {
                    var result = await source.DispatchBatchAsync(channel, batchSize, channel == OutboxChannel.Transport ? PublishAsync : HandleAsync, ct);
                    delivered += result.Delivered;
                    completed += result.Completed;
                    if (result.Failure is { } failure)
                    {
                        failed = true;
                        LogDeliveryFailed(failure.Exception, source.Name, channel, failure.MessageId, failure.Type);
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception e) when (SqlErrors.IsDeadlockVictim(e))
                {
                    failed = true;
                    LogDeadlock(source.Name, channel);
                }
                catch (Exception e)
                {
                    failed = true;
                    LogSourceFailed(e, source.Name, channel);
                }

                if (withBackoff)
                    RecordOutcome(key, failed);
            }
        }

        return (delivered, completed);
    }

    private void RecordOutcome((string Source, OutboxChannel Channel) key, bool failed)
    {
        if (!failed)
        {
            _backoff.Remove(key);
            return;
        }

        var failures = _backoff.TryGetValue(key, out var previous) ? previous.Failures + 1 : 1;
        _backoff[key] = (failures, time.GetUtcNow() + OutboxBackoff.Delay(options.Value.PollInterval, failures));
    }

    /// <summary>Kanał transportu: wiadomość do <see cref="IEventTransport"/> z <c>MessageId</c> = id wiersza.</summary>
    private Task PublishAsync(OutboxMessage message, CancellationToken ct) => WithTimeoutAsync(async timeout =>
    {
        var payload = Deserialize(message, EventTypeRegistry.Resolve(message.Type));
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IEventTransport>().PublishAsync(message.Id, payload, timeout);
    }, ct);

    /// <summary>
    /// Kanał subskrybentów: wiadomość do wszystkich subskrybentów, którzy obsługują jej typ, po kolei. Własny zakres na
    /// wiadomość: subskrybent dostaje własny DbContext i połączenie, poza transakcją źródła. Bez pasujących subskrybentów
    /// kanał kończy się od razu.
    /// </summary>
    private Task HandleAsync(OutboxMessage message, CancellationToken ct) => WithTimeoutAsync(async timeout =>
    {
        var type = EventTypeRegistry.Resolve(message.Type);
        await using var scope = scopes.CreateAsyncScope();
        var subscribers = scope.ServiceProvider.GetServices<IEventSubscriber>().Where(s => s.Handles(type)).ToList();
        if (subscribers.Count == 0)
            return;

        var payload = Deserialize(message, type);
        foreach (var subscriber in subscribers)
            await subscriber.HandleAsync(payload, timeout);
    }, ct);

    private static object Deserialize(OutboxMessage message, Type type)
        => JsonSerializer.Deserialize(message.Payload, type, JsonSerializerOptions.Web)
           ?? throw new InvalidOperationException($"Pusta treść wiadomości typu '{message.Type}'.");

    /// <summary>Limit dostarczenia jednej wiadomości w kanale (<see cref="OutboxOptions.DeliveryTimeout"/>).</summary>
    private async Task WithTimeoutAsync(Func<CancellationToken, Task> delivery, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(options.Value.DeliveryTimeout);
        try
        {
            // WaitAsync: transport lub subskrybent ignorujący token też nie zawiesi przebiegu.
            await delivery(timeout.Token).WaitAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            throw new TimeoutException($"Dostarczenie przekroczyło limit {options.Value.DeliveryTimeout}.");
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            LogDisabled();
            return;
        }

        var cycleFailures = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            var delivered = 0;
            try
            {
                delivered = (await RunCycleAsync(withBackoff: true, stoppingToken)).Delivered;
                cycleFailures = 0;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                // Pętla tła nie może przewrócić hosta (np. brak transportu w DI, błąd rozwiązywania usług).
                cycleFailures++;
                LogCycleFailed(e);
            }

            // Zaległości wybieramy bez czekania, dopóki któryś kanał coś dostarcza; kanały, które zawiodły, czekają
            // na swój termin ponowienia (pomijane w przebiegu), więc nie spowalniają pozostałych.
            if (delivered > 0)
                continue;

            try
            {
                await Task.Delay(OutboxBackoff.Delay(options.Value.PollInterval, cycleFailures), time, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox {Source} ({Channel}): dostarczenie wiadomości {MessageId} ({Type}) nie powiodło się; wiadomość i późniejsze z tego źródła czekają w tym kanale")]
    private partial void LogDeliveryFailed(Exception exception, string source, OutboxChannel channel, Guid messageId, string type);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox {Source} ({Channel}): ofiara zakleszczenia, partia zostanie ponowiona")]
    private partial void LogDeadlock(string source, OutboxChannel channel);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox {Source} ({Channel}): partia zakończona błędem")]
    private partial void LogSourceFailed(Exception exception, string source, OutboxChannel channel);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox: przebieg dispatchera zakończony błędem")]
    private partial void LogCycleFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Outbox: dispatcher wyłączony (Outbox:Enabled=false)")]
    private partial void LogDisabled();
}
