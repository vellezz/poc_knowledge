using Materials.Domain.Library.Common;
using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Enrollments.Events;

/// <summary>Użytkownik zapisał się na kurs (tylko przy utworzeniu zapisu).</summary>
public sealed record CourseEnrolled(UserId UserId, Guid CourseId, Guid CourseVersionId, string Language, DateTimeOffset OccurredAt) : IDomainEvent;
