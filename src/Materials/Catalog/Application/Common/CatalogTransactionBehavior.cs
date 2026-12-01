using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Application;
using Materials.Shared.Application.Pipeline;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Common;

/// <summary>
/// Potok komend katalogu: transakcja, zapis agregatów z dziennikiem obiegu i outboxem oraz obsługa przegranej
/// współbieżności na jednostce pracy katalogu. Przegrana, której nie da się już ponowić, to 409 <c>concurrency_conflict</c>.
/// </summary>
internal sealed class CatalogTransactionBehavior<TRequest, TResponse>(ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence)
    : TransactionBehavior<TRequest, TResponse>(unitOfWork, persistence)
    where TRequest : ICatalogCommand
    where TResponse : IOutcome<TResponse>
{
    protected override Failure ConcurrencyConflict(TRequest request) => EditorialWorkflow.ConcurrencyConflict();
}
