using Materials.Domain.Library.Common;
using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Progress.Events;

/// <summary>Użytkownik otworzył materiał w wersji (przy każdym otwarciu).</summary>
public sealed record ContentOpened(UserId UserId, Guid ContentId, Guid VersionId, string Language, DateTimeOffset OccurredAt) : IDomainEvent;
