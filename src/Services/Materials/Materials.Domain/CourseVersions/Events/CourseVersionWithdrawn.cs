using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Courses;

namespace Materials.Domain.CourseVersions.Events;

/// <summary>Opublikowana wersja kursu przestała być dostępna: jawne wycofanie albo usunięcie kursu.</summary>
public sealed record CourseVersionWithdrawn(
    CourseId CourseId, Slug Slug, CourseVersionId VersionId, LanguageCode Language, DateTimeOffset OccurredAt) : IDomainEvent;
