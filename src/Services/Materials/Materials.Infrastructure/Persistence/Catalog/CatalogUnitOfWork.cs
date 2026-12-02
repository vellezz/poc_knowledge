using Materials.Application.BuildingBlocks;
using Materials.Application.Common;
using Materials.Domain.Common;
using Materials.Domain.Workflow.Events;
using Materials.Infrastructure.Outbox;
using Materials.Infrastructure.Persistence.Catalog.ReadModel;
using Microsoft.EntityFrameworkCore.Storage;

namespace Materials.Infrastructure.Persistence.Catalog;

/// <summary>
/// Zapis katalogu: przed <c>SaveChanges</c> zbiera zdarzenia domenowe agregatów wydanych przez repozytoria i nowych,
/// w kolejności ich podniesienia dopisuje wiersz dziennika obiegu dla każdej zmiany stanu wersji i wiadomość outboxa
/// dla każdego zdarzenia z tłumaczem na kontrakt — wszystko w tym samym zapisie (i transakcji) co zmiana stanu.
/// </summary>
internal sealed class CatalogUnitOfWork(CatalogWriteDbContext db, IEnumerable<IIntegrationEventTranslator> translators) : ICatalogUnitOfWork
{
    private readonly Dictionary<Type, IIntegrationEventTranslator> _translators = translators.ToDictionary(t => t.EventType);

    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct)
        => new Transaction(await db.Database.BeginTransactionAsync(ct));

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        var sources = db.EventSources();
        foreach (var domainEvent in sources.SelectMany(s => s.DomainEvents))
        {
            if (domainEvent is VersionStateChanged change)
            {
                db.WorkflowLogs.Add(new WorkflowLog
                {
                    Id = Guid.CreateVersion7(), VersionId = change.VersionId, SubjectKind = change.Subject,
                    FromState = change.From, ToState = change.To, UserId = change.UserId, At = change.OccurredAt, Comment = change.Comment,
                });
            }

            if (_translators.TryGetValue(domainEvent.GetType(), out var translator))
            {
                db.AddOutbox(translator.Translate(domainEvent));
            }
        }

        await db.SaveChangesAsync(ct);
        foreach (var source in sources)
        {
            source.ClearDomainEvents();
        }
    }

    public void DiscardChanges() => db.DiscardChanges();

    private sealed class Transaction(IDbContextTransaction transaction) : IUnitOfWorkTransaction
    {
        public Task CommitAsync(CancellationToken ct) => transaction.CommitAsync(ct);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
