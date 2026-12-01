using Materials.Activity.Infrastructure.Persistence;
using Materials.Activity.Infrastructure.Persistence.ReadModel;
using Materials.Shared.Domain;
using Materials.Shared.Outbox;
using Materials.Shared.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Materials.Activity.Application.Privacy;

/// <summary>Usunięcie wszystkich danych użytkownika z Aktywności (RODO). Idempotentne: nieznany użytkownik to też sukces.</summary>
public sealed record EraseUserData(string UserId) : IRequest<Result<Done>>
{
    public const string RetryLater = "retry_later";
}

/// <summary>
/// Twarde usunięcie w jednej transakcji: z każdej tabeli modułu, której encja ma właściwość <c>UserId</c> (lista z modelu
/// EF, nie ręczna — nowa tabela z danymi użytkownika nie zostanie pominięta), oraz każdej wiadomości outboxa Aktywności,
/// której treść ma <c>userId</c> tego użytkownika — wysłanej i niewysłanej (wysłane też przechowują identyfikator).
/// Równoległe zdarzenie tego użytkownika może uczynić transakcję ofiarą zakleszczenia: jest wtedy wycofywana i ponawiana
/// w całości (ograniczona liczba prób, jak przy zdarzeniach klienta); po wyczerpaniu prób — 503 <c>retry_later</c>.
/// </summary>
internal sealed partial class UserDataEraser(ActivityDbContext db, ILogger<UserDataEraser> logger) : IRequestHandler<EraseUserData, Result<Done>>
{
    /// <summary>Właściwość identyfikatora użytkownika: w encjach Aktywności i w treści każdego zdarzenia (JSON camelCase).</summary>
    public const string UserIdProperty = nameof(Favorite.UserId);

    /// <summary>Próby usunięcia przy przegranej współbieżności (tyle samo co dla zdarzenia klienta).</summary>
    private const int MaxAttempts = 5;

    public async Task<Result<Done>> Handle(EraseUserData request, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var deleted = await EraseAsync(request.UserId, ct);
                LogErased(logger, deleted);
                LogErasedUser(logger, request.UserId);
                return Done.Value;
            }
            catch (Exception exception) when (SqlErrors.IsConcurrencyLoss(exception))
            {
                // Transakcja wycofana (zwolnienie przy wyjściu z EraseAsync); komunikat SQL zawiera wartości — nie logujemy go.
                if (attempt >= MaxAttempts)
                {
                    LogRetriesExhausted(logger, MaxAttempts);
                    return Failure.Unavailable(EraseUserData.RetryLater, "Usunięcie koliduje z równoległym zapisem. Ponów.");
                }
            }
        }
    }

    /// <summary>Jedna próba: wszystkie tabele i outbox w jednej transakcji; liczba usuniętych wierszy.</summary>
    private async Task<int> EraseAsync(string userId, CancellationToken ct)
    {
        var deleted = 0;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var entity in db.Model.GetEntityTypes())
        {
            if (entity.FindProperty(UserIdProperty) is { } property && entity.GetTableName() is { } table)
            {
                var column = property.GetColumnName(StoreObjectIdentifier.Table(table, entity.GetSchema()))!;
                deleted += await ExecuteAsync($"DELETE FROM {Table(entity)} WHERE {Quote(column)} = {{0}}", userId, ct);
            }
        }

        deleted += await ExecuteAsync(OutboxSql(), userId, ct);
        await transaction.CommitAsync(ct);
        return deleted;
    }

    /// <summary>Wiadomości outboxa z <c>$.userId</c> równym użytkownikowi (treść niebędąca JSON-em jest pomijana).</summary>
    private string OutboxSql()
    {
        var entity = db.Model.FindEntityType(typeof(OutboxMessage))!;
        var payload = entity.FindProperty(nameof(OutboxMessage.Payload))!
            .GetColumnName(StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema()))!;
        var json = Quote(payload);
        var path = "'$." + char.ToLowerInvariant(UserIdProperty[0]) + UserIdProperty[1..] + "'";
        return $"DELETE FROM {Table(entity)} WHERE (CASE WHEN ISJSON({json}) = 1 THEN JSON_VALUE({json}, {path}) END) = {{0}}";
    }

    private Task<int> ExecuteAsync(string sql, string userId, CancellationToken ct)
#pragma warning disable EF1002 // SQL składany wyłącznie z nazw z modelu EF (cytowanych); identyfikator użytkownika jest parametrem.
        => db.Database.ExecuteSqlRawAsync(sql, [userId], ct);
#pragma warning restore EF1002

    private static string Table(IEntityType entity)
        => entity.GetSchema() is { } schema ? $"{Quote(schema)}.{Quote(entity.GetTableName()!)}" : Quote(entity.GetTableName()!);

    private static string Quote(string identifier) => "[" + identifier.Replace("]", "]]", StringComparison.Ordinal) + "]";

    [LoggerMessage(Level = LogLevel.Information, Message = "Usunięto dane użytkownika z Aktywności (RODO): {Rows} wierszy.")]
    private static partial void LogErased(ILogger logger, int rows);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Usunięcie danych (RODO) przegrało współbieżność {Attempts} razy; do ponowienia.")]
    private static partial void LogRetriesExhausted(ILogger logger, int attempts);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Usunięcie danych (RODO) dotyczyło użytkownika {UserId}.")]
    private static partial void LogErasedUser(ILogger logger, string userId);
}
