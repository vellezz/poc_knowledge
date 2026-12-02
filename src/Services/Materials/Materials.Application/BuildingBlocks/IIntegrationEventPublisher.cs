namespace Materials.Application.BuildingBlocks;

/// <summary>
/// Publikacja zdarzenia integracyjnego (rekordu z <c>Materials.Contracts</c>). Implementacja zapisuje je do outboxa
/// kontekstu zapisu, więc trafia do bazy w tym samym zapisie i tej samej transakcji co zmiana agregatu; na brokera
/// wysyła je dopiero proces z włączonym dostarczaniem (Worker). Wołana wyłącznie przez jednostkę pracy z tłumaczy
/// zdarzeń domenowych.
/// </summary>
public interface IIntegrationEventPublisher
{
    Task PublishAsync(object integrationEvent, CancellationToken ct);
}
