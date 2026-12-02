using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Enrollments.Events;

/// <summary>Użytkownik ukończył kurs w wersji zapisu (raz na zapis).</summary>
public sealed record CourseCompleted(UserId UserId, Guid CourseId, Guid CourseVersionId, LanguageCode Language, DateTimeOffset OccurredAt) : IDomainEvent;
