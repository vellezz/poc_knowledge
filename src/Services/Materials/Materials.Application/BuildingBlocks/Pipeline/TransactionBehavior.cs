using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.BuildingBlocks.Pipeline;

/// <summary>
/// Granica transakcji komendy: otwiera transakcję, wykonuje handler, a po sukcesie zapisuje jednostkę pracy (zmiany
/// agregatów razem z wierszami wynikającymi z ich zdarzeń domenowych — dziennik i outbox) i zatwierdza. Porażka handlera
/// niczego nie zapisuje.
/// <para>
/// Współbieżność jest optymistyczna: zapis przegrywa, gdy wiersz agregatu zmienił się od odczytu albo gdy indeks unikalny
/// rozstrzygnął wyścig na korzyść kogoś innego. Komenda <see cref="IRerunnableCommand"/> jest wtedy wykonywana od nowa na
/// świeżym stanie (najwyżej <see cref="MaxAttempts"/> razy) — reguły agregatu rozstrzygają, czy nadal ma sens; pozostałe
/// komendy i wyczerpane próby kończą się konfliktem. Ofiara zakleszczenia nie jest tu łapana: host odpowiada na nią
/// „ponów później”.
/// </para>
/// </summary>
public abstract class TransactionBehavior<TRequest, TResponse>(IUnitOfWork unitOfWork, IPersistenceErrors persistence)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICommand
    where TResponse : IOutcome<TResponse>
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
                if (response.Failure is not null)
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
                    return TResponse.Fail(ConcurrencyConflict(request));
                }
            }
        }
    }

    /// <summary>Konflikt zwracany, gdy komenda przegrała współbieżność i nie zostanie już ponowiona.</summary>
    protected abstract Failure ConcurrencyConflict(TRequest request);
}
