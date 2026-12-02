using Materials.Application.BuildingBlocks;
using Materials.Domain.Library.Enrollments.Events;
using Contract = Materials.Contracts;

namespace Materials.Application.IntegrationEvents;

internal sealed class CourseEnrolledTranslator(IIntegrationEventPublisher publisher) : IDomainEventHandler<CourseEnrolled>
{
    public Task HandleAsync(CourseEnrolled e, CancellationToken ct)
        => publisher.PublishAsync(new Contract.CourseEnrolled(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.CourseId, e.CourseVersionId, e.Language.Value), ct);
}
