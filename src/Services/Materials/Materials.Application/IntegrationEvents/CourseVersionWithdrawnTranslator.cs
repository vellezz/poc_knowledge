using Materials.Application.BuildingBlocks;
using Materials.Contracts;
using Materials.Domain.CourseVersions.Events;

namespace Materials.Application.IntegrationEvents;

/// <summary><see cref="CourseVersionWithdrawn"/> → <see cref="CourseWithdrawn"/>.</summary>
internal sealed class CourseVersionWithdrawnTranslator(IIntegrationEventPublisher publisher) : IDomainEventHandler<CourseVersionWithdrawn>
{
    public Task HandleAsync(CourseVersionWithdrawn e, CancellationToken ct)
        => publisher.PublishAsync(new CourseWithdrawn(Guid.NewGuid(), e.OccurredAt, e.CourseId.Value, e.Slug.Value, e.VersionId.Value, e.Language.Value), ct);
}
