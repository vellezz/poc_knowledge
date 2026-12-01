using Materials.Catalog.Domain.Courses;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.CourseVersions.Events;

/// <summary>Wersja kursu została opublikowana; fakty z migawki, z której policzono blokady publikacji.</summary>
public sealed record CourseVersionPublished(
    CourseId CourseId, string Slug, CourseVersionId VersionId, string Language,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags, bool IsMajorChange, DateTimeOffset OccurredAt) : IDomainEvent;
