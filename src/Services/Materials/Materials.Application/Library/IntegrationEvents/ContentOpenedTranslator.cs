using Materials.Domain.Library.Progress.Events;
using Materials.Application.BuildingBlocks;
using Contract = Materials.Contracts;

namespace Materials.Application.Library.IntegrationEvents;

/// <summary><see cref="ContentOpened"/> → <see cref="Contract.ContentOpened"/>.</summary>
internal sealed class ContentOpenedTranslator(IIntegrationEventPublisher publisher) : IDomainEventHandler<ContentOpened>
{
    public Task HandleAsync(ContentOpened e, CancellationToken ct)
        => publisher.PublishAsync(new Contract.ContentOpened(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.ContentId, e.VersionId, e.Language), ct);
}
