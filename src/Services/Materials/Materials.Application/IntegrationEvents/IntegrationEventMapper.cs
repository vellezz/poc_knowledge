using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.CourseVersions.Events;
using Materials.Domain.Library.Favorites;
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
            Guid.CreateVersion7(), e.OccurredAt, e.ContentId.Value, e.Slug.Value, e.VersionId.Value, e.Language.Value, EnumText.ToText(e.Type),
            Sorted(e.Experiences.Select(x => x.Value)),
            Sorted(e.Tags.Select(x => x.Value)),
            e.IsMajorChange),
        ContentVersionWithdrawn e => new Contract.ContentWithdrawn(
            Guid.CreateVersion7(), e.OccurredAt, e.ContentId.Value, e.Slug.Value, e.VersionId.Value, e.Language.Value),
        CourseVersionPublished e => new Contract.CoursePublished(
            Guid.CreateVersion7(), e.OccurredAt, e.CourseId.Value, e.Slug.Value, e.VersionId.Value, e.Language.Value,
            Sorted(e.Experiences.Select(x => x.Value)),
            Sorted(e.Tags.Select(x => x.Value)),
            e.IsMajorChange),
        CourseVersionWithdrawn e => new Contract.CourseWithdrawn(
            Guid.CreateVersion7(), e.OccurredAt, e.CourseId.Value, e.Slug.Value, e.VersionId.Value, e.Language.Value),
        Progress.ContentOpened e => new Contract.ContentOpened(
            Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.ContentId, e.VersionId, e.Language.Value),
        Progress.ContentCompleted e => new Contract.ContentCompleted(
            Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.ContentId, e.VersionId, e.Language.Value),
        Favorites.FavoriteAdded { Kind: FavoriteKind.Course } e => new Contract.CourseFavoriteAdded(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.SubjectId),
        Favorites.FavoriteAdded e => new Contract.FavoriteAdded(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.SubjectId),
        Ratings.ContentRated e => new Contract.ContentRated(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.ContentId, e.Rating),
        Enrollments.CourseEnrolled e => new Contract.CourseEnrolled(
            Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.CourseId, e.CourseVersionId, e.Language.Value),
        Enrollments.CourseCompleted e => new Contract.CourseCompleted(
            Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.CourseId, e.CourseVersionId, e.Language.Value),
        _ => null,
    };

    private static string[] Sorted(IEnumerable<string> codes) => [.. codes.Order(StringComparer.Ordinal)];
}
