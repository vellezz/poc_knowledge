using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.CourseVersions.Events;
using Contract = Materials.Contracts;
using Enrollments = Materials.Domain.Library.Enrollments.Events;
using Favorites = Materials.Domain.Library.Favorites.Events;
using Progress = Materials.Domain.Library.Progress.Events;
using Ratings = Materials.Domain.Library.Ratings.Events;

namespace Materials.Application.IntegrationEvents;

public static class IntegrationEventMapper
{
    public static object? From(IDomainEvent domainEvent) => domainEvent switch
    {
        ContentVersionPublished e => new Contract.ContentPublished(
            Guid.NewGuid(), e.OccurredAt, e.ContentId.Value, e.Slug.Value, e.VersionId.Value, e.Language.Value, EnumText.ToText(e.Type),
            [.. e.Experiences.Select(x => x.Value).Order(StringComparer.Ordinal)],
            [.. e.Tags.Select(x => x.Value).Order(StringComparer.Ordinal)],
            e.IsMajorChange),
        ContentVersionWithdrawn e => new Contract.ContentWithdrawn(
            Guid.NewGuid(), e.OccurredAt, e.ContentId.Value, e.Slug.Value, e.VersionId.Value, e.Language.Value),
        CourseVersionPublished e => new Contract.CoursePublished(
            Guid.NewGuid(), e.OccurredAt, e.CourseId.Value, e.Slug.Value, e.VersionId.Value, e.Language.Value,
            [.. e.Experiences.Select(x => x.Value).Order(StringComparer.Ordinal)],
            [.. e.Tags.Select(x => x.Value).Order(StringComparer.Ordinal)],
            e.IsMajorChange),
        CourseVersionWithdrawn e => new Contract.CourseWithdrawn(
            Guid.NewGuid(), e.OccurredAt, e.CourseId.Value, e.Slug.Value, e.VersionId.Value, e.Language.Value),
        Progress.ContentOpened e => new Contract.ContentOpened(
            Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.ContentId, e.VersionId, e.Language.Value),
        Progress.ContentCompleted e => new Contract.ContentCompleted(
            Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.ContentId, e.VersionId, e.Language.Value),
        Favorites.FavoriteAdded e => new Contract.FavoriteAdded(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.ContentId),
        Ratings.ContentRated e => new Contract.ContentRated(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.ContentId, e.Rating),
        Enrollments.CourseEnrolled e => new Contract.CourseEnrolled(
            Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.CourseId, e.CourseVersionId, e.Language.Value),
        Enrollments.CourseCompleted e => new Contract.CourseCompleted(
            Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.CourseId, e.CourseVersionId, e.Language.Value),
        _ => null,
    };
}
