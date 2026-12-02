using Materials.Application.BuildingBlocks;

namespace Materials.Application.Tests.Fakes;

/// <summary>Wydawca zdarzeń integracyjnych zapamiętujący opublikowane kontrakty.</summary>
internal sealed class FakeIntegrationEventPublisher : IIntegrationEventPublisher
{
    public List<object> Published { get; } = [];

    public Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken ct)
        where TEvent : class
    {
        Published.Add(integrationEvent);
        return Task.CompletedTask;
    }
}
