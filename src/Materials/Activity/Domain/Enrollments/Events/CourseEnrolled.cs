using Materials.Activity.Domain.Common;
using Materials.Shared.Domain;

namespace Materials.Activity.Domain.Enrollments.Events;

/// <summary>Użytkownik zapisał się na kurs (tylko przy utworzeniu zapisu).</summary>
public sealed record CourseEnrolled(UserId UserId, Guid CourseId, Guid CourseVersionId, string Language, DateTimeOffset OccurredAt) : IDomainEvent;
