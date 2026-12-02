using Materials.Application.BuildingBlocks;
using Materials.Contracts;
using Materials.Domain.CourseVersions.Events;

namespace Materials.Application.IntegrationEvents;

/// <summary><see cref="CourseVersionPublished"/> → <see cref="CoursePublished"/> (experience i tagi w porządku porządkowym).</summary>
internal sealed class CourseVersionPublishedTranslator(IIntegrationEventPublisher publisher) : IDomainEventHandler<CourseVersionPublished>
{
    public Task HandleAsync(CourseVersionPublished e, CancellationToken ct) => publisher.PublishAsync(new CoursePublished(
        Guid.NewGuid(), e.OccurredAt, e.CourseId.Value, e.Slug.Value, e.VersionId.Value, e.Language.Value,
        [.. e.Experiences.Select(x => x.Value).Order(StringComparer.Ordinal)],
        [.. e.Tags.Order(StringComparer.Ordinal)],
        e.IsMajorChange), ct);
}
