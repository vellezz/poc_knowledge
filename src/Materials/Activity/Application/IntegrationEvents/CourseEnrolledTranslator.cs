using Materials.Activity.Domain.Enrollments.Events;
using Materials.Shared.Application;
using Contract = Materials.Contracts;

namespace Materials.Activity.Application.IntegrationEvents;

/// <summary><see cref="CourseEnrolled"/> → <see cref="Contract.CourseEnrolled"/>.</summary>
internal sealed class CourseEnrolledTranslator : IntegrationEventTranslator<CourseEnrolled>
{
    protected override object Translate(CourseEnrolled e)
        => new Contract.CourseEnrolled(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.CourseId, e.CourseVersionId, e.Language);
}
