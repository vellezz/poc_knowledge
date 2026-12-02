using Materials.Domain.Library.Progress.Events;
using Materials.Application.BuildingBlocks;
using Contract = Materials.Contracts;

namespace Materials.Application.Library.IntegrationEvents;

/// <summary><see cref="ContentCompleted"/> → <see cref="Contract.ContentCompleted"/>.</summary>
internal sealed class ContentCompletedTranslator(IIntegrationEventPublisher publisher) : IDomainEventHandler<ContentCompleted>
{
    public Task HandleAsync(ContentCompleted e, CancellationToken ct)
        => publisher.PublishAsync(new Contract.ContentCompleted(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.ContentId, e.VersionId, e.Language), ct);
}
