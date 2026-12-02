using Materials.Domain.BuildingBlocks;
using Materials.Domain.Courses;

namespace Materials.Domain.CourseVersions.Events;

/// <summary>Opublikowana wersja kursu przestała być dostępna: jawne wycofanie albo usunięcie kursu.</summary>
public sealed record CourseVersionWithdrawn(
    CourseId CourseId, string Slug, CourseVersionId VersionId, string Language, DateTimeOffset OccurredAt) : IDomainEvent;
