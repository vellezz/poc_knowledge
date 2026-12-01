using Materials.Activity.Entities;
using Materials.Shared.Outbox;
using Materials.Shared.Results;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging;

namespace Materials.Activity.Privacy;

/// <summary>Usunięcie wszystkich danych użytkownika z Aktywności (RODO). Idempotentne: nieznany użytkownik to też sukces.</summary>
public sealed record EraseUserData(string UserId) : IRequest<Result<Done>>;

/// <summary>
/// Twarde usunięcie w jednej transakcji: z każdej tabeli modułu, której encja ma właściwość <c>UserId</c> (lista z modelu
/// EF, nie ręczna — nowa tabela z danymi użytkownika nie zostanie pominięta), oraz każdej wiadomości outboxa Aktywności,
/// której treść ma <c>userId</c> tego użytkownika — wysłanej i niewysłanej (wysłane też przechowują identyfikator).
/// </summary>
internal sealed partial class UserDataEraser(ActivityDbContext db, ILogger<UserDataEraser> logger) : IRequestHandler<EraseUserData, Result<Done>>
{
    /// <summary>Właściwość identyfikatora użytkownika: w encjach Aktywności i w treści każdego zdarzenia (JSON camelCase).</summary>
    public const string UserIdProperty = nameof(Favorite.UserId);

    public async Task<Result<Done>> Handle(EraseUserData request, CancellationToken ct)
    {
        var deleted = 0;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var entity in db.Model.GetEntityTypes())
        {
            if (entity.FindProperty(UserIdProperty) is { } property && entity.GetTableName() is { } table)
            {
                var column = property.GetColumnName(StoreObjectIdentifier.Table(table, entity.GetSchema()))!;
                deleted += await ExecuteAsync($"DELETE FROM {Table(entity)} WHERE {Quote(column)} = {{0}}", request.UserId, ct);
            }
        }

        deleted += await ExecuteAsync(OutboxSql(), request.UserId, ct);
        await transaction.CommitAsync(ct);

        LogErased(logger, deleted);
        LogErasedUser(logger, request.UserId);
        return Done.Value;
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

    [LoggerMessage(Level = LogLevel.Debug, Message = "Usunięcie danych (RODO) dotyczyło użytkownika {UserId}.")]
    private static partial void LogErasedUser(ILogger logger, string userId);
}
