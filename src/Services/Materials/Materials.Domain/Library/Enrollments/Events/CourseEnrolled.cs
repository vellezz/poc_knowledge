using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Enrollments.Events;

/// <summary>Użytkownik zapisał się na kurs (tylko przy utworzeniu zapisu).</summary>
public sealed record CourseEnrolled(UserId UserId, Guid CourseId, Guid CourseVersionId, LanguageCode Language, DateTimeOffset OccurredAt) : IDomainEvent;
