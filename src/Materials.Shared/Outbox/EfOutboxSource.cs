using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.Shared.Outbox;

/// <summary>
/// Źródło outboxa dla dowolnego kontekstu z mapowanym <see cref="OutboxMessage"/>. Partia to jedna transakcja:
/// wiersze są blokowane (<c>UPDLOCK, READPAST, ROWLOCK</c>), więc równoległy dispatcher pomija je zamiast czekać.
/// Nazwy tabeli i kolumn pochodzą z modelu EF.
/// </summary>
public sealed class EfOutboxSource<TContext>(TContext db, TimeProvider time, string name) : IOutboxSource
    where TContext : DbContext
{
    public string Name => name;

    public async Task<OutboxBatchResult> DispatchBatchAsync(int batchSize, Func<OutboxMessage, CancellationToken, Task> deliver, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
#pragma warning disable EF1002 // SQL składany wyłącznie z nazw z modelu EF (cytowanych); rozmiar partii jest parametrem.
        var batch = await db.Set<OutboxMessage>().FromSqlRaw(ClaimSql(db), batchSize).ToListAsync(ct);
#pragma warning restore EF1002

        var delivered = 0;
        OutboxFailure? failure = null;
        OperationCanceledException? cancelled = null;
        foreach (var message in batch)
        {
            try
            {
                await deliver(message, ct);
            }
            catch (OperationCanceledException e) when (ct.IsCancellationRequested)
            {
                cancelled = e;
                break;
            }
            catch (Exception e)
            {
                failure = new OutboxFailure(message.Id, message.Type, e);
                break;
            }

            message.SentAt = time.GetUtcNow();
            delivered++;
        }

        // Dostarczone wcześniej zostają zatwierdzone także po błędzie lub anulowaniu; zapisu nie przerywa token anulowania.
        if (delivered > 0)
            await db.SaveChangesAsync(CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
        db.ChangeTracker.Clear();

        if (cancelled is not null)
            throw cancelled;
        return new OutboxBatchResult(delivered, failure);
    }

    private static string ClaimSql(DbContext db)
    {
        var entity = db.Model.FindEntityType(typeof(OutboxMessage))
                     ?? throw new InvalidOperationException($"{db.GetType().Name} nie mapuje {nameof(OutboxMessage)}.");
        var table = entity.GetTableName() ?? throw new InvalidOperationException($"{nameof(OutboxMessage)} nie ma tabeli.");
        var store = StoreObjectIdentifier.Table(table, entity.GetSchema());
        string Column(string property) => Quote(entity.FindProperty(property)!.GetColumnName(store)!);

        var qualified = entity.GetSchema() is { } schema ? $"{Quote(schema)}.{Quote(table)}" : Quote(table);
        var columns = string.Join(", ", new[] { nameof(OutboxMessage.Id), nameof(OutboxMessage.Type), nameof(OutboxMessage.Payload), nameof(OutboxMessage.CreatedAt), nameof(OutboxMessage.SentAt) }
            .Select(Column));
        return $"SELECT TOP ({{0}}) {columns} FROM {qualified} WITH (UPDLOCK, READPAST, ROWLOCK) "
               + $"WHERE {Column(nameof(OutboxMessage.SentAt))} IS NULL ORDER BY {Column(nameof(OutboxMessage.CreatedAt))}, {Column(nameof(OutboxMessage.Id))}";
    }

    private static string Quote(string identifier) => "[" + identifier.Replace("]", "]]") + "]";
}

public static class OutboxSourceExtensions
{
    /// <summary>Rejestruje outbox kontekstu <typeparamref name="TContext"/> jako źródło dla dispatchera.</summary>
    public static IServiceCollection AddEfOutboxSource<TContext>(this IServiceCollection services, string name)
        where TContext : DbContext
    {
        services.AddScoped<IOutboxSource>(sp => new EfOutboxSource<TContext>(
            sp.GetRequiredService<TContext>(), sp.GetRequiredService<TimeProvider>(), name));
        return services;
    }
}
