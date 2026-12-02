using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.BuildingBlocks.Pipeline;

/// <summary>
/// Handler komendy: zamienia identyfikator, wczytuje agregat z repozytorium, woła jedną jego metodę i zwraca jej wynik.
/// Nie otwiera transakcji, nie zapisuje i nie łapie konfliktów — to robi <see cref="TransactionBehavior{TRequest, TResponse}"/>.
/// </summary>
public interface ICommandHandler<in TCommand, TResponse> : IRequestHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
    where TResponse : IResultFactory<TResponse>;
