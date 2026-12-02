using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;

namespace Materials.Domain.Workflow.Events;

/// <summary>
/// Zmiana stanu wersji (materiału albo kursu) w obiegu, także utworzenie szkicu (<see cref="From"/> = <c>null</c>) i zdjęcia
/// zbiorcze (zastąpienie przez nową publikację, usunięcie rodzica). Każda trafia do dziennika obiegu.
/// </summary>
public sealed record VersionStateChanged(
    SubjectKind Subject, Guid VersionId, VersionState? From, VersionState To, string UserId, string? Comment, DateTimeOffset OccurredAt) : IDomainEvent;
