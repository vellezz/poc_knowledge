using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.BuildingBlocks.Pipeline;

/// <summary>
/// Handler komendy: wczytuje agregat, woła jego metodę w języku domeny i zwraca wynik. Nie otwiera transakcji, nie zapisuje
/// i nie łapie konfliktów — to robi <see cref="TransactionBehavior{TRequest, TResponse}"/>.
/// </summary>
public interface ICommandHandler<in TCommand, TResult> : IRequestHandler<TCommand, Result<TResult>>
    where TCommand : ICommand<TResult>;
