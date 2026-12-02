using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.BuildingBlocks.Pipeline;

/// <summary>
/// Komenda z wynikiem <typeparamref name="TResponse"/> (<see cref="Result"/> albo <see cref="Result{T}"/>). Transakcja, zapis
/// jednostki pracy i obsługa przegranej współbieżności należą do <see cref="TransactionBehavior{TRequest, TResponse}"/>;
/// zapytania tego znacznika nie mają i potok transakcji je pomija.
/// </summary>
public interface ICommand<TResponse> : IRequest<TResponse>
    where TResponse : IResultFactory<TResponse>;
