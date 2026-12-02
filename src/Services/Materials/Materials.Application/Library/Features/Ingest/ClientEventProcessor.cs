using Materials.Application.BuildingBlocks;
using Materials.Application.Library.Common;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Common;
using Microsoft.Extensions.Logging;
using DomainClientEvent = Materials.Domain.Library.ClientEvents.ClientEvent;

namespace Materials.Application.Library.Features.Ingest;

/// <summary>
/// Przyjmuje partię zdarzeń klienta idempotentnie. Zdarzenia są stosowane w kolejności <c>OccurredAt</c> (przy równych
/// czasach: kolejność żądania), wyniki wracają w kolejności żądania. Każde zastosowane zdarzenie to osobna transakcja
/// ze znacznikiem <see cref="ProcessedClientEvent"/>; jego indeks unikalny (użytkownik, <c>clientEventId</c>) rozstrzyga
/// o duplikacie. Pominięte zdarzenia (<c>ignored</c>) nie są zapisywane, więc poprawione można wysłać ponownie.
/// </summary>
internal sealed partial class ClientEventProcessor(
    IActivityUnitOfWork unitOfWork, IProcessedClientEventRepository processed, IPersistenceErrors errors, TimeProvider time,
    IEnumerable<IClientEventApplier> appliers, ILogger<ClientEventProcessor> logger)
{
    /// <summary>Próby jednego zdarzenia przy przegranej współbieżności (wyścig wstawień, ofiara zakleszczenia).</summary>
    private const int MaxAttempts = 5;

    private readonly Dictionary<string, IClientEventApplier> _appliers = appliers.ToDictionary(a => a.Type, StringComparer.Ordinal);

    public async Task<IReadOnlyList<ClientEventResult>> ProcessAsync(
        UserId userId, string experience, IReadOnlyList<ClientEvent> events, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var results = new ClientEventResult[events.Count];
        var alreadyProcessed = await processed.AlreadyProcessedAsync(userId, [.. events.Select(e => e.ClientEventId).Distinct()], ct);

        var ordered = events
            .Select((e, index) => (Event: e, Index: index, At: ClientTime.Clamp(e.OccurredAt, now)))
            .OrderBy(x => x.At).ThenBy(x => x.Index);
        foreach (var (e, index, at) in ordered)
        {
            results[index] = alreadyProcessed.Contains(e.ClientEventId)
                ? ClientEventResult.Duplicate(e.ClientEventId)
                : await ProcessOneAsync(userId, experience, e, at, now, ct);
        }

        return results;
    }

    private async Task<ClientEventResult> ProcessOneAsync(
        UserId userId, string experience, ClientEvent e, DateTimeOffset occurredAt, DateTimeOffset receivedAt, CancellationToken ct)
    {
        var id = e.ClientEventId;
        var parsed = DomainClientEvent.Parse(new ClientEventInput(
            e.ClientEventId, e.Type, e.OccurredAt, e.ContentId, e.VersionId, e.ProgressPercent, e.Position, e.TimeSpentSecDelta,
            e.BlockId, e.ItemId, e.Done, e.Rating, e.CourseId, e.CourseVersionId, e.LessonId), occurredAt);
        if (parsed.Event is not { } clientEvent)
            return ClientEventResult.Ignored(id, parsed.IgnoredReason!);

        var applier = _appliers[clientEvent.Type];
        var incoming = new IncomingEvent(userId, experience, clientEvent, receivedAt);
        var preparation = await applier.PrepareAsync(incoming, ct);
        if (preparation.IgnoredReason is { } reason)
            return ClientEventResult.Ignored(id, reason);

        return await ApplyAsync(applier, incoming, preparation, ct)
            ? ClientEventResult.Applied(id)
            : ClientEventResult.Duplicate(id);
    }

    /// <summary>Transakcja zdarzenia; <c>false</c>, gdy zdarzenie było już zastosowane (duplikat).</summary>
    private async Task<bool> ApplyAsync(IClientEventApplier applier, IncomingEvent incoming, Preparation preparation, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
            try
            {
                // Najpierw znacznik zdarzenia: powtórka kończy się tu, zanim cokolwiek zmieni.
                var marker = ProcessedClientEvent.For(incoming.UserId, incoming.Event.ClientEventId, incoming.ReceivedAt);
                if (!await processed.TryMarkAsync(marker, ct))
                    return false;

                await applier.ApplyAsync(incoming, preparation, ct);
                await unitOfWork.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return true;
            }
            catch (Exception exception) when (errors.IsConcurrencyLoss(exception))
            {
                // Równoległe zdarzenie wstawiło ten sam wiersz albo baza wybrała nas jako ofiarę zakleszczenia:
                // transakcja jest wycofywana (zwolnienie), zdarzenie ponawiane od początku. Po wyczerpaniu prób
                // wyjątek SQL nie wychodzi dalej: jego komunikat zawiera wartości klucza (dane osobowe).
                if (attempt >= MaxAttempts)
                {
                    LogRetriesExhausted(logger, incoming.Event.Type, MaxAttempts);
                    throw new ClientEventRetriesExhaustedException();
                }
            }
            finally
            {
                unitOfWork.DiscardChanges();
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Zdarzenie klienta typu {Type} przegrało współbieżność {Attempts} razy; partia przerwana (klient ponowi).")]
    private static partial void LogRetriesExhausted(ILogger logger, string type, int attempts);
}
