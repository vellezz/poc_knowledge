using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Common;

/// <summary>Komenda katalogu: wykonuje się w transakcji jednostki pracy katalogu (<see cref="CatalogTransactionBehavior{TRequest, TResponse}"/>).</summary>
public interface ICatalogCommand : ICommand;

/// <inheritdoc cref="ICatalogCommand"/>
public interface ICatalogCommand<TResult> : ICatalogCommand, ICommand<TResult>;
