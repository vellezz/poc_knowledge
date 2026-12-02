using Materials.Application.BuildingBlocks;
using Materials.Domain.Library.Enrollments.Events;
using Contract = Materials.Contracts;

namespace Materials.Application.IntegrationEvents;

/// <summary><see cref="CourseCompleted"/> → <see cref="Contract.CourseCompleted"/>.</summary>
internal sealed class CourseCompletedTranslator(IIntegrationEventPublisher publisher) : IDomainEventHandler<CourseCompleted>
{
    public Task HandleAsync(CourseCompleted e, CancellationToken ct)
        => publisher.PublishAsync(new Contract.CourseCompleted(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.CourseId, e.CourseVersionId, e.Language.Value), ct);
}
