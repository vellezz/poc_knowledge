using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Progress.Events;

/// <summary>Materiał przeszedł do ukończonych (raz na użytkownika i materiał).</summary>
public sealed record ContentCompleted(UserId UserId, Guid ContentId, Guid VersionId, LanguageCode Language, DateTimeOffset OccurredAt) : IDomainEvent;
