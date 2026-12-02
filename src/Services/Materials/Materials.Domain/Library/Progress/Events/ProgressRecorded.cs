using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Progress.Events;

/// <summary>
/// Postęp użytkownika w materiale przyjął zdarzenie (otwarcie albo zgłoszony postęp) w wersji <paramref name="VersionId"/>;
/// po nim sprawdza się warunek ukończenia tej wersji. Zdarzenie wewnętrzne: nie ma odpowiednika w kontraktach.
/// </summary>
public sealed record ProgressRecorded(UserId UserId, Guid ContentId, Guid VersionId, DateTimeOffset OccurredAt) : IDomainEvent;
