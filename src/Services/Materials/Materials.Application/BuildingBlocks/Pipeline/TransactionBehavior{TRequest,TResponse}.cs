using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.BuildingBlocks.Pipeline;

/// <summary>
/// Granica transakcji komendy (ostatnie zachowanie potoku): otwiera transakcję (READ COMMITTED), wykonuje handler, a po
/// sukcesie zapisuje jednostkę pracy (zmiany agregatów razem z wierszami wynikającymi z ich zdarzeń domenowych — dziennik
/// obiegu i outbox) i zatwierdza. Porażka handlera niczego nie zapisuje.
/// <para>
/// Współbieżność jest optymistyczna: zapis przegrywa, gdy wiersz agregatu zmienił się od odczytu (<c>rowversion</c>) albo
/// gdy indeks unikalny rozstrzygnął wyścig na korzyść kogoś innego. Komenda <see cref="IRerunnableCommand"/> jest wtedy
/// wykonywana od nowa na świeżym stanie (najwyżej <see cref="MaxAttempts"/> razy) — reguły agregatu rozstrzygają, czy nadal
/// ma sens; pozostałe komendy i wyczerpane próby kończą się 409 <c>concurrency_conflict</c>. Ofiara zakleszczenia nie jest tu
/// łapana: host odpowiada na nią „ponów później”.
/// </para>
/// </summary>
internal sealed class TransactionBehavior<TRequest, TResponse>(IUnitOfWork unitOfWork, IPersistenceErrors persistence)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICommand<TResponse>
    where TResponse : Result, IResultFactory<TResponse>
{
    public const int MaxAttempts = 3;

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var attempts = request is IRerunnableCommand ? MaxAttempts : 1;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
                var response = await next(cancellationToken);
                if (!response.IsSuccess)
                {
                    unitOfWork.DiscardChanges();
                    return response;
                }

                await unitOfWork.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return response;
            }
            catch (Exception exception) when (persistence.IsStaleWrite(exception) || persistence.IsUniqueViolation(exception))
            {
                unitOfWork.DiscardChanges();
                if (attempt >= attempts)
                {
                    return TResponse.FromFailure(PersistenceConflicts.ConcurrencyConflict);
                }
            }
        }
    }
}
