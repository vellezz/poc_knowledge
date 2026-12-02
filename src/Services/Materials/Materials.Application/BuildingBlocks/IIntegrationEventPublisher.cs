namespace Materials.Application.BuildingBlocks;

/// <summary>
/// Publikacja zdarzenia integracyjnego (rekordu z <c>Materials.Contracts</c>). Implementacja zapisuje je do outboxa
/// kontekstu zapisu, więc trafia do bazy w tym samym zapisie i tej samej transakcji co zmiana agregatu; na brokera
/// wysyła je dopiero proces z włączonym dostarczaniem (Worker). Wołana wyłącznie z tłumaczy zdarzeń domenowych
/// (<c>Application/IntegrationEvents</c>).
/// </summary>
public interface IIntegrationEventPublisher
{
    Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken ct)
        where TEvent : class;
}
