using Materials.Activity.Domain.Common;
using Materials.Shared.Domain;

namespace Materials.Activity.Domain.Enrollments.Events;

/// <summary>Użytkownik ukończył kurs w wersji zapisu (raz na zapis).</summary>
public sealed record CourseCompleted(UserId UserId, Guid CourseId, Guid CourseVersionId, string Language, DateTimeOffset OccurredAt) : IDomainEvent;
