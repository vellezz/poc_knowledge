using Materials.Activity.Configurations;
using Materials.Activity.Entities;
using Materials.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Materials.Activity.Ingest;

/// <summary>
/// Przyjmuje partię zdarzeń klienta idempotentnie. Zdarzenia są stosowane w kolejności <c>OccurredAt</c> (przy równych
/// czasach: kolejność żądania), wyniki wracają w kolejności żądania. Każde zastosowane zdarzenie to osobna transakcja
/// z wierszem <see cref="ProcessedClientEvent"/>; jego indeks unikalny (użytkownik, <c>clientEventId</c>) rozstrzyga
/// o duplikacie. Pominięte zdarzenia (<c>ignored</c>) nie są zapisywane, więc poprawione można wysłać ponownie.
/// </summary>
internal sealed partial class ClientEventProcessor(
    ActivityDbContext db, TimeProvider time, IEnumerable<IClientEventApplier> appliers, ILogger<ClientEventProcessor> logger)
{
    /// <summary>Próby jednego zdarzenia przy przegranej współbieżności (wyścig wstawień, ofiara zakleszczenia).</summary>
    private const int MaxAttempts = 5;

    private static readonly HashSet<string> Unsupported = [ClientEventTypes.CourseEnrolled, ClientEventTypes.LessonOpened];

    private readonly Dictionary<string, IClientEventApplier> _appliers = appliers.ToDictionary(a => a.Type, StringComparer.Ordinal);

    public async Task<IReadOnlyList<ClientEventResult>> ProcessAsync(
        string userId, string experience, IReadOnlyList<ClientEvent> events, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var results = new ClientEventResult[events.Count];
        var processed = await AlreadyProcessedAsync(userId, events, ct);

        var ordered = events
            .Select((e, index) => (Event: e, Index: index, At: Clamp(e.OccurredAt, now)))
            .OrderBy(x => x.At).ThenBy(x => x.Index);
        foreach (var (e, index, at) in ordered)
        {
            results[index] = processed.Contains(e.ClientEventId)
                ? ClientEventResult.Duplicate(e.ClientEventId)
                : await ProcessOneAsync(new IncomingEvent(userId, experience, e, at, now), ct);
        }

        return results;
    }

    /// <summary>Czas klienta w UTC; czas z przyszłości jest przycinany do czasu serwera.</summary>
    private static DateTimeOffset Clamp(DateTimeOffset occurredAt, DateTimeOffset now)
    {
        var utc = occurredAt.ToUniversalTime();
        return utc > now ? now : utc;
    }

    /// <summary>Zdarzenia partii zapisane już wcześniej (szybka ścieżka powtórki; o wyścigu rozstrzyga indeks unikalny).</summary>
    private async Task<HashSet<Guid>> AlreadyProcessedAsync(string userId, IReadOnlyList<ClientEvent> events, CancellationToken ct)
    {
        if (events.Count == 0)
            return [];

        var ids = events.Select(e => e.ClientEventId).Distinct().ToList();
        var found = await db.ProcessedClientEvents.AsNoTracking()
            .Where(p => p.UserId == userId && ids.Contains(p.ClientEventId))
            .Select(p => p.ClientEventId)
            .ToListAsync(ct);
        return [.. found];
    }

    private async Task<ClientEventResult> ProcessOneAsync(IncomingEvent incoming, CancellationToken ct)
    {
        var id = incoming.Event.ClientEventId;
        if (!_appliers.TryGetValue(incoming.Event.Type, out var applier))
        {
            return ClientEventResult.Ignored(id, Unsupported.Contains(incoming.Event.Type)
                ? IgnoreReason.UnsupportedType
                : IgnoreReason.UnknownType);
        }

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
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            try
            {
                // Najpierw znacznik zdarzenia: powtórka kończy się tu, zanim cokolwiek zmieni.
                db.ProcessedClientEvents.Add(new ProcessedClientEvent
                {
                    Id = Guid.CreateVersion7(), UserId = incoming.UserId, ClientEventId = incoming.Event.ClientEventId,
                    ReceivedAt = incoming.ReceivedAt,
                });
                try
                {
                    await db.SaveChangesAsync(ct);
                }
                catch (DbUpdateException exception) when (SqlErrors.IsUniqueViolation(exception, ProcessedClientEventConfiguration.UniqueIndex))
                {
                    return false;
                }

                await applier.ApplyAsync(incoming, preparation, ct);
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return true;
            }
            catch (Exception exception) when (SqlErrors.IsConcurrencyLoss(exception))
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
                db.ChangeTracker.Clear();
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Zdarzenie klienta typu {Type} przegrało współbieżność {Attempts} razy; partia przerwana (klient ponowi).")]
    private static partial void LogRetriesExhausted(ILogger logger, string type, int attempts);
}

/// <summary>
/// Zdarzenie przegrało współbieżność przy każdej z ograniczonej liczby prób. Celowo bez wyjątku wewnętrznego
/// i bez szczegółów: komunikat SQL Servera zawiera wartości klucza (identyfikatory użytkownika i materiału).
/// </summary>
public sealed class ClientEventRetriesExhaustedException() : Exception("Zdarzenie klienta nie zostało zapisane z powodu współbieżności.");
