using Materials.Domain.CourseVersions.Events;
using Materials.Contracts;
using Materials.Application.BuildingBlocks;

namespace Materials.Application.IntegrationEvents;

/// <summary><see cref="CourseVersionPublished"/> → <see cref="CoursePublished"/> (experience i tagi w porządku porządkowym).</summary>
internal sealed class CourseVersionPublishedTranslator : IntegrationEventTranslator<CourseVersionPublished>
{
    protected override object Translate(CourseVersionPublished e) => new CoursePublished(
        Guid.NewGuid(), e.OccurredAt, e.CourseId.Value, e.Slug, e.VersionId.Value, e.Language,
        [.. e.Experiences.Order(StringComparer.Ordinal)],
        [.. e.Tags.Order(StringComparer.Ordinal)],
        e.IsMajorChange);
}
