using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Courses;

namespace Materials.Domain.CourseVersions.Events;

public sealed record CourseVersionPublished(
    CourseId CourseId, Slug Slug, CourseVersionId VersionId, LanguageCode Language,
    IReadOnlyList<ExperienceCode> Experiences, IReadOnlyList<DictionaryCode> Tags, bool IsMajorChange, DateTimeOffset OccurredAt) : IDomainEvent;
