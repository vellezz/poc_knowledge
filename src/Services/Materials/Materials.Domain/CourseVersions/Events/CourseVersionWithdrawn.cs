using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Courses;

namespace Materials.Domain.CourseVersions.Events;

public sealed record CourseVersionWithdrawn(
    CourseId CourseId, CourseVersionId VersionId, LanguageCode Language, DateTimeOffset OccurredAt) : IDomainEvent;
