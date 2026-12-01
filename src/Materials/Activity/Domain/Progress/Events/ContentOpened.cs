using Materials.Activity.Domain.Common;
using Materials.Shared.Domain;

namespace Materials.Activity.Domain.Progress.Events;

/// <summary>Użytkownik otworzył materiał w wersji (przy każdym otwarciu).</summary>
public sealed record ContentOpened(UserId UserId, Guid ContentId, Guid VersionId, string Language, DateTimeOffset OccurredAt) : IDomainEvent;
