using Materials.Activity.Domain.Enrollments.Events;
using Materials.Shared.Application;
using Contract = Materials.Contracts;

namespace Materials.Activity.Application.IntegrationEvents;

/// <summary><see cref="CourseCompleted"/> → <see cref="Contract.CourseCompleted"/>.</summary>
internal sealed class CourseCompletedTranslator : IntegrationEventTranslator<CourseCompleted>
{
    protected override object Translate(CourseCompleted e)
        => new Contract.CourseCompleted(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.CourseId, e.CourseVersionId, e.Language);
}
