using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.BuildingBlocks.Pipeline;

/// <summary>
/// Komenda: żądanie, które zmienia stan. Wykonuje się w potoku z <see cref="TransactionBehavior{TRequest, TResponse}"/> —
/// transakcja, zapis jednostki pracy (agregaty, dziennik, outbox) i obsługa przegranej współbieżności są poza handlerem.
/// Zapytania tego znacznika nie mają i potok transakcji je pomija.
/// </summary>
public interface ICommand;

/// <summary>Komenda z wynikiem <typeparamref name="TResult"/> albo oczekiwaną porażką.</summary>
public interface ICommand<TResult> : ICommand, IRequest<Result<TResult>>;
