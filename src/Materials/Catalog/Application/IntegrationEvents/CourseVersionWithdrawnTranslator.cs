using Materials.Catalog.Domain.CourseVersions.Events;
using Materials.Contracts;
using Materials.Shared.Application;

namespace Materials.Catalog.Application.IntegrationEvents;

/// <summary><see cref="CourseVersionWithdrawn"/> → <see cref="CourseWithdrawn"/>.</summary>
internal sealed class CourseVersionWithdrawnTranslator : IntegrationEventTranslator<CourseVersionWithdrawn>
{
    protected override object Translate(CourseVersionWithdrawn e)
        => new CourseWithdrawn(Guid.NewGuid(), e.OccurredAt, e.CourseId.Value, e.Slug, e.VersionId.Value, e.Language);
}
