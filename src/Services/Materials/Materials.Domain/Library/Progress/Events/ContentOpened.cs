using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Progress.Events;

/// <summary>Użytkownik otworzył materiał w wersji (przy każdym otwarciu).</summary>
public sealed record ContentOpened(UserId UserId, Guid ContentId, Guid VersionId, LanguageCode Language, DateTimeOffset OccurredAt) : IDomainEvent;
