using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Courses;

namespace Materials.Domain.CourseVersions.Events;

/// <summary>Wersja kursu została opublikowana; fakty z migawki, z której policzono blokady publikacji.</summary>
public sealed record CourseVersionPublished(
    CourseId CourseId, Slug Slug, CourseVersionId VersionId, LanguageCode Language,
    IReadOnlyList<ExperienceCode> Experiences, IReadOnlyList<string> Tags, bool IsMajorChange, DateTimeOffset OccurredAt) : IDomainEvent;
