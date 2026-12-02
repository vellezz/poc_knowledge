using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.Infrastructure.Outbox;

/// <summary>
/// Źródło outboxa dla dowolnego kontekstu z mapowanym <see cref="OutboxMessage"/>. Partia to jedna transakcja jednego kanału.
/// </summary>
/// <remarks>
/// Gwarancje: (1) naraz działa jeden dispatcher na źródło: partia (każdego kanału) zaczyna się od <c>sp_getapplock</c>
/// (Exclusive, właściciel: transakcja, bez czekania) na zasobie nazwanym tabelą outboxa — jednym dla obu kanałów —
/// a gdy blokada jest zajęta, źródło zwraca pusty wynik. Wspólna blokada sprawia, że partie obu kanałów jednego źródła nigdy
/// nie biegną równolegle, więc nie blokują sobie nawzajem wierszy, a znacznik drugiego kanału odczytany w partii jest
/// aktualny przy zapisie (skończenie wiersza, <see cref="OutboxMessage.SentAt"/>, ustala ta partia, która dostarcza go
/// jako druga). (2) Wiersze czekające w kanale są wybierane w kolejności (<c>CreatedAt</c>, <c>Id</c>) z
/// <c>UPDLOCK, ROWLOCK</c>, bez <c>READPAST</c>: zapytanie czeka na niezatwierdzoną transakcję zapisu, która wstawiła
/// wcześniejszy wiersz, zamiast go pominąć. (3) Pierwszy błąd dostarczenia kończy partię kanału; ta wiadomość i późniejsze
/// czekają w tym kanale, wcześniejsze zachowują znacznik; drugiego kanału błąd nie dotyczy.
/// Kolejność dotyczy wierszy zatwierdzonych: wiersz zatwierdzony po wysłaniu wiersza z późniejszym znacznikiem czasu
/// (czas nadaje aplikacja) może wyjść później, więc odbiorcy nie mogą zakładać ścisłej kolejności globalnej.
/// Nazwy tabeli i kolumn pochodzą z modelu EF.
/// </remarks>
public sealed class EfOutboxSource<TContext>(TContext db, TimeProvider time, string name) : IOutboxSource
    where TContext : DbContext
{
    public string Name => name;

    public async Task<OutboxBatchResult> DispatchBatchAsync(
        OutboxChannel channel, int batchSize, Func<OutboxMessage, CancellationToken, Task> deliver, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);

        var entity = db.Model.FindEntityType(typeof(OutboxMessage))
                     ?? throw new InvalidOperationException($"{db.GetType().Name} nie mapuje {nameof(OutboxMessage)}.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await TryLockSourceAsync(entity, ct))
            return new OutboxBatchResult(0);

#pragma warning disable EF1002 // SQL składany wyłącznie z nazw z modelu EF (cytowanych); rozmiar partii jest parametrem.
        var batch = await db.Set<OutboxMessage>().FromSqlRaw(ClaimSql(entity, channel), batchSize).ToListAsync(ct);
#pragma warning restore EF1002

        var delivered = 0;
        var completed = 0;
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

            var now = time.GetUtcNow();
            bool otherDone;
            if (channel == OutboxChannel.Transport)
            {
                message.PublishedAt = now;
                otherDone = message.HandledAt is not null;
            }
            else
            {
                message.HandledAt = now;
                otherDone = message.PublishedAt is not null;
            }

            if (otherDone)
            {
                message.SentAt = now;
                completed++;
            }

            delivered++;
        }

        // Dostarczone wcześniej zostają zatwierdzone także po błędzie lub anulowaniu; zapisu nie przerywa token anulowania.
        if (delivered > 0)
            await db.SaveChangesAsync(CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
        db.ChangeTracker.Clear();

        if (cancelled is not null)
            throw cancelled;
        return new OutboxBatchResult(delivered, completed, failure);
    }

    /// <summary>Blokada aplikacyjna na czas transakcji, nazwana tabelą outboxa; false, gdy inny dispatcher już pracuje.</summary>
    private async Task<bool> TryLockSourceAsync(IEntityType entity, CancellationToken ct)
    {
        var resource = entity.GetSchema() is { } schema ? $"{schema}.{entity.GetTableName()}" : entity.GetTableName()!;
        var result = await db.Database
            .SqlQueryRaw<int>(
                "DECLARE @r int; EXEC @r = sp_getapplock @Resource = {0}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 0; SELECT @r AS [Value]",
                resource)
            .ToListAsync(ct);
        return result.Single() >= 0; // 0 i 1: przyznana; ujemne: zajęta, timeout, anulowana, błąd
    }

    private static string ClaimSql(IEntityType entity, OutboxChannel channel)
    {
        var table = entity.GetTableName() ?? throw new InvalidOperationException($"{nameof(OutboxMessage)} nie ma tabeli.");
        var store = StoreObjectIdentifier.Table(table, entity.GetSchema());
        string Column(string property) => Quote(entity.FindProperty(property)!.GetColumnName(store)!);

        var pending = channel switch
        {
            OutboxChannel.Transport => Column(nameof(OutboxMessage.PublishedAt)),
            OutboxChannel.Subscribers => Column(nameof(OutboxMessage.HandledAt)),
            _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, null),
        };
        var qualified = entity.GetSchema() is { } schema ? $"{Quote(schema)}.{Quote(table)}" : Quote(table);
        var columns = string.Join(", ", entity.GetProperties().Select(p => Quote(p.GetColumnName(store)!)));
        // Predykat odpowiada filtrowi indeksu kanału (na CreatedAt, z kluczem klastrowym Id), więc zapytanie czyta tylko zaległości.
        return $"SELECT TOP ({{0}}) {columns} FROM {qualified} WITH (UPDLOCK, ROWLOCK) "
               + $"WHERE {pending} IS NULL ORDER BY {Column(nameof(OutboxMessage.CreatedAt))}, {Column(nameof(OutboxMessage.Id))}";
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
