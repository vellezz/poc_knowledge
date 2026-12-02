using Materials.Application.BuildingBlocks;
using Materials.Application.Library.Common;
using Materials.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore.Storage;

namespace Materials.Infrastructure.Persistence.Library;

/// <summary>
/// Zapis Aktywności: przed <c>SaveChanges</c> zbiera zdarzenia domenowe agregatów użytych przez repozytoria i nowych,
/// i w kolejności ich podniesienia dopisuje wiadomość outboxa dla każdego zdarzenia z tłumaczem na kontrakt — w tym samym
/// zapisie (i transakcji) co zmiana stanu.
/// </summary>
internal sealed class ActivityUnitOfWork(ActivityWriteDbContext db, IEnumerable<IIntegrationEventTranslator> translators) : IActivityUnitOfWork
{
    private readonly Dictionary<Type, IIntegrationEventTranslator> _translators = translators.ToDictionary(t => t.EventType);

    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct)
        => new Transaction(await db.Database.BeginTransactionAsync(ct));

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        var sources = db.EventSources();
        foreach (var domainEvent in sources.SelectMany(s => s.DomainEvents))
        {
            if (_translators.TryGetValue(domainEvent.GetType(), out var translator))
                db.AddOutbox(translator.Translate(domainEvent));
        }

        await db.SaveChangesAsync(ct);
        foreach (var source in sources)
            source.ClearDomainEvents();
    }

    public void DiscardChanges() => db.DiscardChanges();

    private sealed class Transaction(IDbContextTransaction transaction) : IUnitOfWorkTransaction
    {
        public Task CommitAsync(CancellationToken ct) => transaction.CommitAsync(ct);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
