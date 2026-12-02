using Materials.Domain.BuildingBlocks;

namespace Materials.Application.BuildingBlocks;

/// <summary>
/// Reakcja na zdarzenie domenowe <typeparamref name="TEvent"/> w tej samej jednostce pracy: jednostka pracy wywołuje ją przed
/// zapisem, więc jej skutki (zdarzenie integracyjne w outboxie, wiersz dziennika) trafiają do tej samej transakcji co zmiana
/// agregatu. Handler nie zapisuje i nie zmienia innych agregatów.
/// </summary>
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken ct);
}
