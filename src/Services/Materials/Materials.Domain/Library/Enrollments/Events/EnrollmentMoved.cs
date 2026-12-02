using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Enrollments.Events;

/// <summary>
/// Ponowny zapis przeniósł zapis na inną wersję kursu. Zdarzenie wewnętrzne: po nim sprawdza się ukończenie kursu w nowej
/// wersji; kontrakt <c>CourseEnrolled</c> wychodzi tylko przy utworzeniu zapisu.
/// </summary>
public sealed record EnrollmentMoved(UserId UserId, Guid CourseId, Guid CourseVersionId, DateTimeOffset OccurredAt) : IDomainEvent;
