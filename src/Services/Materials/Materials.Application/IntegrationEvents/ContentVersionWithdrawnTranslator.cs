using Materials.Application.BuildingBlocks;
using Materials.Contracts;
using Materials.Domain.ContentVersions.Events;

namespace Materials.Application.IntegrationEvents;

/// <summary><see cref="ContentVersionWithdrawn"/> → <see cref="ContentWithdrawn"/> (D6: tylko jawne wycofanie albo usunięcie).</summary>
internal sealed class ContentVersionWithdrawnTranslator(IIntegrationEventPublisher publisher) : IDomainEventHandler<ContentVersionWithdrawn>
{
    public Task HandleAsync(ContentVersionWithdrawn e, CancellationToken ct)
        => publisher.PublishAsync(new ContentWithdrawn(Guid.NewGuid(), e.OccurredAt, e.ContentId.Value, e.Slug.Value, e.VersionId.Value, e.Language.Value), ct);
}
