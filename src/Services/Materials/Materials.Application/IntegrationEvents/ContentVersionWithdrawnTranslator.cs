using Materials.Application.BuildingBlocks;
using Materials.Contracts;
using Materials.Domain.ContentVersions.Events;

namespace Materials.Application.IntegrationEvents;

internal sealed class ContentVersionWithdrawnTranslator(IIntegrationEventPublisher publisher) : IDomainEventHandler<ContentVersionWithdrawn>
{
    public Task HandleAsync(ContentVersionWithdrawn e, CancellationToken ct)
        => publisher.PublishAsync(new ContentWithdrawn(Guid.NewGuid(), e.OccurredAt, e.ContentId.Value, e.Slug.Value, e.VersionId.Value, e.Language.Value), ct);
}
