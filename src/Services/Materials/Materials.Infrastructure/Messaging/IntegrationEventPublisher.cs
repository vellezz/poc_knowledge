using MassTransit;
using Materials.Application.BuildingBlocks;

namespace Materials.Infrastructure.Messaging;

internal sealed class IntegrationEventPublisher(IPublishEndpoint publishEndpoint) : IIntegrationEventPublisher
{
    public Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken ct)
        where TEvent : class
        => publishEndpoint.Publish(integrationEvent, ct);
}
