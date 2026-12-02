using MassTransit;
using Materials.Application.BuildingBlocks;

namespace Materials.Infrastructure.Messaging;

/// <summary>
/// <see cref="IIntegrationEventPublisher"/> na MassTransit. Punkt publikacji zakresu to outbox EF kontekstu zapisu: w Api
/// outbox magistrali (wiersz w <c>OutboxMessage</c>, wysyła go Worker), w konsumencie Workera outbox konsumenta (wiersz
/// powiązany z wpisem inboxa, wysyłany po zatwierdzeniu transakcji konsumenta). Wiadomość wychodzi na exchange typu
/// rekordu kontraktu (typ z wartości).
/// </summary>
internal sealed class IntegrationEventPublisher(IPublishEndpoint publishEndpoint) : IIntegrationEventPublisher
{
    public Task PublishAsync(object integrationEvent, CancellationToken ct)
        => publishEndpoint.Publish(integrationEvent, integrationEvent.GetType(), ct);
}
