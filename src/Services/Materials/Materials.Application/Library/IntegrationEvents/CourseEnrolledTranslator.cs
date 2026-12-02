using Materials.Domain.Library.Enrollments.Events;
using Materials.Application.BuildingBlocks;
using Contract = Materials.Contracts;

namespace Materials.Application.Library.IntegrationEvents;

/// <summary><see cref="CourseEnrolled"/> → <see cref="Contract.CourseEnrolled"/>.</summary>
internal sealed class CourseEnrolledTranslator(IIntegrationEventPublisher publisher) : IDomainEventHandler<CourseEnrolled>
{
    public Task HandleAsync(CourseEnrolled e, CancellationToken ct)
        => publisher.PublishAsync(new Contract.CourseEnrolled(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.CourseId, e.CourseVersionId, e.Language), ct);
}
