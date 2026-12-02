using Materials.Domain.Library.Common;
using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Enrollments.Events;

/// <summary>Użytkownik ukończył kurs w wersji zapisu (raz na zapis).</summary>
public sealed record CourseCompleted(UserId UserId, Guid CourseId, Guid CourseVersionId, string Language, DateTimeOffset OccurredAt) : IDomainEvent;
